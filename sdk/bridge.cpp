#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <tlhelp32.h>
#include <SimConnect.h>
#include "simconnect_loader.hpp"
#include "wire.hpp"
#include "inventory.hpp"
#include "navigation_query.hpp"
#include "live_facility.hpp"
#include "radio_protocol.hpp"
#include "pushback_protocol.hpp"
#include "weather.hpp"
#include "aircraft_controls.hpp"
#include "coherent_metar.hpp"
#include "terrain_query.hpp"
#include "traffic.hpp"
#include <atomic>
#include <cstddef>
#include <chrono>
#include <cmath>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <ctime>
#include <fstream>
#include <iterator>
#include <fcntl.h>
#include <iomanip>
#include <initializer_list>
#include <numbers>
#include <io.h>
#include <iostream>
#include <locale>
#include <sstream>
#include <string_view>
#include <type_traits>
#include <filesystem>

// ---------------------------------------------------------------------------
// SimConnect runtime: dynamically loaded, never bundled, never linked.
//
// Redistribution of Microsoft's SimConnect.dll/SimConnect.msi is not
// confirmed for this project, so no copy ships with the Bridge and the
// build does not link SimConnect.lib. At startup the Bridge finds the copy
// that already belongs to the user's own MSFS 2024 installation
// (SimConnect_internal.dll in the game directory; DevSupport staff confirm
// it differs from the SDK DLL only in same-process version handling) and
// loads it with LoadLibraryExW. The developer SDK copy is only a fallback.
// Ordinary players need no SDK and never locate or copy a DLL by hand.
// ---------------------------------------------------------------------------
namespace simconnect_runtime {
using namespace yunji::sim::simconnect_loader;

struct Api {
    decltype(&::SimConnect_Open) SimConnect_Open{};
    decltype(&::SimConnect_Close) SimConnect_Close{};
    decltype(&::SimConnect_AddToDataDefinition) SimConnect_AddToDataDefinition{};
    decltype(&::SimConnect_RequestDataOnSimObject) SimConnect_RequestDataOnSimObject{};
    decltype(&::SimConnect_RequestDataOnSimObjectType) SimConnect_RequestDataOnSimObjectType{};
    decltype(&::SimConnect_AddToFacilityDefinition) SimConnect_AddToFacilityDefinition{};
    decltype(&::SimConnect_RequestFacilityData) SimConnect_RequestFacilityData{};
    decltype(&::SimConnect_RequestAllFacilities) SimConnect_RequestAllFacilities{};
    decltype(&::SimConnect_RequestFacilitiesList_EX1) SimConnect_RequestFacilitiesList_EX1{};
    decltype(&::SimConnect_GetNextDispatch) SimConnect_GetNextDispatch{};
    decltype(&::SimConnect_MapClientEventToSimEvent) SimConnect_MapClientEventToSimEvent{};
    decltype(&::SimConnect_TransmitClientEvent) SimConnect_TransmitClientEvent{};
    decltype(&::SimConnect_SubscribeToSystemEvent) SimConnect_SubscribeToSystemEvent{};
    decltype(&::SimConnect_SubscribeToCommBusEvent) SimConnect_SubscribeToCommBusEvent{};
    decltype(&::SimConnect_CallCommBusEvent) SimConnect_CallCommBusEvent{};
};

inline Api api;
inline HMODULE module{};
inline std::string loadedFrom;

inline std::wstring widen(std::string_view text) {
    if (text.empty()) return {};
    const int size = MultiByteToWideChar(CP_UTF8, 0, text.data(),
                                         static_cast<int>(text.size()), nullptr, 0);
    if (size <= 0) return {};
    std::wstring out(static_cast<std::size_t>(size), L'\0');
    MultiByteToWideChar(CP_UTF8, 0, text.data(), static_cast<int>(text.size()),
                        out.data(), size);
    return out;
}

inline std::string narrow(std::wstring_view text) {
    if (text.empty()) return {};
    const int size = WideCharToMultiByte(CP_UTF8, 0, text.data(),
                                         static_cast<int>(text.size()),
                                         nullptr, 0, nullptr, nullptr);
    if (size <= 0) return {};
    std::string out(static_cast<std::size_t>(size), '\0');
    WideCharToMultiByte(CP_UTF8, 0, text.data(), static_cast<int>(text.size()),
                        out.data(), size, nullptr, nullptr);
    return out;
}

inline std::string directoryOf(std::string_view path) {
    const auto pos = path.find_last_of("\\/");
    return pos == std::string_view::npos ? std::string{} : std::string(path.substr(0, pos));
}

inline std::string envValue(const char* name) {
    const auto wideName = widen(name);
    const DWORD needed = GetEnvironmentVariableW(wideName.c_str(), nullptr, 0);
    if (needed == 0 || needed > 32768) return {};
    std::wstring value(needed, L'\0');
    const DWORD written = GetEnvironmentVariableW(wideName.c_str(), value.data(), needed);
    if (written == 0 || written >= needed) return {};
    value.resize(written);
    return narrow(value);
}

inline std::string registryString(HKEY root, const wchar_t* subKey, const wchar_t* value) {
    HKEY key{};
    if (RegOpenKeyExW(root, subKey, 0, KEY_READ, &key) != ERROR_SUCCESS) return {};
    wchar_t buffer[4096]{};
    DWORD bytes = sizeof buffer;
    DWORD type = 0;
    const LSTATUS ok = RegQueryValueExW(key, value, nullptr, &type,
                                        reinterpret_cast<LPBYTE>(buffer), &bytes);
    RegCloseKey(key);
    if (ok != ERROR_SUCCESS || (type != REG_SZ && type != REG_EXPAND_SZ)) return {};
    buffer[4095] = L'\0';
    return narrow(buffer);
}

// Directory of the running simulator executable: the most reliable source,
// because connecting requires the sim to be running anyway.
inline std::string runningSimDirectory() {
    const HANDLE snapshot = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
    if (snapshot == INVALID_HANDLE_VALUE) return {};
    PROCESSENTRY32W entry{};
    entry.dwSize = sizeof entry;
    std::string found;
    for (BOOL ok = Process32FirstW(snapshot, &entry); ok && found.empty();
         ok = Process32NextW(snapshot, &entry)) {
        const std::wstring name(entry.szExeFile);
        if (_wcsicmp(name.c_str(), L"FlightSimulator2024.exe") != 0) continue;
        const HANDLE process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE,
                                           entry.th32ProcessID);
        if (!process) continue;
        wchar_t path[4096]{};
        DWORD size = 4096;
        if (QueryFullProcessImageNameW(process, 0, path, &size))
            found = directoryOf(narrow(std::wstring_view(path, size)));
        CloseHandle(process);
    }
    CloseHandle(snapshot);
    return found;
}

// Install locations recorded by Steam / Microsoft Store / Xbox installers.
inline std::vector<std::string> installDirectories() {
    std::vector<std::string> dirs;
    auto add = [&dirs](std::string dir) {
        if (!dir.empty()) dirs.push_back(std::move(dir));
    };
    // Uninstall registry entries whose display name is MSFS 2024.
    for (const wchar_t* rootPath : {L"SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall",
                                    L"SOFTWARE\\WOW6432Node\\Microsoft\\Windows\\CurrentVersion\\Uninstall"}) {
        HKEY root{};
        if (RegOpenKeyExW(HKEY_LOCAL_MACHINE, rootPath, 0, KEY_READ, &root) != ERROR_SUCCESS)
            continue;
        for (DWORD i = 0;; ++i) {
            wchar_t sub[512]{};
            DWORD subSize = 512;
            if (RegEnumKeyExW(root, i, sub, &subSize, nullptr, nullptr, nullptr, nullptr)
                != ERROR_SUCCESS) break;
            const std::wstring subKey = std::wstring(rootPath) + L"\\" + sub;
            const std::string display = registryString(HKEY_LOCAL_MACHINE, subKey.c_str(), L"DisplayName");
            if (display.find("Flight Simulator 2024") == std::string::npos) continue;
            add(registryString(HKEY_LOCAL_MACHINE, subKey.c_str(), L"InstallLocation"));
        }
        RegCloseKey(root);
    }
    // Steam: main library plus every library in libraryfolders.vdf.
    std::vector<std::string> steamRoots;
    const std::string steamPath = registryString(HKEY_CURRENT_USER, L"Software\\Valve\\Steam", L"SteamPath");
    if (!steamPath.empty()) steamRoots.push_back(steamPath);
    steamRoots.emplace_back(R"(C:\Program Files (x86)\Steam)");
    for (const auto& steam : steamRoots) {
        add(joinPath(joinPath(joinPath(steam, "steamapps"), "common"),
                     "Microsoft Flight Simulator 2024"));
        std::ifstream vdf(std::filesystem::path(widen(joinPath(joinPath(steam, "steamapps"), "libraryfolders.vdf"))),
                          std::ios::binary);
        if (!vdf) continue;
        const std::string text((std::istreambuf_iterator<char>(vdf)),
                               std::istreambuf_iterator<char>());
        // Extract every "path" "<dir>" value; bounded and parse-tolerant.
        for (std::size_t pos = 0; pos < text.size();) {
            const auto key = text.find("\"path\"", pos);
            if (key == std::string::npos) break;
            const auto open = text.find('"', key + 6);
            if (open == std::string::npos) break;
            const auto close = text.find('"', open + 1);
            if (close == std::string::npos) break;
            std::string library = text.substr(open + 1, close - open - 1);
            std::string unescaped;
            for (std::size_t i = 0; i < library.size(); ++i) {
                if (library[i] == '\\' && i + 1 < library.size() && library[i + 1] == '\\') ++i;
                unescaped += library[i];
            }
            add(joinPath(joinPath(joinPath(unescaped, "steamapps"), "common"),
                         "Microsoft Flight Simulator 2024"));
            pos = close + 1;
        }
    }
    // Xbox app / Microsoft Store default layouts on common drives.
    for (const char drive : {'C', 'D', 'E', 'F'}) {
        const std::string root = std::string(1, drive) + ":\\XboxGames\\Microsoft Flight Simulator 2024";
        add(root);
        add(joinPath(root, "Content"));
    }
    return dirs;
}

inline std::string bridgeDirectory() {
    wchar_t path[4096]{};
    const DWORD size = GetModuleFileNameW(nullptr, path, 4096);
    if (size == 0 || size >= 4096) return {};
    return directoryOf(narrow(std::wstring_view(path, size)));
}

inline bool tryLoad(const std::string& candidate) {
    const std::wstring wide = widen(candidate);
    if (wide.empty() || !std::filesystem::path(wide).is_absolute()) return false;
    if (GetFileAttributesW(wide.c_str()) == INVALID_FILE_ATTRIBUTES) return false;
    // The game directory must be searchable for the DLL's own dependencies.
    const std::wstring dir = widen(directoryOf(candidate));
    DLL_DIRECTORY_COOKIE cookie = nullptr;
    if (!dir.empty()) cookie = AddDllDirectory(dir.c_str());
    HMODULE loaded = LoadLibraryExW(
        wide.c_str(), nullptr,
        LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_SYSTEM32
            | LOAD_LIBRARY_SEARCH_USER_DIRS);
    if (cookie) RemoveDllDirectory(cookie);
    if (!loaded) return false;
    Api resolved;
    bool complete = true;
    auto resolve = [&loaded, &complete](const char* name, auto& slot) {
        using Fn = std::remove_reference_t<decltype(slot)>;
        slot = reinterpret_cast<Fn>(GetProcAddress(loaded, name));
        if (!slot) complete = false;
    };
    resolve("SimConnect_Open", resolved.SimConnect_Open);
    resolve("SimConnect_Close", resolved.SimConnect_Close);
    resolve("SimConnect_AddToDataDefinition", resolved.SimConnect_AddToDataDefinition);
    resolve("SimConnect_RequestDataOnSimObject", resolved.SimConnect_RequestDataOnSimObject);
    resolve("SimConnect_RequestDataOnSimObjectType", resolved.SimConnect_RequestDataOnSimObjectType);
    resolve("SimConnect_AddToFacilityDefinition", resolved.SimConnect_AddToFacilityDefinition);
    resolve("SimConnect_RequestFacilityData", resolved.SimConnect_RequestFacilityData);
    resolve("SimConnect_RequestAllFacilities", resolved.SimConnect_RequestAllFacilities);
    resolve("SimConnect_RequestFacilitiesList_EX1", resolved.SimConnect_RequestFacilitiesList_EX1);
    resolve("SimConnect_GetNextDispatch", resolved.SimConnect_GetNextDispatch);
    resolve("SimConnect_MapClientEventToSimEvent", resolved.SimConnect_MapClientEventToSimEvent);
    resolve("SimConnect_TransmitClientEvent", resolved.SimConnect_TransmitClientEvent);
    resolve("SimConnect_SubscribeToSystemEvent", resolved.SimConnect_SubscribeToSystemEvent);
    resolve("SimConnect_SubscribeToCommBusEvent", resolved.SimConnect_SubscribeToCommBusEvent);
    // Optional: terrain query must not disable existing simulator functions.
    resolved.SimConnect_CallCommBusEvent = reinterpret_cast<decltype(resolved.SimConnect_CallCommBusEvent)>(
        GetProcAddress(loaded, "SimConnect_CallCommBusEvent"));
    if (!complete) {
        FreeLibrary(loaded);
        return false;
    }
    api = resolved;
    module = loaded;
    loadedFrom = candidate;
    return true;
}

// Loads the first candidate that exists and exports the full API surface.
// Returns false (fail-closed) when no compliant copy is present.
inline bool load() {
    if (module) return true;
    DiscoveryInputs inputs;
    inputs.overrideDllPath = envValue("CHINESE_AI_ATC_SIMCONNECT_DLL");
    inputs.runningSimDirectory = runningSimDirectory();
    inputs.installDirectories = installDirectories();
    inputs.bridgeDirectory = bridgeDirectory();
    for (const char* name : {"MSFS2024_SDK", "MSFS_SDK"}) {
        const std::string root = envValue(name);
        if (!root.empty()) inputs.sdkRoots.push_back(root);
    }
    inputs.sdkRoots.emplace_back(R"(C:\MSFS 2024 SDK)");
    inputs.sdkRoots.emplace_back(R"(C:\MSFS SDK)");
    for (const auto& candidate : candidateDllPaths(inputs))
        if (tryLoad(candidate)) return true;
    return false;
}
} // namespace simconnect_runtime

#define SimConnect_Open simconnect_runtime::api.SimConnect_Open
#define SimConnect_Close simconnect_runtime::api.SimConnect_Close
// Function pointers do not inherit default arguments from SimConnect.h.
// Calls below explicitly pass the SDK defaults.
#define SimConnect_AddToDataDefinition simconnect_runtime::api.SimConnect_AddToDataDefinition
#define SimConnect_RequestDataOnSimObject simconnect_runtime::api.SimConnect_RequestDataOnSimObject
#define SimConnect_RequestDataOnSimObjectType simconnect_runtime::api.SimConnect_RequestDataOnSimObjectType
#define SimConnect_AddToFacilityDefinition simconnect_runtime::api.SimConnect_AddToFacilityDefinition
#define SimConnect_RequestFacilityData simconnect_runtime::api.SimConnect_RequestFacilityData
#define SimConnect_RequestAllFacilities simconnect_runtime::api.SimConnect_RequestAllFacilities
#define SimConnect_RequestFacilitiesList_EX1 simconnect_runtime::api.SimConnect_RequestFacilitiesList_EX1
#define SimConnect_GetNextDispatch simconnect_runtime::api.SimConnect_GetNextDispatch
#define SimConnect_MapClientEventToSimEvent simconnect_runtime::api.SimConnect_MapClientEventToSimEvent
#define SimConnect_TransmitClientEvent simconnect_runtime::api.SimConnect_TransmitClientEvent
#define SimConnect_SubscribeToSystemEvent simconnect_runtime::api.SimConnect_SubscribeToSystemEvent
#define SimConnect_SubscribeToCommBusEvent simconnect_runtime::api.SimConnect_SubscribeToCommBusEvent

namespace {
using namespace yunji::sim;
using Clock = std::chrono::steady_clock;
using namespace std::chrono_literals;
constexpr DWORD telemetryDefinition = 101, telemetryRequest = 102, facilityDefinition = 103,
                facilityRequest = 104, pauseEvent = 105, flightEvent = 106, frameEvent = 107, pausedFrameEvent = 108, positionEvent = 109, weatherDefinition = 110, weatherRequest = 111, inventoryRequest = 112,
                runningEvent = 115, tuneCom1Event = 116, tuneCom2Event = 117,
                standbyCom1Event = 136, standbyCom2Event = 137,
                swapCom1Event = 138, swapCom2Event = 139, pushbackEvent = 140;
constexpr std::array<DWORD, 3> radioDefinitions{118, 119, 120};
constexpr std::array<DWORD, 3> radioRequests{121, 122, 123};
constexpr std::array<DWORD, 4> controlDefinitions{141, 142, 143, 147};
constexpr std::array<DWORD, 4> controlRequests{144, 145, 146, 148};
constexpr DWORD trafficDefinition = 124;
constexpr DWORD metarCommBusEvent = 125;
constexpr DWORD userIdentityDefinition = 126, userIdentityRequest = 127;
constexpr char metarCommBusEventName[] = "ChineseAiAtc.Metar.Result.v1";
constexpr std::uint32_t firstTrafficRequest = 0x40000000u;
constexpr DWORD trafficRadiusMeters = 100000;
constexpr std::size_t trafficDefinitionElements = traffic::definition_element_count;
constexpr std::size_t trafficDefinitionBytes = trafficDefinitionElements * sizeof(double);
constexpr auto trafficInterval = 2s;
constexpr auto trafficTimeout = 1500ms;
constexpr auto airportTimeout = 15s;
constexpr auto inventoryTimeout = 45s;
std::atomic<bool> stopping = false;
// Set only for a live flight with a requested airport, never for scan tools.
LiveOutput* liveOutput{};

BOOL WINAPI consoleControl(DWORD event) {
    if (event == CTRL_C_EVENT || event == CTRL_BREAK_EVENT || event == CTRL_CLOSE_EVENT) {
        stopping = true;
        return TRUE;
    }
    return FALSE;
}

void line(std::string json, bool telemetry = false) {
    if (liveOutput) {
        if (!liveOutput->send(std::move(json), telemetry)) stopping = true;
        return;
    }
    std::cout << json << '\n' << std::flush;
    if (!std::cout) stopping = true;
}

void status(const char* code, std::optional<long> error = {}) {
    std::ostringstream json;
    json << "{\"type\":\"connection\",\"status\":";
    quoted(json, code);
    if (error) json << ",\"code\":" << *error;
    json << '}';
    line(json.str());
}

struct Fields { const char* var; const char* unit; };
constexpr Fields vars[] {
    {"PLANE LATITUDE", "degrees"}, {"PLANE LONGITUDE", "degrees"},
    {"INDICATED ALTITUDE", "feet"}, {"PLANE ALTITUDE", "feet"},
    {"GROUND VELOCITY", "knots"}, {"VERTICAL SPEED", "feet per minute"},
    {"SIM ON GROUND", "bool"},
    {"AIRCRAFT AGL", "feet"}, {"GROUND ALTITUDE", "feet"},
    {"PLANE HEADING DEGREES TRUE", "degrees"},
};
constexpr std::array<std::array<Fields, 2>, 4> controlVars{{
    {{{"AUTOPILOT AVAILABLE", "bool"}, {"AUTOPILOT MASTER", "bool"}}},
    {{{"FLAPS AVAILABLE", "bool"}, {"FLAPS HANDLE INDEX", "number"}}},
    {{{"IS GEAR RETRACTABLE", "bool"}, {"GEAR HANDLE POSITION", "percent over 100"}}},
    {{{"AIRSPEED INDICATED", "knots"}, {nullptr, nullptr}}},
}};
constexpr Fields weatherVars[] {
    {"PRESSURE ALTITUDE", "feet"}, {"KOHLSMAN SETTING MB:1", "millibar"},
    {"AMBIENT PRESSURE", "millibar"}, {"KOHLSMAN SETTING STD:1", "bool"},
    {"AMBIENT WIND VELOCITY", "knots"}, {"AMBIENT WIND DIRECTION", "degrees"},
    {"AMBIENT VISIBILITY", "meters"}, {"AMBIENT TEMPERATURE", "celsius"},
    {"AMBIENT PRECIP RATE", "millimeters of water"}, {"AMBIENT PRECIP STATE", nullptr},
};

constexpr std::array<Fields, 2> radioFrequencyVars{{
    {"COM ACTIVE FREQUENCY:1", "Hz"}, {"COM ACTIVE FREQUENCY:2", "Hz"},
}};
constexpr std::array<Fields, 3> radioTransmitVars{{
    {"COM TRANSMIT:1", "bool"}, {"COM TRANSMIT:2", "bool"}, {"COM TRANSMIT:3", "bool"},
}};

template<class T> std::string sdkIdent(const T& row) {
    if constexpr (requires { row.ident; }) return Reader(std::as_bytes(std::span(row.ident))).ascii(sizeof row.ident);
    else if constexpr (requires { row.Ident; }) return Reader(std::as_bytes(std::span(row.Ident))).ascii(sizeof row.Ident);
    else return Reader(std::as_bytes(std::span(row.Icao))).ascii(sizeof row.Icao);
}

template<class T> std::string sdkRegion(const T& row) {
    if constexpr (requires { row.region; }) return Reader(std::as_bytes(std::span(row.region))).ascii(sizeof row.region);
    else if constexpr (requires { row.Region; }) return Reader(std::as_bytes(std::span(row.Region))).ascii(sizeof row.Region);
    else return {};
}

// Separate SDK connection and definition: procedure packets never enter the
// live telemetry or airport-map state machines. The Host validates the tree.
int queryNavigation(const std::string& ident, bool includeConstraints) {
    struct Connection {
        HANDLE handle{};
        ~Connection() { if (handle) SimConnect_Close(handle); }
    } connection;
    constexpr DWORD definition = 0x1800, request = 0x1801;
    auto fail = [&](const char* code) { status(code); return 3; };
    if (FAILED(SimConnect_Open(&connection.handle, "Chinese AI ATC Pro Navigation",
        nullptr, 0, nullptr, 0))) return fail("navigation_open_failed");
    for (const auto* field : navigation_definition(includeConstraints))
        if (FAILED(SimConnect_AddToFacilityDefinition(connection.handle, definition, field)))
            return fail("navigation_definition_failed");
    if (FAILED(SimConnect_RequestFacilityData(connection.handle, definition, request, ident.c_str(), "")))
        return fail("navigation_request_failed");
    const auto deadline = Clock::now() + airportTimeout;
    bool opened = false;
    std::size_t rows = 0;
    while (!stopping && Clock::now() < deadline) {
        SIMCONNECT_RECV* p{};
        DWORD size{};
        if (FAILED(SimConnect_GetNextDispatch(connection.handle, &p, &size)) || !p) {
            Sleep(5);
            continue;
        }
        if (size < sizeof(SIMCONNECT_RECV) || p->dwSize > size) return fail("navigation_bad_packet");
        if (p->dwID == SIMCONNECT_RECV_ID_OPEN) {
            opened = true;
            status("connected");
        } else if (p->dwID == SIMCONNECT_RECV_ID_EXCEPTION || p->dwID == SIMCONNECT_RECV_ID_QUIT) {
            return fail("navigation_sdk_error");
        } else if (p->dwID == SIMCONNECT_RECV_ID_FACILITY_DATA_END) {
            if (p->dwSize < sizeof(SIMCONNECT_RECV_FACILITY_DATA_END)) return fail("navigation_bad_end");
            if (static_cast<SIMCONNECT_RECV_FACILITY_DATA_END*>(p)->RequestId != request) continue;
            if (!opened || rows == 0) return fail("navigation_missing_rows");
            std::ostringstream json;
            json << "{\"type\":\"navigationResult\",\"icao\":";
            quoted(json, ident);
            json << ",\"status\":\"complete\"}";
            line(json.str());
            return 0;
        } else if (p->dwID == SIMCONNECT_RECV_ID_FACILITY_DATA) {
            if (p->dwSize < sizeof(SIMCONNECT_RECV_FACILITY_DATA)) return fail("navigation_bad_row");
            const auto& m = *static_cast<SIMCONNECT_RECV_FACILITY_DATA*>(p);
            if (m.UserRequestId != request) continue;
            if (!opened || ++rows > 100000) return fail("navigation_row_limit");
            const auto* start = reinterpret_cast<const std::byte*>(p);
            const auto* data = reinterpret_cast<const std::byte*>(&m.Data);
            const auto offset = static_cast<std::size_t>(data - start);
            if (offset > p->dwSize) return fail("navigation_bad_payload");
            Reader r(std::span<const std::byte>(data, p->dwSize - offset));
            std::ostringstream json;
            json << std::setprecision(15) << "{\"type\":\"navigation\",\"icao\":";
            quoted(json, ident);
            json << ",\"id\":" << m.UniqueRequestId << ",\"parent\":" << m.ParentUniqueRequestId
                << ",\"index\":" << m.ItemIndex << ",\"listSize\":" << m.ListSize
                << ",\"listItem\":" << (m.IsListItem ? "true" : "false");
            auto kind = [&](const char* v) { json << ",\"kind\":"; quoted(json, v); };
            auto integer = [&](const char* key) { json << ",\"" << key << "\":" << r.next<std::int32_t>(); };
            auto real = [&](const char* key) { json << ",\"" << key << "\":" << r.next<double>(); };
            auto str = [&](const char* key) {
                auto value = r.ascii(8);
                while (!value.empty() && value.back() == ' ') value.pop_back();
                json << ",\"" << key << "\":";
                quoted(json, value);
            };
            switch (m.Type) {
            case SIMCONNECT_FACILITY_DATA_AIRPORT:
                kind("airport"); str("reportedIcao"); str("region"); integer("departures"); integer("arrivals"); break;
            case SIMCONNECT_FACILITY_DATA_DEPARTURE:
            case SIMCONNECT_FACILITY_DATA_ARRIVAL:
                kind(m.Type == SIMCONNECT_FACILITY_DATA_DEPARTURE ? "sid" : "star");
                str("name"); integer("runways"); integer("transitions"); integer("legs"); break;
            case SIMCONNECT_FACILITY_DATA_RUNWAY_TRANSITION:
                kind("runway"); integer("number"); integer("designator"); integer("legs"); break;
            case SIMCONNECT_FACILITY_DATA_ENROUTE_TRANSITION:
                kind("transition"); str("name"); integer("legs"); break;
            case SIMCONNECT_FACILITY_DATA_APPROACH_LEG: {
                kind("leg"); integer("legType"); str("fix"); str("region"); integer("fixType");
                real("lat"); real("lon");
                // SDK fields are INT32 descriptors and FLOAT32 values (metres/KIAS).
                // An inactive/unsupported value may be non-finite; preserve unknown
                // as null, not zero. Reader still rejects truncated payloads.
                auto optionalFloat = [&](const char* key) {
                    const auto value = std::bit_cast<float>(r.next<std::uint32_t>());
                    json << ",\"" << key << "\":";
                    if (std::isfinite(value)) json << value; else json << "null";
                };
                if (includeConstraints) {
                    integer("altitudeDescriptor"); optionalFloat("altitude1M"); optionalFloat("altitude2M");
                    integer("speedDescriptor"); optionalFloat("speedLimitKias");
                }
                break;
            }
            default: return fail("navigation_unexpected_row");
            }
            if (!r.ok) return fail("navigation_bad_payload");
            json << '}';
            line(json.str());
        }
    }
    return fail("navigation_timeout");
}

// Bounded per-OFP batch. SDK ambiguity lists supply typed ICAO/region/coordinates;
// a matching name alone is never treated as a verified route fix.
template<class T> DWORD minimalRequest(const T& m) {
    if constexpr (requires { m.RequestID; }) return m.RequestID;
    else if constexpr (requires { m.RequestId; }) return m.RequestId;
    else return m.dwRequestID;
}
template<class T> DWORD minimalCount(const T& m) {
    if constexpr (requires { m.ArraySize; }) return m.ArraySize;
    else return m.dwArraySize;
}
template<class T> DWORD minimalPage(const T& m) {
    if constexpr (requires { m.EntryNumber; }) return m.EntryNumber;
    else return m.dwEntryNumber;
}
template<class T> DWORD minimalPages(const T& m) {
    if constexpr (requires { m.OutOf; }) return m.OutOf;
    else return m.dwOutOf;
}
template<class T> auto minimalRows(const T& m) {
    if constexpr (requires { m.rgData[0]; }) return &m.rgData[0];
    else return &m.Data[0];
}
template<class T> std::string shortField(const T& field) {
    Reader reader(std::as_bytes(std::span(field)));
    auto str = reader.ascii(sizeof field);
    while (!str.empty() && str.back() == ' ') str.pop_back();
    return str;
}

// Isolated short-lived read-only connection: no telemetry/control side effects.
int queryTerrainSamples(int argc, char** argv) {
    auto fail = [](const char* code) { status(code); return 3; };
    if (argc < 4 || argc > 3 + static_cast<int>(terrain_query::maximum_points))
        return fail("terrain_invalid_request");
    const std::string_view id = argv[2];
    std::vector<std::string_view> points;
    for (int i = 3; i < argc; ++i) points.emplace_back(argv[i]);
    const auto request = terrain_query::request(id, points);
    if (!request) return fail("terrain_invalid_request");
    if (!simconnect_runtime::api.SimConnect_CallCommBusEvent) return fail("terrain_commbus_unavailable");
    struct Connection {
        HANDLE handle{};
        ~Connection() { if (handle) SimConnect_Close(handle); }
    } connection;
    if (FAILED(SimConnect_Open(&connection.handle, "Chinese AI ATC Pro Terrain", nullptr, 0, nullptr, 0)))
        return fail("terrain_open_failed");
    constexpr DWORD eventId = 0x2500;
    const auto deadline = Clock::now() + 8s;
    bool sent = false;
    while (!stopping && Clock::now() < deadline) {
        SIMCONNECT_RECV* p{}; DWORD size{};
        if (FAILED(SimConnect_GetNextDispatch(connection.handle, &p, &size)) || !p) {
            Sleep(5); continue;
        }
        if (size < sizeof(SIMCONNECT_RECV) || p->dwSize > size || p->dwSize < sizeof(SIMCONNECT_RECV))
            return fail("terrain_bad_packet");
        if (p->dwID == SIMCONNECT_RECV_ID_QUIT || p->dwID == SIMCONNECT_RECV_ID_EXCEPTION)
            return fail("terrain_connection_failed");
        if (p->dwID == SIMCONNECT_RECV_ID_OPEN) {
            if (sent) return fail("terrain_duplicate_open");
            if (FAILED(SimConnect_SubscribeToCommBusEvent(connection.handle, eventId, terrain_query::result_event))
                || FAILED(simconnect_runtime::api.SimConnect_CallCommBusEvent(connection.handle,
                    terrain_query::request_event, SIMCONNECT_COMM_BUS_BROADCAST_TO_JS,
                    static_cast<DWORD>(request->size() + 1), request->c_str())))
                return fail("terrain_request_failed");
            sent = true;
            status("connected");
        } else if (sent && p->dwID == SIMCONNECT_RECV_ID_COMM_BUS) {
            constexpr auto offset = offsetof(SIMCONNECT_RECV_COMM_BUS, rgData);
            if (p->dwSize <= offset) continue;
            const auto* event = reinterpret_cast<const SIMCONNECT_RECV_COMM_BUS*>(p);
            if (event->uEventID != eventId) continue;
            const auto payload = coherent_metar::bounded_single_packet_payload(event->dwEntryNumber,
                event->dwOutOf, std::string_view(reinterpret_cast<const char*>(p), p->dwSize), offset);
            if (!payload) continue;
            const auto result = terrain_query::response(*payload, id, points.size());
            if (!result) continue;
            std::ostringstream json;
            json << "{\"type\":\"terrainSamples\",\"source\":\"MSFS2024_COHERENT_PROFILE_CUT\",\"requestId\":";
            quoted(json, id);
            json << ",\"unit\":\"metersAMSL\",\"elevations\":[" << std::setprecision(17);
            for (std::size_t i = 0; i < result->size(); ++i) {
                if (i) json << ',';
                json << (*result)[i];
            }
            json << "]}";
            line(json.str());
            return 0;
        }
    }
    return fail("terrain_timeout");
}

int queryNavigationFixes(int argc, char** argv) {
    struct Candidate { std::string region; Pos position; };
    struct Query {
        char kind{};
        std::string ident;
        std::vector<Candidate> candidates;
        std::unordered_set<DWORD> pages;
        DWORD totalPages{};
        bool minimal{}, ended{}, bad{};
    };
    if (argc < 3 || argc > 130) { status("invalid_fix_batch"); return 64; }
    std::vector<Query> queries;
    for (int i=2; i<argc; ++i) {
        std::string arg=argv[i];
        if (arg.size()<3 || arg[1]!=':' || (arg[0]!='W' && arg[0]!='V' && arg[0]!='N')) {
            status("invalid_fix_batch"); return 64;
        }
        Query query;
        query.kind=arg[0]; query.ident=arg.substr(2);
        if (!normalizeIdent(query.ident,1,5) || std::any_of(queries.begin(),queries.end(),[&](const auto& q) {
            return q.kind==query.kind && q.ident==query.ident;
        })) { status("invalid_fix_batch"); return 64; }
        queries.push_back(std::move(query));
    }
    struct Connection {
        HANDLE handle{};
        ~Connection() { if(handle) SimConnect_Close(handle); }
    } connection;
    auto fail=[](const char* code) { status(code); return 3; };
    if (FAILED(SimConnect_Open(&connection.handle,"Chinese AI ATC Pro Route Fixes",nullptr,0,nullptr,0)))
        return fail("fix_open_failed");
    constexpr DWORD first=0x2400, waypoint=0x2300, vor=0x2301, ndb=0x2302;
    auto define=[&](DWORD id, std::initializer_list<const char*> fields) {
        for (auto field:fields) if (FAILED(SimConnect_AddToFacilityDefinition(connection.handle,id,field))) return false;
        return true;
    };
    if (!define(waypoint,{"OPEN WAYPOINT","LATITUDE","LONGITUDE","ICAO","REGION","CLOSE WAYPOINT"})
        || !define(vor,{"OPEN VOR","VOR_LATITUDE","VOR_LONGITUDE","IS_NAV","CLOSE VOR"})
        || !define(ndb,{"OPEN NDB","LATITUDE","LONGITUDE","CLOSE NDB"}))
        return fail("fix_definition_failed");
    const auto deadline=Clock::now()+airportTimeout;
    bool opened=false;
    while (!stopping && Clock::now()<deadline) {
        SIMCONNECT_RECV* p{}; DWORD size{};
        if (FAILED(SimConnect_GetNextDispatch(connection.handle,&p,&size)) || !p) { Sleep(5); continue; }
        if (size<sizeof(SIMCONNECT_RECV) || p->dwSize>size || p->dwSize<sizeof(SIMCONNECT_RECV))
            return fail("fix_bad_packet");
        if (p->dwID==SIMCONNECT_RECV_ID_OPEN) {
            if (opened) return fail("fix_duplicate_open");
            opened=true;
            status("connected");
            for(std::size_t i=0;i<queries.size();++i) {
                auto& q=queries[i];
                const auto definition=q.kind=='W'?waypoint:q.kind=='V'?vor:ndb;
                if(FAILED(SimConnect_RequestFacilityData(connection.handle,definition,first+static_cast<DWORD>(i),
                    q.ident.c_str(),""))) q.bad=q.ended=true;
            }
        } else if(p->dwID==SIMCONNECT_RECV_ID_QUIT) return fail("fix_disconnected");
        else if(p->dwID==SIMCONNECT_RECV_ID_EXCEPTION) {
            // Missing identifiers may raise asynchronous SDK exceptions. Do not
            // infer missing/complete; any request without terminal proof times out.
            if(!opened) return fail("fix_sdk_error");
        } else if(p->dwID==SIMCONNECT_RECV_ID_FACILITY_DATA) {
            if(p->dwSize<sizeof(SIMCONNECT_RECV_FACILITY_DATA)) return fail("fix_bad_data");
            const auto& m=*static_cast<SIMCONNECT_RECV_FACILITY_DATA*>(p);
            if(m.UserRequestId<first || m.UserRequestId-first>=queries.size()) return fail("fix_wrong_request");
            auto& q=queries[m.UserRequestId-first];
            const auto expected=q.kind=='W'?SIMCONNECT_FACILITY_DATA_WAYPOINT:
                q.kind=='V'?SIMCONNECT_FACILITY_DATA_VOR:SIMCONNECT_FACILITY_DATA_NDB;
            if(q.ended || q.minimal || m.Type!=expected || m.ParentUniqueRequestId!=0 || m.IsListItem
                || !q.candidates.empty()) { q.bad=true; continue; }
            const auto* data=reinterpret_cast<const std::byte*>(&m.Data);
            const auto offset=static_cast<std::size_t>(data-reinterpret_cast<const std::byte*>(p));
            if (offset>p->dwSize) { q.bad=true; continue; }
            Reader r(std::span<const std::byte>(data,p->dwSize-offset));
            Pos pos{r.next<double>(),r.next<double>()};
            std::string region;
            if (q.kind=='W') {
                auto ident=r.ascii(8); region=r.ascii(8);
                if(!normalizeIdent(ident,1,5) || ident!=q.ident || !normalizeIdent(region,0,2)) r.ok=false;
            } else if (q.kind=='V' && r.next<std::int32_t>()!=1) r.ok=false;
            if(!r.ok || !valid(pos)) q.bad=true;
            else q.candidates.push_back({region,pos});
        } else if(p->dwID==SIMCONNECT_RECV_ID_FACILITY_DATA_END) {
            if(p->dwSize<sizeof(SIMCONNECT_RECV_FACILITY_DATA_END)) return fail("fix_bad_end");
            const auto req=static_cast<SIMCONNECT_RECV_FACILITY_DATA_END*>(p)->RequestId;
            if(req<first || req-first>=queries.size()) return fail("fix_wrong_end");
            auto& q=queries[req-first];
            if(q.ended && !q.minimal) q.bad=true;
            // Minimal list pages, not DATA_END, are its completeness proof.
            if(!q.minimal) q.ended=true;
        } else if(p->dwID==SIMCONNECT_RECV_ID_FACILITY_MINIMAL_LIST) {
            // SDK releases use slightly different member capitalization.
            if(p->dwSize<sizeof(SIMCONNECT_RECV_FACILITY_MINIMAL_LIST)) return fail("fix_bad_list_header");
            const auto& m=*static_cast<SIMCONNECT_RECV_FACILITY_MINIMAL_LIST*>(p);
            const auto* rows=minimalRows(m);
            const auto offset=static_cast<std::size_t>(reinterpret_cast<const std::byte*>(rows)
                -reinterpret_cast<const std::byte*>(p));
            if(offset>p->dwSize) return fail("fix_bad_list");
            const auto req=minimalRequest(m), count=minimalCount(m), page=minimalPage(m), total=minimalPages(m);
            if(req<first || req-first>=queries.size()) return fail("fix_wrong_list");
            auto& q=queries[req-first];
            if(q.ended || (!q.minimal && !q.candidates.empty()) || total==0 || total>128
                || page>=total || count>512 || count>(p->dwSize-offset)/sizeof(*rows)
                || (q.totalPages && q.totalPages!=total) || !q.pages.insert(page).second) {
                q.bad=true; q.ended=true; continue;
            }
            q.minimal=true; q.totalPages=total;
            for(DWORD j=0;j<count;++j) {
                const auto& row=rows[j];
                auto ident=shortField(row.icao.Ident);
                auto region=shortField(row.icao.Region);
                if(!normalizeIdent(ident,1,5) || ident!=q.ident || !normalizeIdent(region,0,2)) {
                    q.bad=true; continue;
                }
                if(row.icao.Type!=q.kind) continue;
                Pos pos{row.lla.Latitude,row.lla.Longitude};
                if(!valid(pos) || q.candidates.size()>=512) { q.bad=true; continue; }
                q.candidates.push_back({region,pos});
            }
            if(q.pages.size()==q.totalPages) q.ended=true;
        }
        if(opened && std::all_of(queries.begin(),queries.end(),[](const auto& q){return q.ended;})) break;
    }
    if(!opened) return fail("fix_open_timeout");
    for(const auto& q:queries) {
        std::ostringstream json;
        json<<std::setprecision(15)<<"{\"type\":\"routeFix\",\"ident\":";
        quoted(json,q.ident);
        json<<",\"kind\":";
        quoted(json,std::string(1,q.kind));
        json<<",\"status\":";
        // Empty successful response means only no typed candidate was returned.
        quoted(json,q.bad||!q.ended?"unavailable":"complete");
        json<<",\"candidates\":[";
        bool comma=false;
        if(!q.bad && q.ended) for(const auto& c:q.candidates) {
            if(comma) json<<',';
            comma=true;
            json<<"{\"region\":";
            quoted(json,c.region);
            json<<",\"lat\":"<<c.position.lat<<",\"lon\":"<<c.position.lon<<'}';
        }
        json<<"]}";
        line(json.str());
    }
    line("{\"type\":\"routeFixResult\",\"status\":\"complete\"}");
    return 0;
}

struct Runtime {
    HANDLE sim{};
    std::string icao;
    std::string region;
    FacilityProgress facility;
    LiveFacility liveFacility;
    bool facilityPending{};
    bool inventoryMode{};
    // PC-01 runtime nearby query: reality-bubble facility list filtered by
    // radius, protocol v1 JSON lines. No nationwide scan, no ledger needed.
    bool nearbyMode{};
    double nearbyLat{}, nearbyLon{}, nearbyRadiusNm{5};
    unsigned nearbyEmitted{};
    bool facilityOnlyMode{};
    bool facilityOnlyTerminal{};
    bool facilityOnlyComplete{};
    bool facilityBatchMode{};
    bool facilityBatchComplete{true};
    bool facilityDefinitionReady{};
    bool facilityDefinitionFailed{};
    std::vector<FacilityBatchRequest> facilityBatch;
    std::size_t facilityBatchIndex{};
    DWORD activeFacilityRequest{facilityRequest};
    bool inventoryTerminal{};
    InventoryProgress inventory;
    unsigned inventoryRejectionDiagnostics{};
    bool connectionOpen{};
    bool metarCommBusSubscribed{};
    bool telemStale{};
    std::optional<bool> paused;
    radio::Snapshot radioState;
    radio::StandbyReadback standby;
    radio::MetadataReadback metadata;
    radio::Guard radioGuard;
    radio::Framer commandFramer;
    HANDLE commandPipe{};
    std::array<bool, 2> radioMapped{};
    bool pushbackMapped{};
    std::optional<double> pushbackGroundSpeedKt{};
    std::uint64_t newestPushbackId{};
    bool pushbackActive{};
    std::optional<Clock::time_point> pushbackPendingUntil{};
    std::array<bool, 2> standbyMapped{};
    std::array<bool, 2> swapMapped{};
    std::array<radio::ObservationSequence, 2> radioSequences{};
    struct RawRadio {
        Clock::time_point observed;
        double tx;
        std::optional<int> khz;
    };
    std::array<std::optional<RawRadio>, 3> rawRadio{};
    std::array<bool, 3> radioRegistered{};
    std::optional<double> simRate;
    struct Weather {
        Clock::time_point observed;
        Pos samplePosition;
        weather::Sample values;
    };
    std::optional<Weather> weather;
    struct AircraftControl {
        Clock::time_point observed;
        std::uint64_t flight;
        aircraft_controls::Sample sample;
    };
    std::array<std::optional<AircraftControl>, 4> controls{};
    traffic::Batch trafficBatch;
    traffic::IdentityRegistry trafficIdentities;
    bool trafficDefinitionReady{};
    bool trafficPending{};
    std::uint32_t nextTrafficRequest{firstTrafficRequest};
    std::uint64_t trafficBaseSequence{};
    double trafficRequestElapsed{};
    Clock::time_point trafficDeadline{}, trafficNextRequest{};
    std::optional<Pos> latestPosition;
    std::string title;
    std::string userCallsign;
    bool identityInDefinition{};
    bool haveTitle{};
    std::uint64_t generation{1};
    std::uint64_t flightSequence{1};
    std::uint64_t seq{};
    Clock::time_point started{Clock::now()}, lastValid{started}, facilityDeadline{};
    Track tracks;

    ~Runtime() { if (sim) SimConnect_Close(sim); }

    void selectFacilityBatchRequest() {
        const auto& request = facilityBatch.at(facilityBatchIndex);
        icao = request.icao;
        region = request.region;
        facility = FacilityProgress{};
        activeFacilityRequest = 0x10000u + static_cast<DWORD>(facilityBatchIndex);
    }

    void flightTags(std::ostream& json) const {
        json << ",\"generation\":" << generation << ",\"requestId\":" << activeFacilityRequest
             << ",\"attempt\":" << liveFacility.attempt();
    }

    void facilityEnd(const char* reason, bool receivedEnd = false, bool transient = true) {
        facilityPending = false;
        const auto now = Clock::now();
        bool done = receivedEnd && facility.complete();
        if (liveOutput && liveFacility.expired(now)) reason = "sdk_timeout";
        else if (liveOutput && done && !liveFacility.indicesValid()) reason = "invalid_taxi_endpoint";
        else if (liveOutput && done && !liveFacility.hasTaxi()) reason = "missing_taxi_data";

        using Decision = LiveFacility::Decision;
        const auto outcome = liveOutput ? liveFacility.assess(now, done, transient && !stopping)
                                        : (done ? Decision::Complete : Decision::Failed);
        if (outcome == Decision::Retry) {
            std::ostringstream retry;
            retry << "{\"type\":\"facilityRetry\",\"icao\":";
            quoted(retry, icao);
            flightTags(retry);
            retry << ",\"reason\":";
            quoted(retry, reason);
            retry << '}';
            line(retry.str());
            return;
        }
        std::ostringstream json;
        const bool missingTaxi = outcome == Decision::MissingTaxi;
        done = missingTaxi || outcome == Decision::Complete;
        json << "{\"type\":\"facilityResult\",\"icao\":";
        quoted(json, icao);
        json << ",\"region\":";
        quoted(json, region);
        json << ",\"status\":";
        quoted(json, done ? "complete" : facility.any() ? "partial" : "unavailable");
        json << ",\"reason\":";
        quoted(json, done ? "sdk_end" : reason);
        if (liveOutput) {
            flightTags(json);
            json << ",\"taxiData\":";
            quoted(json, !done ? "unknown" : missingTaxi ? "missing" : "records-present");
            json << '}';
            liveOutput->replaceBatch(liveFacility.finish(done, json.str()));
            return;
        }
        json << '}';
        line(json.str());
        if (facilityBatchMode) {
            facilityBatchComplete = facilityBatchComplete && done;
            facilityOnlyTerminal = facilityBatchIndex + 1 >= facilityBatch.size();
        } else {
            facilityOnlyTerminal = true;
            facilityOnlyComplete = done;
        }
        if (facilityOnlyMode && facilityOnlyTerminal) stopping = true;
    }

    static double distanceNm(double lat1, double lon1, double lat2, double lon2) {
        constexpr double earthRadiusNm = 3440.065;
        const double dLat = (lat2 - lat1) * std::numbers::pi / 180.0;
        const double dLon = (lon2 - lon1) * std::numbers::pi / 180.0;
        const double a = std::sin(dLat / 2) * std::sin(dLat / 2)
            + std::cos(lat1 * std::numbers::pi / 180.0)
                * std::cos(lat2 * std::numbers::pi / 180.0)
                * std::sin(dLon / 2) * std::sin(dLon / 2);
        return 2 * earthRadiusNm * std::asin(std::min(1.0, std::sqrt(a)));
    }

    void inventoryEnd(const char* reason) {
        if (inventoryTerminal) return;
        inventoryTerminal = true;
        const bool done = inventory.complete();
        if (nearbyMode) {
            std::ostringstream json;
            json << "{\"type\":\"pc01NearbyResult\",\"protocolVersion\":1,\"status\":";
            quoted(json, done ? "complete" : inventory.validRows() ? "partial" : "unavailable");
            json << ",\"reason\":";
            quoted(json, done ? "all_sdk_packets_received" : reason);
            json << ",\"emitted\":" << nearbyEmitted
                 << ",\"validRows\":" << inventory.validRows()
                 << ",\"invalidRows\":" << inventory.invalidRows() << '}';
            line(json.str());
            return;
        }
        std::ostringstream json;
        json << "{\"type\":\"airportInventoryResult\",\"status\":";
        quoted(json, done ? "complete" : inventory.validRows() ? "partial" : "unavailable");
        json << ",\"reason\":";
        quoted(json, done ? "all_sdk_packets_received" : reason);
        json << ",\"expectedPackets\":";
        if (const auto n = inventory.expected()) json << *n;
        else json << "null";
        json << ",\"receivedPackets\":" << inventory.received()
             << ",\"reportedRows\":" << inventory.reportedRows()
             << ",\"validRows\":" << inventory.validRows()
             << ",\"invalidRows\":" << inventory.invalidRows()
             << ",\"rejectedPackets\":" << inventory.rejectedPackets()
             << ",\"zeroedSpareSlots\":" << inventory.zeroedSpareSlots() << '}';
        line(json.str());
    }

    void inventoryPacket(const SIMCONNECT_RECV_FACILITIES_LIST& m, std::span<const std::byte> bytes,
                         DWORD callbackBytes) {
        if (m.dwRequestID != inventoryRequest || inventoryTerminal) return;
        if (m.dwArraySize == 0) {
            if (!inventory.packetWithGeometry(m.dwEntryNumber, m.dwOutOf, 0, bytes.size(), {0, 36}))
                return;
            if (inventory.accounted()) inventoryEnd("invalid_rows_or_packets");
            return;
        }
        const auto detected = detectAirportInventoryLayout(m.dwArraySize, bytes);
        if (!detected.layout) {
            if (inventoryRejectionDiagnostics < 5) {
                ++inventoryRejectionDiagnostics;
                std::ostringstream json;
                json << "{\"type\":\"airportInventoryRejected\",\"entryNumber\":"
                     << m.dwEntryNumber << ",\"outOf\":" << m.dwOutOf
                     << ",\"rows\":" << m.dwArraySize
                     << ",\"payloadBytes\":" << bytes.size()
                     << ",\"sdkMessageBytes\":" << m.dwSize << ",\"callbackBytes\":" << callbackBytes
                     << ",\"packedExtraSlotShape\":" << (detected.packedExtraSlotShape ? "true" : "false")
                     << ",\"packedDeclaredUsableRows\":" << detected.packedDeclaredUsableRows
                     << ",\"extraSlotAllZero\":" << (detected.extraSlotAllZero ? "true" : "false")
                     << ",\"extraSlotLooksLikeAirport\":" << (detected.extraSlotLooksLikeAirport ? "true" : "false")
                     << ",\"ambiguousLayout\":" << (detected.ambiguousLayout ? "true" : "false");
                const auto writeHex = [&](std::span<const std::byte> part) {
                    static constexpr char digits[] = "0123456789ABCDEF";
                    for (const auto b : part) {
                        const auto value = std::to_integer<unsigned>(b);
                        json << digits[value >> 4] << digits[value & 0x0F];
                    }
                };
                const auto limit = (std::min)(bytes.size(), std::size_t{72});
                json << ",\"headHex\":\"";
                writeHex(bytes.first(limit));
                json << "\",\"tailHex\":\"";
                writeHex(bytes.last(limit));
                json << "\"}";
                line(json.str());
            }
            inventory.rejectPacket();
            return;
        }
        const auto& layout = *detected.layout;
        const bool accounted = layout.zeroedSpareSlot
            ? inventory.packetWithZeroedSpareSlot(m.dwEntryNumber, m.dwOutOf, m.dwArraySize, bytes)
            : inventory.packetWithGeometry(m.dwEntryNumber, m.dwOutOf, m.dwArraySize, bytes.size(), layout.geometry);
        if (!accounted) return;
        for (std::uint32_t i = 0; i < m.dwArraySize; ++i) {
            const auto row = decodeAirportInventoryRow(
                bytes.subspan(layout.geometry.leading + static_cast<std::size_t>(i) * layout.geometry.stride,
                              layout.geometry.stride),
                layout.doubleOffset);
            if (!row) return;
            auto ident = row->ident;
            auto region = row->region;
            const bool usable = normalizeIdent(ident, 1, 8) && normalizeIdent(region, 0, 2)
                && valid({row->latitude, row->longitude}) && std::isfinite(row->altitude)
                && std::abs(row->altitude) < 20000;
            inventory.row(usable);
            if (!usable) continue;
            if (nearbyMode) {
                const double distance = distanceNm(
                    nearbyLat, nearbyLon, row->latitude, row->longitude);
                if (distance > nearbyRadiusNm) continue;
                ++nearbyEmitted;
                std::ostringstream json;
                json << std::setprecision(13)
                     << "{\"type\":\"pc01NearbyFacility\",\"protocolVersion\":1,\"icao\":";
                quoted(json, ident);
                json << ",\"region\":";
                quoted(json, region);
                // The facility list carries no name/runway detail; name and
                // counts come from the by-ident facility read. Source is
                // honestly unknown here (default vs third-party is not
                // distinguishable from the list alone).
                json << ",\"lat\":" << row->latitude << ",\"lon\":" << row->longitude
                     << ",\"elevationM\":" << row->altitude
                     << ",\"distanceNm\":" << distance
                     << ",\"source\":\"unknown\"}";
                line(json.str());
                continue;
            }
            std::ostringstream json;
            json << std::setprecision(13) << "{\"type\":\"airportInventory\",\"source\":\"MSFS2024_SIMCONNECT\",\"icao\":";
            quoted(json, ident);
            json << ",\"region\":";
            quoted(json, region);
            json << ",\"lat\":" << row->latitude << ",\"lon\":" << row->longitude
                 << ",\"elevationM\":" << row->altitude << ",\"elevationFt\":" << row->altitude / 0.3048
                 << ",\"packetIndex\":" << m.dwEntryNumber << ",\"rowIndex\":" << i << '}';
            line(json.str());
        }
        if (inventory.accounted()) inventoryEnd("invalid_rows_or_packets");
    }

    void invalidateRadio() {
        controls = {};
        radioState.telemetry_at.reset();
        radioState.radio_at.reset();
        radioState.on_ground.reset();
        radioState.com1_khz.reset();
        radioState.com2_khz.reset();
        radioState.transmit_radio.reset();
        radioState.com1_standby_khz.reset();
        radioState.com2_standby_khz.reset();
        radioState.com1_available.reset();
        radioState.com2_available.reset();
        radioState.com1_status.reset();
        radioState.com2_status.reset();
        radioState.com1_spacing_mode.reset();
        radioState.com2_spacing_mode.reset();
        radioState.com1_standby_at.reset();
        radioState.com2_standby_at.reset();
        radioState.com1_metadata_at.reset();
        radioState.com2_metadata_at.reset();
        radioState.com1_sequence.reset();
        radioState.com2_sequence.reset();
        rawRadio = {};
        standby.clear();
        metadata.clear();
        radioGuard.reset_generation();
    }

    void resetTracks() {
        tracks.reset();
        weather.reset();
        trafficBatch.reset();
        trafficPending = false;
        trafficNextRequest = Clock::now() + 1s;
        invalidateRadio();
        radioGuard.reset_generation();
        pushbackActive = false;
        pushbackPendingUntil.reset();
        radioState.generation = ++generation;
        if (liveOutput) {
            facilityPending = false;
            liveFacility.reset(Clock::now());
            liveOutput->invalidate();
        }
    }

    void refreshRadio(Clock::time_point now) {
        auto read = [&](std::size_t i) -> const RawRadio* {
            const auto& frame = rawRadio[i];
            if (!frame || !radio::Guard::recent(frame->observed, now)) return nullptr;
            return &*frame;
        };
        const auto a = read(0), b = read(1), c = read(2);
        radioState.com1_khz = a ? a->khz : std::nullopt;
        radioState.com2_khz = b ? b->khz : std::nullopt;
        if (a && b && c) {
            radioState.radio_at = std::min({a->observed, b->observed, c->observed});
            radioState.transmit_radio = radio::selected_tx(a->tx, b->tx, c->tx);
        } else {
            radioState.radio_at.reset();
            radioState.transmit_radio.reset();
        }
        radioState.com1_standby_khz = standby.value(1);
        radioState.com2_standby_khz = standby.value(2);
        radioState.com1_standby_at = standby.observed(1);
        radioState.com2_standby_at = standby.observed(2);
        radioState.com1_available = metadata.available(1);
        radioState.com2_available = metadata.available(2);
        radioState.com1_status = metadata.status(1);
        radioState.com2_status = metadata.status(2);
        radioState.com1_spacing_mode = metadata.spacing(1);
        radioState.com2_spacing_mode = metadata.spacing(2);
        radioState.com1_metadata_at = metadata.observed(1);
        radioState.com2_metadata_at = metadata.observed(2);
        radioState.com1_sequence = radioSequences[0].observe(
            radioState.radio_at, radioState.com1_standby_at, radioState.com1_metadata_at, now);
        radioState.com2_sequence = radioSequences[1].observe(
            radioState.radio_at, radioState.com2_standby_at, radioState.com2_metadata_at, now);
    }

    void radioReport(std::size_t i, std::span<const std::byte> payload) {
        Reader r(payload);
        const auto freq = i < 2 ? radio::frequency_khz(r.next<double>()) : std::nullopt;
        const auto tx = r.next<double>();
        const auto now = Clock::now();
        if (r.ok) rawRadio[i] = RawRadio{now, tx, freq};
        else rawRadio[i].reset();
        refreshRadio(now);
        radioGuard.observe(radioState, now);
        drainRadioSettlement();
    }

    void radioResult(std::uint64_t id, std::uint64_t requestedGeneration, bool accepted, std::string_view reason) {
        std::ostringstream json;
        json << "{\"type\":\"radioResult\",\"id\":" << id
             << ",\"generation\":" << requestedGeneration << ",\"status\":";
        quoted(json, accepted ? "accepted" : "denied");
        json << ",\"reason\":";
        quoted(json, reason);
        json << '}';
        line(json.str());
    }

    static const char* command_kind(radio::CommandKind kind) noexcept {
        switch (kind) {
        case radio::CommandKind::Tune: return "tune";
        case radio::CommandKind::SetStandby: return "standby";
        case radio::CommandKind::Swap: return "swap";
        }
        return "unknown";
    }

    static std::string utc_timestamp() {
        const auto now = std::chrono::system_clock::now();
        const auto seconds = std::chrono::time_point_cast<std::chrono::seconds>(now);
        const auto millis = std::chrono::duration_cast<std::chrono::milliseconds>(now - seconds).count();
        const auto time = std::chrono::system_clock::to_time_t(now);
        std::tm tm{};
        gmtime_s(&tm, &time);
        std::ostringstream out;
        out << std::put_time(&tm, "%Y-%m-%dT%H:%M:%S") << '.'
            << std::setw(3) << std::setfill('0') << millis << 'Z';
        return out.str();
    }

    void drainRadioSettlement() {
        for (auto settlement = radioGuard.take_settlement(); settlement; settlement = radioGuard.take_settlement()) {
            std::ostringstream json;
            json << "{\"type\":\"radioSettlement\",\"id\":" << settlement->id
                 << ",\"generation\":" << settlement->generation
                 << ",\"kind\":";
            quoted(json, command_kind(settlement->kind));
            json << ",\"radio\":" << settlement->radio
                 << ",\"sequence\":" << settlement->sequence
                 << ",\"activeKhz\":" << settlement->active_khz
                 << ",\"standbyKhz\":" << settlement->standby_khz
                 << ",\"settledAtUtc\":";
            quoted(json, utc_timestamp());
            json << '}';
            line(json.str());
        }
    }

    void pushbackResult(std::uint64_t id, std::uint64_t requestedGeneration,
                        bool accepted, std::string_view reason) {
        std::ostringstream json;
        json << "{\"type\":\"pushbackResult\",\"id\":" << id
             << ",\"generation\":" << requestedGeneration << ",\"status\":";
        quoted(json, accepted ? "accepted" : "denied");
        json << ",\"reason\":";
        quoted(json, reason);
        json << '}';
        line(json.str());
    }

    void dispatchPushback(const pushback::Request& request, Clock::time_point now) {
        if (request.id <= newestPushbackId) {
            pushbackResult(request.id, request.generation, false, "duplicate_or_out_of_order");
            return;
        }
        newestPushbackId = request.id;
        if (request.generation != radioState.generation) {
            pushbackResult(request.id, request.generation, false, "wrong_generation");
            return;
        }
        if (!radioState.connected || radioState.running != true) {
            pushbackResult(request.id, request.generation, false, "sim_not_running");
            return;
        }
        // PC-21: STOP stays available while paused, off-ground, moving or on
        // stale telemetry so an active pushback can always be stopped; it is
        // still bound by id monotonicity, generation, active and mapped above
        // and below. START keeps every guard and adds the speed gate.
        if (request.action == pushback::Action::Start) {
            if (radioState.paused != false) {
                pushbackResult(request.id, request.generation, false, "paused_or_unknown");
                return;
            }
            if (radioState.on_ground != true) {
                pushbackResult(request.id, request.generation, false, "not_on_ground");
                return;
            }
            if (!radio::Guard::recent(radioState.telemetry_at, now)) {
                pushbackResult(request.id, request.generation, false, "stale_telemetry");
                return;
            }
            if (!pushbackGroundSpeedKt || !std::isfinite(*pushbackGroundSpeedKt)
                || *pushbackGroundSpeedKt > 2.0) {
                pushbackResult(request.id, request.generation, false, "moving_or_unknown");
                return;
            }
        }
        if (request.action == pushback::Action::Start) {
            if (pushbackActive || (pushbackPendingUntil && now < *pushbackPendingUntil)) {
                pushbackResult(request.id, request.generation, false, "already_active");
                return;
            }
        } else if (!pushbackActive) {
            pushbackResult(request.id, request.generation, false, "not_active");
            return;
        }
        if (!pushbackMapped) {
            pushbackResult(request.id, request.generation, false, "sdk_event_unavailable");
            return;
        }
        const HRESULT sent = SimConnect_TransmitClientEvent(sim, SIMCONNECT_OBJECT_ID_USER,
                pushbackEvent, 0, SIMCONNECT_GROUP_PRIORITY_HIGHEST,
                SIMCONNECT_EVENT_FLAG_GROUPID_IS_PRIORITY);
        if (FAILED(sent)) {
            pushbackResult(request.id, request.generation, false, "sdk_event_rejected");
            return;
        }
        if (request.action == pushback::Action::Start) {
            pushbackActive = true;
            pushbackPendingUntil = now + 5s;
        } else {
            pushbackActive = false;
            pushbackPendingUntil.reset();
        }
        pushbackResult(request.id, request.generation, true, "submitted");
    }

    void dispatchCommand(std::string_view request) {
        const auto now = Clock::now();
        if (request.starts_with("PUSHBACK ")) {
            const auto requestPushback = pushback::parse(request);
            if (!requestPushback) {
                pushbackResult(0, 0, false, "invalid_command");
                return;
            }
            dispatchPushback(*requestPushback, now);
            return;
        }
        const auto cmd = radio::parse_command(request);
        if (!cmd) {
            radioResult(0, 0, false, "invalid_command");
            return;
        }
        refreshRadio(now);
        const auto err = radioGuard.check(*cmd, radioState, now);
        if (!err.empty()) {
            radioResult(cmd->id, cmd->generation, false, err);
            return;
        }
        const auto index = static_cast<std::size_t>(cmd->radio - 1);
        bool mapped = false;
        DWORD event{};
        DWORD value{};
        if (cmd->kind == radio::CommandKind::Tune) {
            mapped = radioMapped[index];
            event = cmd->radio == 1 ? tuneCom1Event : tuneCom2Event;
            value = static_cast<DWORD>(cmd->target_khz * 1000);
        } else if (cmd->kind == radio::CommandKind::SetStandby) {
            mapped = standbyMapped[index];
            event = cmd->radio == 1 ? standbyCom1Event : standbyCom2Event;
            value = static_cast<DWORD>(cmd->target_khz * 1000);
        } else {
            mapped = swapMapped[index];
            event = cmd->radio == 1 ? swapCom1Event : swapCom2Event;
            value = 0;
        }
        if (!mapped) {
            radioResult(cmd->id, cmd->generation, false, "sdk_event_unavailable");
            return;
        }
        const HRESULT sent = SimConnect_TransmitClientEvent(sim, SIMCONNECT_OBJECT_ID_USER, event,
                value, SIMCONNECT_GROUP_PRIORITY_HIGHEST,
                SIMCONNECT_EVENT_FLAG_GROUPID_IS_PRIORITY);
        if (FAILED(sent)) {
            radioResult(cmd->id, cmd->generation, false, "sdk_event_rejected");
            return;
        }
        const auto baseline = cmd->radio == 1 ? radioState.com1_sequence.value_or(0)
            : radioState.com2_sequence.value_or(0);
        radioGuard.issued(*cmd, now, baseline);
        radioResult(cmd->id, cmd->generation, true, "submitted_wait_for_readback");
    }

    void pollCommandPipe() {
        // No stdin reads from a console, disk or socket. A private host pipe is
        // the only command source. The host is the sole writer and this child
        // the sole reader, so the peeked bytes can be read without waiting.
        if (!commandPipe) return;
        DWORD available{};
        if (!PeekNamedPipe(commandPipe, nullptr, 0, nullptr, &available, nullptr)) {
            commandPipe = nullptr;
            return;
        }
        if (!available) return;
        std::array<char, 256> buffer{};
        DWORD read{};
        if (!ReadFile(commandPipe, buffer.data(), std::min(available, static_cast<DWORD>(buffer.size())), &read, nullptr) || !read) {
            commandPipe = nullptr;
            return;
        }
        commandFramer.feed(std::string_view(buffer.data(), read), [this](std::string_view command) {
            if (!stopping) dispatchCommand(command);
        });
    }

    void controlReport(std::size_t index, DWORD count, std::span<const std::byte> payload) {
        controls[index].reset();
        if (count != (index == 3 ? 2u : 3u) || !haveTitle || !latestPosition || paused != false) return;
        Reader reader(payload);
        const auto available = index == 3 ? 1.0 : reader.next<double>();
        const auto value = reader.next<double>();
        const auto sampledTitle = reader.ascii(256);
        if (!reader.ok || sampledTitle.empty() || sampledTitle != title) return;
        const auto sample = aircraft_controls::parse(static_cast<aircraft_controls::Kind>(index), available, value);
        if (sample) controls[index] = AircraftControl{Clock::now(), flightSequence, *sample};
    }

    void weatherReport(std::span<const std::byte> payload) {
        Reader r(payload);
        std::array<double, std::size(weatherVars)> raw{};
        for (auto& value : raw) value = r.next<double>();
        if (r.ok && latestPosition)
            weather = Weather{Clock::now(), *latestPosition, weather::parse(raw)};
        else
            weather.reset();
    }

    void userIdentity(std::span<const std::byte> payload) {
        Reader r(payload);
        auto value = r.ascii(32);
        if (!r.ok || value.empty())
            return;
        userCallsign = std::move(value);
    }

    void telemetry(std::span<const std::byte> payload) {
        Reader r(payload);
        std::array<double, std::size(vars)> a{};
        for (auto& v : a) v = r.next<double>();
        const auto model = r.ascii(256);
        const auto identity = identityInDefinition ? r.ascii(32) : std::string{};
        if (!r.ok || !valid({a[0], a[1]}) || a[4] < 0) {
            tracks.reset();
            latestPosition.reset();
            weather.reset();
            controls = {};
            radioState.telemetry_at.reset();
            radioState.on_ground.reset();
            pushbackGroundSpeedKt.reset();
            return;
        }
        if (haveTitle && model != title) {
            ++flightSequence;
            trafficIdentities.reset();
            userCallsign.clear();
            resetTracks();
        }
        title = model;
        haveTitle = !title.empty();
        if (identityInDefinition && !identity.empty()) userCallsign = identity;
        const auto now = Clock::now();
        latestPosition = Pos{a[0], a[1]};
        if (telemStale) resetTracks();
        telemStale = false;
        lastValid = now;
        radioState.generation = generation;
        radioState.telemetry_at = now;
        radioState.on_ground = radio::sdk_bool(a[6]);
        pushbackGroundSpeedKt = a[4];
        // PC-21: speed > 5 kt or leaving the ground no longer silently clears
        // pushbackActive; only an explicit STOP (or a generation/flight reset)
        // ends it, so STOP remains possible instead of toggling a fresh start.
        const double t = std::chrono::duration<double>(now - started).count();
        const auto track = tracks.observe({a[0], a[1]}, t, a[4], simRate.value_or(0.0), paused.value_or(true));
        std::ostringstream json;
        json << std::setprecision(13) << "{\"type\":\"telemetry\",\"source\":\"MSFS2024_SIMCONNECT\",\"seq\":"
             << ++seq << ",\"generation\":" << generation
             << ",\"flightSequence\":" << flightSequence
             << ",\"callsign\":";
        if (userCallsign.empty()) json << "null";
        else quoted(json, userCallsign);
        json << ",\"elapsedSeconds\":" << t << ",\"lat\":" << a[0] << ",\"lon\":" << a[1]
             << ",\"altitudeFt\":" << a[2] << ",\"geometricFt\":" << a[3]
             << ",\"groundSpeedKt\":" << a[4] << ",\"verticalFpm\":" << a[5]
             << ",\"onGround\":" << (a[6] != 0 ? "true" : "false")
             << ",\"aglFt\":" << a[7]
             << ",\"localTerrainFt\":" << a[8] << ",\"headingDeg\":" << a[9]
             << ",\"trackDeg\":";
        if (track) json << *track;
        else json << "null";
        json << ",\"simRate\":";
        if (simRate) json << *simRate;
        else json << "null";
        json << ",\"paused\":";
        if (paused) json << (*paused ? "true" : "false");
        else json << "null";
        if (weather && now - weather->observed <= 6s) {
            const auto& w = weather->values;
            const double age = std::chrono::duration<double>(now - weather->observed).count();
            json << ",\"weatherObservedElapsedSeconds\":"
                 << std::chrono::duration<double>(weather->observed - started).count()
                 << ",\"weatherAgeSeconds\":" << age
                 << ",\"weatherSampleLat\":" << weather->samplePosition.lat
                 << ",\"weatherSampleLon\":" << weather->samplePosition.lon;
            auto weatherNumber = [&](const char* name, const std::optional<double>& value) {
                json << ",\"" << name << "\":";
                if (value) json << *value;
                else json << "null";
            };
            weatherNumber("pressureAltitudeFt", w.pressureAltitudeFt);
            weatherNumber("barometerHpa", w.barometerHpa);
            weatherNumber("ambientPressureHpa", w.ambientPressureHpa);
            weatherNumber("ambientWindVelocityKt", w.windVelocityKt);
            weatherNumber("ambientWindDirectionDegTrue", w.windDirectionDegTrue);
            weatherNumber("ambientVisibilityM", w.ambientVisibilityM);
            weatherNumber("ambientTemperatureC", w.ambientTemperatureC);
            weatherNumber("ambientPrecipRateMm", w.precipitationRateMm);
            json << ",\"barometerStd\":";
            if (w.barometerStd) json << (*w.barometerStd ? "true" : "false");
            else json << "null";
            json << ",\"ambientPrecipStateMask\":";
            if (w.precipitationStateMask) json << *w.precipitationStateMask;
            else json << "null";
        }
        constexpr const char* availableNames[] = {"apAvailable", "flapsAvailable", "gearRetractable", "iasAvailable"};
        constexpr const char* valueNames[] = {"apMaster", "flapsHandleIndex", "gearHandleFraction", "iasKt"};
        constexpr const char* ageNames[] = {"apAgeSeconds", "flapsAgeSeconds", "gearAgeSeconds", "iasAgeSeconds"};
        for (std::size_t i = 0; i < controls.size(); ++i) {
            const auto& c = controls[i];
            if (!c || c->flight != flightSequence || paused != false || now - c->observed > 2s) continue;
            json << ",\"" << availableNames[i] << "\":" << (c->sample.available ? "true" : "false");
            json << ",\"" << valueNames[i] << "\":";
            if (!c->sample.value) json << "null";
            else if (i == 0) json << (*c->sample.value == 1 ? "true" : "false");
            else json << *c->sample.value;
            json << ",\"" << ageNames[i] << "\":" << std::chrono::duration<double>(now - c->observed).count();
        }
        refreshRadio(now);
        radioGuard.observe(radioState, now);
        drainRadioSettlement();
        auto radioValue = [&](const char* name, std::optional<int> value) {
            json << ",\"" << name << "\":";
            if (value) json << *value;
            else json << "null";
        };
        radioValue("com1Khz", radioState.com1_khz);
        radioValue("com2Khz", radioState.com2_khz);
        radioValue("transmitRadio", radioState.transmit_radio);
        standby.append_json(json, now);
        metadata.append_json(json, now);
        auto radioSequence = [&](const char* name, std::optional<std::uint64_t> value) {
            json << ",\"" << name << "\":";
            if (value) json << *value;
            else json << "null";
        };
        radioSequence("com1RadioSequence", radioState.com1_sequence);
        radioSequence("com2RadioSequence", radioState.com2_sequence);
        auto radioBool = [&](const char* name, bool value) {
            json << ",\"" << name << "\":" << (value ? "true" : "false");
        };
        radioBool("com1StandbyCommandMapped", standbyMapped[0]);
        radioBool("com2StandbyCommandMapped", standbyMapped[1]);
        radioBool("com1SwapCommandMapped", swapMapped[0]);
        radioBool("com2SwapCommandMapped", swapMapped[1]);
        radioBool("radioCommandInputAvailable", commandPipe != nullptr);
        radioBool("radioSettlementSupported", commandPipe != nullptr);
        json << ",\"aircraft\":";
        quoted(json, title);
        json << '}';
        line(json.str(), true);
    }

    void trafficReport(const SIMCONNECT_RECV_SIMOBJECT_DATA& message,
                       std::span<const std::byte> payload) {
        if (!trafficPending || message.dwRequestID != trafficBatch.request_id()
            || message.dwDefineID != trafficDefinition) return;

        traffic::Sample sample;
        bool parsed = message.dwDefineCount == trafficDefinitionElements
            && payload.size() >= trafficDefinitionBytes;
        if (parsed) {
            Reader reader(payload);
            sample.latitude = reader.next<double>();
            sample.longitude = reader.next<double>();
            sample.altitude_ft = reader.next<double>();
            sample.ground_speed_kt = reader.next<double>();
            sample.vertical_speed_fpm = reader.next<double>();
            sample.on_ground = reader.next<double>() != 0.0;
            sample.heading_deg_true = reader.next<double>();
            sample.user_aircraft = reader.next<double>() != 0.0;
            sample.agl_ft = reader.next<double>();
            const double groundTrackRadians = reader.next<double>();
            sample.track_deg_true = traffic::ground_track_degrees(
                groundTrackRadians, sample.ground_speed_kt).value_or(361.0);
            sample.object_id = message.dwObjectID;
            sample.callsign = reader.ascii(32);
            sample.airline = reader.ascii(64);
            sample.flight_number = reader.ascii(32);
            sample.title = reader.ascii(256);
            parsed = reader.ok && traffic::valid_sample(sample);
        }

        const auto result = trafficBatch.observe(message.dwRequestID, message.dwentrynumber,
            message.dwoutof, message.dwObjectID, parsed, sample.user_aircraft);
        if (result == traffic::Batch::Result::Target) {
            const auto token = trafficIdentities.observe(sample);
            const auto now = Clock::now();
            std::ostringstream json;
            json << std::setprecision(13)
                 << "{\"type\":\"trafficTarget\",\"source\":\"MSFS2024_SIMCONNECT\""
                 << ",\"requestId\":" << trafficBatch.request_id()
                 << ",\"generation\":" << trafficBatch.generation()
                 << ",\"baseTelemetrySequence\":" << trafficBaseSequence
                 << ",\"entryNumber\":" << message.dwentrynumber
                 << ",\"reportedCount\":" << message.dwoutof
                 << ",\"objectId\":" << message.dwObjectID
                 << ",\"trafficToken\":" << token
                 << ",\"receivedElapsedSeconds\":" << std::chrono::duration<double>(now - started).count()
                 << ",\"lat\":" << sample.latitude << ",\"lon\":" << sample.longitude
                 << ",\"altitudeFt\":" << sample.altitude_ft
                 << ",\"groundSpeedKt\":" << sample.ground_speed_kt
                 << ",\"verticalSpeedFpm\":" << sample.vertical_speed_fpm
                 << ",\"onGround\":" << (sample.on_ground ? "true" : "false")
                 << ",\"headingDegTrue\":" << sample.heading_deg_true
                 << ",\"trackDegTrue\":" << sample.track_deg_true
                 << ",\"aglFt\":" << sample.agl_ft << ",\"callsign\":";
            quoted(json, sample.callsign);
            json << ",\"airline\":";
            quoted(json, sample.airline);
            json << ",\"flightNumber\":";
            quoted(json, sample.flight_number);
            json << ",\"title\":";
            quoted(json, sample.title);
            json << '}';
            line(json.str());
        }
        if (trafficBatch.truncated()) finishTraffic("object_limit_exceeded");
        else if (trafficBatch.enumeration_complete()) finishTraffic();
    }

    void facilityRecord(const SIMCONNECT_RECV_FACILITY_DATA& m, std::span<const std::byte> payload) {
        if (!facilityPending || m.UserRequestId != activeFacilityRequest) return;
        if (liveOutput && (!liveFacility.accepts(m.UserRequestId) || liveFacility.expired(Clock::now()))) return;
        Reader r(payload);
        std::ostringstream json;
        json << std::setprecision(13) << "{\"type\":\"facility\",\"icao\":";
        quoted(json, icao);
        if (liveOutput) flightTags(json);
        json << ",\"index\":" << m.ItemIndex;
        auto kind = [&](const char* value) { json << ",\"kind\":"; quoted(json, value); };
        auto number = [&]<class T>(const char* name) { json << ",\"" << name << "\":" << +r.next<T>(); };
        auto real = [&](const char* name) { number.template operator()<float>(name); };
        auto integer = [&](const char* name) { number.template operator()<std::int32_t>(name); };
        auto tiny = [&](const char* name) { number.template operator()<std::int8_t>(name); };
        auto u32 = [&](const char* name) { number.template operator()<std::uint32_t>(name); };
        auto str = [&](const char* name, std::size_t count) {
            json << ",\"" << name << "\":"; quoted(json, r.ascii(count));
        };
        auto coords = [&] {
            const Pos position{r.next<double>(), r.next<double>()};
            const double elevationM = r.next<double>();
            if (!valid(position)) r.ok = false;
            json << ",\"lat\":" << position.lat << ",\"lon\":" << position.lon
                 << ",\"elevationM\":" << elevationM << ",\"elevationFt\":" << elevationM / 0.3048;
        };
        auto offset = [&] { real("biasXM"); real("biasZM"); };
        std::optional<Group> row;
        switch (m.Type) {
        case SIMCONNECT_FACILITY_DATA_AIRPORT: {
            kind("airport");
            coords();
            auto reported = r.ascii(8);
            while (!reported.empty() && reported.back() == ' ') reported.pop_back();
            json << ",\"reportedIcao\":";
            quoted(json, reported);
            if (reported != icao) r.ok = false;
            json << ",\"name64\":";
            r.writeLocalizedJson(json, 64);
            auto reportedRegion = r.ascii(8);
            while (!reportedRegion.empty() && reportedRegion.back() == ' ') reportedRegion.pop_back();
            json << ",\"region\":";
            quoted(json, reportedRegion);
            if (!region.empty() && reportedRegion != region) r.ok = false;
            if (!liveOutput && region.empty()) region = reportedRegion;
            json << ",\"cityState\":";
            r.writeLocalizedJson(json, 256);
            json << ",\"country\":";
            r.writeLocalizedJson(json, 256);
            tiny("closed");
            std::array<std::int32_t, FacilityProgress::groups> counts{};
            constexpr const char* names[] {"runways", "taxiPoints", "taxiPaths", "parkingSpots",
                                           "taxiNames", "jetways", "starts", "approaches"};
            for (std::size_t i = 0; i < counts.size(); ++i) {
                counts[i] = r.next<std::int32_t>();
                json << ",\"" << names[i] << "\":" << counts[i];
            }
            if (!r.ok || !facility.root(counts)) { facility.reject(); return; }
            if (liveOutput) {
                region = reportedRegion;
                liveFacility.counts(counts[1], counts[2], counts[3]);
            }
            break;
        }
        case SIMCONNECT_FACILITY_DATA_RUNWAY:
            kind("runway"); row = Group::Runway;
            coords(); real("headingDeg"); real("lengthM"); real("widthM");
            integer("primaryNumber"); integer("primaryDesignator");
            integer("secondaryNumber"); integer("secondaryDesignator");
            tiny("primaryClosed"); tiny("secondaryClosed");
            tiny("primaryTakeoff"); tiny("primaryLanding");
            tiny("secondaryTakeoff"); tiny("secondaryLanding");
            break;
        case SIMCONNECT_FACILITY_DATA_TAXI_POINT:
            kind("taxiPoint"); row = Group::TaxiPoint;
            integer("pointType"); integer("orientation"); offset();
            break;
        case SIMCONNECT_FACILITY_DATA_TAXI_PATH:
            kind("taxiPath"); row = Group::TaxiPath;
            integer("pathType"); real("widthM");
            {
                const auto start = r.next<std::int32_t>();
                const auto end = r.next<std::int32_t>();
                json << ",\"start\":" << start << ",\"end\":" << end;
                if (liveOutput) liveFacility.path(start, end);
            }
            u32("nameIndex"); integer("runwayNumber"); integer("runwayDesignator");
            break;
        case SIMCONNECT_FACILITY_DATA_TAXI_PARKING:
            kind("parking"); row = Group::Parking;
            integer("parkingType"); integer("pointType"); integer("name"); integer("suffix");
            u32("number"); real("headingDeg"); real("radiusM"); offset();
            break;
        case SIMCONNECT_FACILITY_DATA_TAXI_NAME:
            kind("taxiName"); row = Group::TaxiName;
            str("name", 32);
            break;
        case SIMCONNECT_FACILITY_DATA_JETWAY:
            kind("jetway"); row = Group::Jetway;
            integer("parkingGate"); integer("parkingSuffix"); integer("parkingSpot");
            break;
        case SIMCONNECT_FACILITY_DATA_START:
            kind("start"); row = Group::Start;
            coords(); real("headingDeg"); integer("number"); integer("designator"); integer("startType");
            break;
        case SIMCONNECT_FACILITY_DATA_APPROACH:
            kind("approach"); row = Group::Approach;
            integer("approachType"); integer("runwayNumber"); integer("runwayDesignator");
            str("fafIcao", 8); str("fafRegion", 8);
            real("fafHeadingDeg"); real("fafAltitudeM");
            break;
        default:
            facility.reject();
            return;
        }
        if (!r.ok || (row && !facility.row(*row, m.ItemIndex, m.ListSize))) {
            facility.reject();
            return;
        }
        json << '}';
        if (liveOutput) {
            if (!liveFacility.stage(json.str()))
                facilityEnd("facility_buffer_limit", false, false);
        } else line(json.str());
    }

    void registerUserIdentity() {
        if (FAILED(SimConnect_AddToDataDefinition(sim, userIdentityDefinition, "ATC ID", nullptr,
                                                  SIMCONNECT_DATATYPE_STRING32, 0.0f, SIMCONNECT_UNUSED))) {
            status("user_callsign_unavailable");
            return;
        }
        if (FAILED(SimConnect_RequestDataOnSimObject(sim, userIdentityRequest, userIdentityDefinition,
                                                      SIMCONNECT_OBJECT_ID_USER, SIMCONNECT_PERIOD_SECOND, static_cast<SIMCONNECT_DATA_REQUEST_FLAG>(0), 0, 0, 0)))
            status("user_callsign_unavailable");
    }

    HRESULT registerTelemetry() {
        for (auto f : vars) {
            const auto h = SimConnect_AddToDataDefinition(sim, telemetryDefinition, f.var, f.unit, SIMCONNECT_DATATYPE_FLOAT64, 0.0f, SIMCONNECT_UNUSED);
            if (FAILED(h)) return h;
        }
        if (const auto h = SimConnect_AddToDataDefinition(sim, telemetryDefinition, "TITLE", nullptr,
                                                          SIMCONNECT_DATATYPE_STRING256, 0.0f, SIMCONNECT_UNUSED); FAILED(h)) return h;
        identityInDefinition = SUCCEEDED(SimConnect_AddToDataDefinition(
            sim, telemetryDefinition, "ATC ID", nullptr, SIMCONNECT_DATATYPE_STRING32, 0.0f, SIMCONNECT_UNUSED));
        if (!identityInDefinition) status("user_callsign_unavailable");
        const auto h = SimConnect_RequestDataOnSimObject(sim, telemetryRequest, telemetryDefinition,
                                                         SIMCONNECT_OBJECT_ID_USER, SIMCONNECT_PERIOD_SECOND, static_cast<SIMCONNECT_DATA_REQUEST_FLAG>(0), 0, 0, 0);
        if (SUCCEEDED(h))
            registerUserIdentity();
        return h;
    }

    void registerTrafficDefinition() {
        auto addNumber = [&](const char* variable, const char* unit) {
            return SimConnect_AddToDataDefinition(sim, trafficDefinition, variable, unit,
                                                  SIMCONNECT_DATATYPE_FLOAT64, 0.0f, SIMCONNECT_UNUSED);
        };
        for (const auto field : traffic::numeric_fields) {
            if (const auto h = addNumber(field.variable.data(), field.unit.data()); FAILED(h)) {
                status("traffic_unavailable", h);
                return;
            }
        }
        const auto addString = [&](const char* variable, SIMCONNECT_DATATYPE type) {
            return SimConnect_AddToDataDefinition(sim, trafficDefinition, variable, nullptr, type, 0.0f, SIMCONNECT_UNUSED);
        };
        if (const auto h = addString("ATC ID", SIMCONNECT_DATATYPE_STRING32); FAILED(h)) {
            status("traffic_unavailable", h);
            return;
        }
        if (const auto h = addString("ATC AIRLINE", SIMCONNECT_DATATYPE_STRING64); FAILED(h)) {
            status("traffic_unavailable", h);
            return;
        }
        if (const auto h = addString("ATC FLIGHT NUMBER", SIMCONNECT_DATATYPE_STRING32); FAILED(h)) {
            status("traffic_unavailable", h);
            return;
        }
        if (const auto h = addString("TITLE", SIMCONNECT_DATATYPE_STRING256); FAILED(h)) {
            status("traffic_unavailable", h);
            return;
        }
        trafficDefinitionReady = true;
    }

    void requestAircraftControls() {
        // One unsupported custom-aircraft group must not interrupt other
        // probes, main telemetry, COM or weather. All requests are reads.
        for (std::size_t i = 0; i < controlDefinitions.size(); ++i) {
            HRESULT h = S_OK;
            for (auto f : controlVars[i]) {
                if (!f.var) continue;
                h = SimConnect_AddToDataDefinition(sim, controlDefinitions[i], f.var, f.unit,
                    SIMCONNECT_DATATYPE_FLOAT64, 0.0f, SIMCONNECT_UNUSED);
                if (FAILED(h)) break;
            }
            if (SUCCEEDED(h))
                h = SimConnect_AddToDataDefinition(sim, controlDefinitions[i], "TITLE", nullptr,
                    SIMCONNECT_DATATYPE_STRING256, 0.0f, SIMCONNECT_UNUSED);
            if (SUCCEEDED(h))
                h = SimConnect_RequestDataOnSimObject(sim, controlRequests[i], controlDefinitions[i],
                    SIMCONNECT_OBJECT_ID_USER, SIMCONNECT_PERIOD_SECOND, static_cast<SIMCONNECT_DATA_REQUEST_FLAG>(0), 0, 0, 0);
            if (FAILED(h)) status("aircraft_control_probe_unavailable", h);
        }
    }

    void requestWeather() {
        for (auto f : weatherVars) {
            const auto h = SimConnect_AddToDataDefinition(sim, weatherDefinition, f.var, f.unit, SIMCONNECT_DATATYPE_FLOAT64, 0.0f, SIMCONNECT_UNUSED);
            if (FAILED(h)) { status("sim_weather_unavailable", h); return; }
        }
        const auto h = SimConnect_RequestDataOnSimObject(sim, weatherRequest, weatherDefinition,
                                                       SIMCONNECT_OBJECT_ID_USER, SIMCONNECT_PERIOD_SECOND, static_cast<SIMCONNECT_DATA_REQUEST_FLAG>(0), 0, 0, 0);
        if (FAILED(h)) status("sim_weather_unavailable", h);
    }

    void requestRadio() {
        for (std::size_t i = 0; i < radioDefinitions.size(); ++i) {
            const DWORD definition = radioDefinitions[i];
            auto add = [&](Fields field) {
                return SimConnect_AddToDataDefinition(sim, definition, field.var, field.unit, SIMCONNECT_DATATYPE_FLOAT64, 0.0f, SIMCONNECT_UNUSED);
            };
            if (i < 2) {
                if (const auto h = add(radioFrequencyVars[i]); FAILED(h)) {
                    status("radio_readback_unavailable", h);
                    continue;
                }
            }
            if (const auto h = add(radioTransmitVars[i]); FAILED(h)) {
                status("radio_readback_unavailable", h);
                continue;
            }
            const auto h = SimConnect_RequestDataOnSimObject(sim, radioRequests[i], definition,
                     SIMCONNECT_OBJECT_ID_USER, SIMCONNECT_PERIOD_SECOND, static_cast<SIMCONNECT_DATA_REQUEST_FLAG>(0), 0, 0, 0);
            if (FAILED(h)) status("radio_readback_unavailable", h);
            else radioRegistered[i] = true;
        }
        // A missing standby/metadata SimVar must not disable active frequency or TX telemetry.
        for (const auto& channel : radio::standby_channels) {
            auto h = SimConnect_AddToDataDefinition(sim, channel.definition, channel.variable,
                                                    "Hz", SIMCONNECT_DATATYPE_FLOAT64, 0.0f, SIMCONNECT_UNUSED);
            if (SUCCEEDED(h))
                h = SimConnect_RequestDataOnSimObject(sim, channel.request, channel.definition,
                                                      SIMCONNECT_OBJECT_ID_USER, SIMCONNECT_PERIOD_SECOND, static_cast<SIMCONNECT_DATA_REQUEST_FLAG>(0), 0, 0, 0);
            if (FAILED(h)) status("radio_standby_unavailable", h);
        }
        for (const auto& channel : radio::metadata_channels) {
            auto h = SimConnect_AddToDataDefinition(sim, channel.definition, channel.available_var,
                                                    "bool", SIMCONNECT_DATATYPE_FLOAT64, 0.0f, SIMCONNECT_UNUSED);
            if (SUCCEEDED(h))
                h = SimConnect_AddToDataDefinition(sim, channel.definition, channel.status_var,
                                                   "number", SIMCONNECT_DATATYPE_FLOAT64, 0.0f, SIMCONNECT_UNUSED);
            if (SUCCEEDED(h))
                h = SimConnect_AddToDataDefinition(sim, channel.definition, channel.spacing_var,
                                                   "number", SIMCONNECT_DATATYPE_FLOAT64, 0.0f, SIMCONNECT_UNUSED);
            if (SUCCEEDED(h))
                h = SimConnect_RequestDataOnSimObject(sim, channel.request, channel.definition,
                                                      SIMCONNECT_OBJECT_ID_USER, SIMCONNECT_PERIOD_SECOND, static_cast<SIMCONNECT_DATA_REQUEST_FLAG>(0), 0, 0, 0);
            if (FAILED(h)) status("radio_metadata_unavailable", h);
        }
        const auto input = GetStdHandle(STD_INPUT_HANDLE);
        if (input && input != INVALID_HANDLE_VALUE && GetFileType(input) == FILE_TYPE_PIPE) commandPipe = input;
        pushbackMapped = SUCCEEDED(SimConnect_MapClientEventToSimEvent(sim, pushbackEvent, "TOGGLE_PUSHBACK"));
        if (!std::all_of(radioRegistered.begin(), radioRegistered.end(), [](bool b) { return b; })) return;
        radioMapped[0] = SUCCEEDED(SimConnect_MapClientEventToSimEvent(sim, tuneCom1Event, "COM_RADIO_SET_HZ"));
        radioMapped[1] = SUCCEEDED(SimConnect_MapClientEventToSimEvent(sim, tuneCom2Event, "COM2_RADIO_SET_HZ"));
        standbyMapped[0] = SUCCEEDED(SimConnect_MapClientEventToSimEvent(sim, standbyCom1Event, "COM_STBY_RADIO_SET_HZ"));
        standbyMapped[1] = SUCCEEDED(SimConnect_MapClientEventToSimEvent(sim, standbyCom2Event, "COM2_STBY_RADIO_SET_HZ"));
        swapMapped[0] = SUCCEEDED(SimConnect_MapClientEventToSimEvent(sim, swapCom1Event, "COM_RADIO_SWAP"));
        swapMapped[1] = SUCCEEDED(SimConnect_MapClientEventToSimEvent(sim, swapCom2Event, "COM2_RADIO_SWAP"));
    }

    void finishTraffic(const char* forcedReason = nullptr, std::optional<long> error = {}) {
        if (!trafficPending) return;
        const auto now = Clock::now();
        const auto expected = trafficBatch.expected_count();
        const char* reason = forcedReason;
        if (!reason) {
            if (trafficBatch.truncated()) reason = "object_limit_exceeded";
            else if (!expected) reason = "no_response";
            else if (trafficBatch.protocol_error()) reason = "protocol_error";
            else if (trafficBatch.duplicate_count() != 0) reason = "duplicate_entries";
            else if (trafficBatch.invalid_count() != 0) reason = "invalid_rows";
            else if (trafficBatch.complete()) reason = "complete";
            else reason = "incomplete_enumeration";
        }
        std::ostringstream json;
        json << std::setprecision(13)
             << "{\"type\":\"trafficSnapshot\",\"source\":\"MSFS2024_SIMCONNECT\""
             << ",\"requestId\":" << trafficBatch.request_id()
             << ",\"generation\":" << trafficBatch.generation()
             << ",\"baseTelemetrySequence\":" << trafficBaseSequence
             << ",\"radiusMeters\":" << trafficRadiusMeters
             << ",\"requestElapsedSeconds\":" << trafficRequestElapsed
             << ",\"observedElapsedSeconds\":" << std::chrono::duration<double>(now - started).count()
             << ",\"expectedCount\":";
        if (expected) json << *expected;
        else json << "null";
        json << ",\"receivedCount\":" << trafficBatch.received_count()
             << ",\"targetCount\":" << trafficBatch.target_count()
             << ",\"userAircraftCount\":" << trafficBatch.user_aircraft_count()
             << ",\"invalidCount\":" << trafficBatch.invalid_count()
             << ",\"duplicateCount\":" << trafficBatch.duplicate_count()
             << ",\"enumerationComplete\":" << (trafficBatch.enumeration_complete() ? "true" : "false")
             << ",\"complete\":" << (trafficBatch.complete() ? "true" : "false")
             << ",\"truncated\":" << (trafficBatch.truncated() ? "true" : "false")
             << ",\"protocolError\":" << (trafficBatch.protocol_error() ? "true" : "false")
             << ",\"reason\":";
        quoted(json, reason);
        if (error) json << ",\"errorCode\":" << *error;
        json << '}';
        line(json.str());
        trafficPending = false;
        trafficIdentities.finish_snapshot(trafficBatch.complete());
        trafficBatch.reset();
        trafficNextRequest = now + trafficInterval;
    }

    void requestTraffic(Clock::time_point now) {
        if (!trafficDefinitionReady || !latestPosition || seq == 0) return;
        if (nextTrafficRequest < firstTrafficRequest) nextTrafficRequest = firstTrafficRequest;
        const auto requestId = nextTrafficRequest++;
        if (nextTrafficRequest == 0) nextTrafficRequest = firstTrafficRequest;
        trafficBatch.begin(requestId, generation);
        trafficIdentities.begin_snapshot();
        trafficPending = true;
        trafficBaseSequence = seq;
        trafficRequestElapsed = std::chrono::duration<double>(now - started).count();
        trafficDeadline = now + trafficTimeout;
        trafficNextRequest = now + trafficInterval;
        const auto h = SimConnect_RequestDataOnSimObjectType(
            sim, requestId, trafficDefinition, trafficRadiusMeters, SIMCONNECT_SIMOBJECT_TYPE_AIRCRAFT);
        if (FAILED(h)) {
            finishTraffic("request_failed", h);
            trafficNextRequest = Clock::now() + 10s;
        }
    }

    void serviceTraffic(Clock::time_point now) {
        if (!trafficDefinitionReady || !connectionOpen || seq == 0 || telemStale) {
            if (trafficPending) finishTraffic("telemetry_unavailable");
            return;
        }
        if (paused.value_or(false)) {
            if (trafficPending) finishTraffic("simulation_paused");
            return;
        }
        if (trafficPending) {
            if (trafficBatch.truncated()) finishTraffic("object_limit_exceeded");
            else if (trafficBatch.enumeration_complete()) finishTraffic();
            else if (now >= trafficDeadline)
                finishTraffic(trafficBatch.expected_count() ? "response_timeout" : "no_response");
            return;
        }
        if (now >= trafficNextRequest) requestTraffic(now);
    }

    void serviceLiveFacility(Clock::time_point now) {
        if (!liveOutput || stopping || !connectionOpen || seq == 0 || telemStale) return;
        if (facilityPending && liveFacility.expired(now)) facilityEnd("sdk_timeout");
        if (auto id = liveFacility.begin(now)) {
            activeFacilityRequest = *id;
            facility = FacilityProgress{};
            region.clear(); // inferred from this attempt's root only
            requestFacility();
        }
    }

    void requestFacility() {
        if (icao.empty()) return;
        constexpr const char* fields[] {
            "OPEN AIRPORT", "LATITUDE", "LONGITUDE", "ALTITUDE", "ICAO", "NAME64", "REGION",
            "CITY_STATE", "COUNTRY", "IS_CLOSED",
            "N_RUNWAYS", "N_TAXI_POINTS", "N_TAXI_PATHS", "N_TAXI_PARKINGS", "N_TAXI_NAMES", "N_JETWAYS",
            "N_STARTS", "N_APPROACHES",
            "OPEN RUNWAY", "LATITUDE", "LONGITUDE", "ALTITUDE", "HEADING", "LENGTH", "WIDTH",
            "PRIMARY_NUMBER", "PRIMARY_DESIGNATOR", "SECONDARY_NUMBER", "SECONDARY_DESIGNATOR",
            "PRIMARY_CLOSED", "SECONDARY_CLOSED", "PRIMARY_TAKEOFF", "PRIMARY_LANDING", "SECONDARY_TAKEOFF",
            "SECONDARY_LANDING", "CLOSE RUNWAY",
            "OPEN TAXI_POINT", "TYPE", "ORIENTATION", "BIAS_X", "BIAS_Z", "CLOSE TAXI_POINT",
            "OPEN TAXI_PATH", "TYPE", "WIDTH", "START", "END", "NAME_INDEX", "RUNWAY_NUMBER", "RUNWAY_DESIGNATOR",
            "CLOSE TAXI_PATH",
            "OPEN TAXI_PARKING", "TYPE", "TAXI_POINT_TYPE", "NAME", "SUFFIX", "NUMBER", "HEADING", "RADIUS",
            "BIAS_X", "BIAS_Z", "CLOSE TAXI_PARKING",
            "OPEN TAXI_NAME", "NAME", "CLOSE TAXI_NAME",
            "OPEN JETWAY", "PARKING_GATE", "PARKING_SUFFIX", "PARKING_SPOT", "CLOSE JETWAY",
            "OPEN START", "LATITUDE", "LONGITUDE", "ALTITUDE", "HEADING", "NUMBER", "DESIGNATOR", "TYPE", "CLOSE START",
            "OPEN APPROACH", "TYPE", "RUNWAY_NUMBER", "RUNWAY_DESIGNATOR", "FAF_ICAO", "FAF_REGION", "FAF_HEADING",
            "FAF_ALTITUDE", "CLOSE APPROACH",
            "CLOSE AIRPORT"
        };
        if (facilityDefinitionFailed) {
            facilityEnd("sdk_definition_failed", false, false);
            return;
        }
        if (!facilityDefinitionReady) {
            for (auto field : fields) {
                const auto h = SimConnect_AddToFacilityDefinition(sim, facilityDefinition, field);
                if (FAILED(h)) {
                    facilityDefinitionFailed = true;
                    facilityEnd("sdk_definition_failed", false, false);
                    return;
                }
            }
            facilityDefinitionReady = true;
        }
        if (FAILED(SimConnect_RequestFacilityData(sim, facilityDefinition, activeFacilityRequest, icao.c_str(), region.c_str()))) {
            facilityEnd("sdk_request_failed");
            return;
        }
        facilityDeadline = Clock::now() + airportTimeout;
        facilityPending = true;
    }

    void receiveCoherentMetar(SIMCONNECT_RECV* p, DWORD size) {
        // rgData follows the complete CommBus event header. Check the received
        // byte count before forming the typed view or reading any event fields.
        constexpr auto payloadOffset = offsetof(SIMCONNECT_RECV_COMM_BUS, rgData);
        if (size <= payloadOffset) return;

        const auto* event = reinterpret_cast<const SIMCONNECT_RECV_COMM_BUS*>(p);
        if (event->uEventID != metarCommBusEvent) return;

        const auto packet = std::string_view(reinterpret_cast<const char*>(p), size);
        const auto payload = coherent_metar::bounded_single_packet_payload(
            event->dwEntryNumber, event->dwOutOf, packet, payloadOffset);
        if (!payload) return;

        std::ostringstream json;
        json << "{\"type\":\"coherentMetar\",\"source\":\"MSFS2024_COHERENT_COMMBUS\",\"payload\":";
        quoted(json, *payload);
        json << '}';
        line(json.str());
    }

    void dispatch(SIMCONNECT_RECV* p, DWORD size) {
        if (!p || size < sizeof *p || p->dwSize < sizeof *p || p->dwSize > size) return;
        const auto callbackBytes = size;
        size = p->dwSize;
        auto tail = [p,size](const void* data) -> std::optional<std::span<const std::byte>> {
            const auto* begin = reinterpret_cast<const std::byte*>(p);
            const auto* bytes = reinterpret_cast<const std::byte*>(data);
            const auto offset = static_cast<std::size_t>(bytes - begin);
            if (offset > size) return {};
            return std::span(bytes, size - offset);
        };
        switch (p->dwID) {
        case SIMCONNECT_RECV_ID_OPEN:
            connectionOpen = true;
            radioState.connected = true;
            status("connected");
            break;
        case SIMCONNECT_RECV_ID_QUIT:
            radioState.connected = false;
            invalidateRadio();
            stopping = true;
            break;
        case SIMCONNECT_RECV_ID_COMM_BUS:
            if (metarCommBusSubscribed) receiveCoherentMetar(p, size);
            break;
        case SIMCONNECT_RECV_ID_EVENT:
            if (size >= sizeof(SIMCONNECT_RECV_EVENT)) {
                const auto* e = static_cast<SIMCONNECT_RECV_EVENT*>(p);
                if (e->uEventID == pauseEvent) {
                    const bool next = e->dwData != 0;
                    if (!paused || next != *paused) {
                        tracks.reset();
                        invalidateRadio();
                    }
                    paused = next;
                    radioState.paused = next;
                    if (next && trafficPending) finishTraffic("simulation_paused");
                } else if (e->uEventID == positionEvent) {
                    resetTracks();
                    latestPosition.reset();
                    weather.reset();
                }
                else if (e->uEventID == runningEvent) {
                    const auto next = radio::sdk_bool(e->dwData);
                    if (next != radioState.running) invalidateRadio();
                    radioState.running = next;
                }
            }
            break;
        case SIMCONNECT_RECV_ID_EVENT_FRAME:
            if (size >= sizeof(SIMCONNECT_RECV_EVENT_FRAME)) {
                const auto* e = static_cast<SIMCONNECT_RECV_EVENT_FRAME*>(p);
                if ((e->uEventID == frameEvent || e->uEventID == pausedFrameEvent) &&
                    std::isfinite(e->fSimSpeed) && e->fSimSpeed > 0)
                    simRate = static_cast<double>(e->fSimSpeed);
            }
            break;
        case SIMCONNECT_RECV_ID_EVENT_FILENAME:
            if (size >= sizeof(SIMCONNECT_RECV_EVENT_FILENAME) &&
                static_cast<SIMCONNECT_RECV_EVENT_FILENAME*>(p)->uEventID == flightEvent) {
                ++flightSequence;
                trafficIdentities.reset();
                haveTitle = false;
                userCallsign.clear();
                resetTracks();
                latestPosition.reset();
                weather.reset();
            }
            break;
        case SIMCONNECT_RECV_ID_SIMOBJECT_DATA:
            if (size >= sizeof(SIMCONNECT_RECV_SIMOBJECT_DATA)) {
                const auto* m = static_cast<SIMCONNECT_RECV_SIMOBJECT_DATA*>(p);
                if (auto bytes = tail(&m->dwData)) {
                    if (m->dwRequestID == telemetryRequest && m->dwDefineID == telemetryDefinition)
                        telemetry(*bytes);
                    if (m->dwRequestID == userIdentityRequest && m->dwDefineID == userIdentityDefinition)
                        userIdentity(*bytes);
                    if (m->dwRequestID == weatherRequest && m->dwDefineID == weatherDefinition)
                        weatherReport(*bytes);
                    for (std::size_t i = 0; i < controlRequests.size(); ++i)
                        if (m->dwRequestID == controlRequests[i] && m->dwDefineID == controlDefinitions[i])
                            controlReport(i, m->dwDefineCount, *bytes);
                    const auto now = Clock::now();
                    bool radioUpdated = false;
                    for (std::size_t i = 0; i < radio::standby_channels.size(); ++i) {
                        if (m->dwRequestID == radio::standby_channels[i].request) {
                            standby.observe(m->dwRequestID, m->dwDefineID, m->dwDefineCount, *bytes, now);
                            radioUpdated = true;
                        }
                    }
                    for (std::size_t i = 0; i < radio::metadata_channels.size(); ++i) {
                        if (m->dwRequestID == radio::metadata_channels[i].request) {
                            metadata.observe(m->dwRequestID, m->dwDefineID, m->dwDefineCount, *bytes, now);
                            radioUpdated = true;
                        }
                    }
                    for (std::size_t i = 0; i < radioDefinitions.size(); ++i) {
                        if (m->dwRequestID == radioRequests[i] && m->dwDefineID == radioDefinitions[i]) {
                            radioReport(i, *bytes);
                            break;
                        }
                    }
                    if (radioUpdated) {
                        refreshRadio(now);
                        radioGuard.observe(radioState, now);
                        drainRadioSettlement();
                    }
                }
            }
            break;
        case SIMCONNECT_RECV_ID_SIMOBJECT_DATA_BYTYPE:
            if (size >= sizeof(SIMCONNECT_RECV_SIMOBJECT_DATA)) {
                const auto* m = static_cast<SIMCONNECT_RECV_SIMOBJECT_DATA*>(p);
                if (auto bytes = tail(&m->dwData)) trafficReport(*m, *bytes);
            }
            break;
        case SIMCONNECT_RECV_ID_AIRPORT_LIST:
            if (inventoryMode && !inventoryTerminal && size >= sizeof(SIMCONNECT_RECV_FACILITIES_LIST)) {
                const auto* m = static_cast<SIMCONNECT_RECV_AIRPORT_LIST*>(p);
                if (m->dwRequestID == inventoryRequest) {
                    if (auto bytes = tail(m->rgData)) inventoryPacket(*m, *bytes, callbackBytes);
                    else inventory.rejectPacket();
                }
            }
            break;
        case SIMCONNECT_RECV_ID_FACILITY_DATA:
            if (size >= sizeof(SIMCONNECT_RECV_FACILITY_DATA)) {
                const auto* m = static_cast<SIMCONNECT_RECV_FACILITY_DATA*>(p);
                if (auto bytes = tail(&m->Data)) facilityRecord(*m, *bytes);
            }
            break;
        case SIMCONNECT_RECV_ID_FACILITY_DATA_END:
            if (facilityPending && size >= sizeof(SIMCONNECT_RECV_FACILITY_DATA_END) &&
                static_cast<SIMCONNECT_RECV_FACILITY_DATA_END*>(p)->RequestId == activeFacilityRequest)
                facilityEnd("sdk_end_missing_or_invalid_rows", true);
            break;
        case SIMCONNECT_RECV_ID_EXCEPTION:
            if (size >= sizeof(SIMCONNECT_RECV_EXCEPTION))
                status("sdk_exception", static_cast<SIMCONNECT_RECV_EXCEPTION*>(p)->dwException);
            break;
        }
    }

    int run() {
        if (const auto h = SimConnect_Open(&sim, "Chinese AI ATC Pro Bridge", nullptr, 0, nullptr, 0); FAILED(h)) {
            status("open_failed", h);
            if (inventoryMode) inventoryEnd("open_failed");
            if (facilityBatchMode) {
                for (facilityBatchIndex = 0; facilityBatchIndex < facilityBatch.size(); ++facilityBatchIndex) {
                    selectFacilityBatchRequest();
                    facilityEnd("open_failed");
                }
            } else if (facilityOnlyMode) {
                facilityEnd("open_failed");
            }
            return 1;
        }
        if (inventoryMode) {
            // Nearby runtime query uses the reality-bubble list (EX1);
            // the nationwide scan keeps the all-facilities request.
            const auto h = nearbyMode
                ? SimConnect_RequestFacilitiesList_EX1(
                      sim, SIMCONNECT_FACILITY_LIST_TYPE_AIRPORT, inventoryRequest)
                : SimConnect_RequestAllFacilities(sim, SIMCONNECT_FACILITY_LIST_TYPE_AIRPORT,
                                                  inventoryRequest);
            if (FAILED(h)) {
                status("inventory_request_failed", h);
                inventoryEnd("sdk_request_failed");
                return 2;
            }
            const auto deadline = Clock::now() + inventoryTimeout;
            while (!stopping && !inventoryTerminal && Clock::now() < deadline) {
                for (int n = 0; n < 256 && !stopping && !inventoryTerminal && Clock::now() < deadline; ++n) {
                    SIMCONNECT_RECV* recv{};
                    DWORD size{};
                    if (FAILED(SimConnect_GetNextDispatch(sim, &recv, &size)) || !recv) break;
                    dispatch(recv, size);
                }
                if (!inventoryTerminal && !stopping) Sleep(15);
            }
            if (!inventoryTerminal) inventoryEnd(stopping ? "connection_closed_or_cancelled" : "sdk_timeout");
            return inventory.complete() ? 0 : 4;
        }
        if (facilityBatchMode) {
            if (facilityBatch.empty()) return 64;
            facilityOnlyMode = true;
            facilityBatchIndex = 0;
            selectFacilityBatchRequest();
            requestFacility();
            while (!stopping && !facilityOnlyTerminal) {
                for (int n = 0; n < 256 && !stopping && !facilityOnlyTerminal; ++n) {
                    SIMCONNECT_RECV* recv{};
                    DWORD size{};
                    if (FAILED(SimConnect_GetNextDispatch(sim, &recv, &size)) || !recv) break;
                    dispatch(recv, size);
                }
                if (facilityPending && Clock::now() >= facilityDeadline)
                    facilityEnd("sdk_timeout");
                if (!facilityPending && !facilityOnlyTerminal && !stopping) {
                    ++facilityBatchIndex;
                    selectFacilityBatchRequest();
                    requestFacility();
                }
                if (!stopping && !facilityOnlyTerminal) Sleep(15);
            }
            return facilityBatchComplete ? 0 : 4;
        }
        if (facilityOnlyMode) {
            requestFacility();
            const auto deadline = Clock::now() + airportTimeout;
            while (!stopping && !facilityOnlyTerminal && Clock::now() < deadline) {
                for (int n = 0; n < 256 && !stopping && !facilityOnlyTerminal && Clock::now() < deadline; ++n) {
                    SIMCONNECT_RECV* recv{};
                    DWORD size{};
                    if (FAILED(SimConnect_GetNextDispatch(sim, &recv, &size)) || !recv) break;
                    dispatch(recv, size);
                }
                if (!facilityOnlyTerminal && !stopping) Sleep(15);
            }
            if (!facilityOnlyTerminal) facilityEnd(stopping ? "connection_closed_or_cancelled" : "sdk_timeout");
            return facilityOnlyComplete ? 0 : 4;
        }
        if (const auto h = SimConnect_SubscribeToCommBusEvent(
                sim, metarCommBusEvent, metarCommBusEventName); FAILED(h)) {
            status("coherent_metar_subscription_failed", h);
        } else {
            metarCommBusSubscribed = true;
        }
        if (const auto h = registerTelemetry(); FAILED(h)) {
            status("telemetry_registration_failed", h);
            return 2;
        }
        if (const auto h = SimConnect_SubscribeToSystemEvent(sim, pauseEvent, "Pause_EX1"); FAILED(h))
            status("pause_observation_unavailable", h);
        if (const auto h = SimConnect_SubscribeToSystemEvent(sim, flightEvent, "FlightLoaded"); FAILED(h))
            status("flight_change_event_unavailable", h);
        if (const auto h = SimConnect_SubscribeToSystemEvent(sim, frameEvent, "Frame"); FAILED(h))
            status("simulation_rate_unavailable", h);
        SimConnect_SubscribeToSystemEvent(sim, pausedFrameEvent, "PauseFrame");
        SimConnect_SubscribeToSystemEvent(sim, positionEvent, "PositionChanged");
        if (const auto h = SimConnect_SubscribeToSystemEvent(sim, runningEvent, "Sim"); FAILED(h))
            status("sim_running_state_unavailable", h);
        requestWeather();
        requestAircraftControls();
        requestRadio();
        registerTrafficDefinition();
        while (!stopping) {
            if (liveOutput && liveOutput->failed()) {
                stopping = true;
                break;
            }
            bool drained = false;
            for (int n = 0; n < 256 && !stopping; ++n) {
                SIMCONNECT_RECV* recv{};
                DWORD size{};
                if (FAILED(SimConnect_GetNextDispatch(sim, &recv, &size)) || !recv) {
                    drained = true;
                    break;
                }
                dispatch(recv, size);
            }
            const auto now = Clock::now();
            if (!telemStale && now - lastValid > 6s) {
                telemStale = true;
                latestPosition.reset();
                weather.reset();
                if (liveOutput) {
                    facilityPending = false;
                    liveFacility.reset(now);
                    liveOutput->invalidate();
                }
                tracks.reset();
                trafficBatch.reset();
                trafficPending = false;
                trafficNextRequest = now + trafficInterval;
                invalidateRadio();
                status("telemetry_stale");
            }
            if (!connectionOpen && now - started > 15s) {
                if (facilityPending) facilityEnd("open_ack_timeout");
                status("open_ack_timeout");
                return 3;
            }
            serviceLiveFacility(now);
            serviceTraffic(now);
            if (drained && !stopping && (!liveOutput || !liveOutput->failed())) pollCommandPipe();
            // Do not let a large airport backlog age out valid aircraft data.
            Sleep(liveOutput && !drained ? 1 : 15);
        }
        if (liveOutput) liveOutput->invalidate();
        status("closed");
        return 0;
    }
};
} // namespace

int main(int argc, char** argv) {
    std::locale::global(std::locale::classic());
    _setmode(_fileno(stdout), _O_BINARY);
    SetConsoleCtrlHandler(consoleControl, TRUE);
    if (!simconnect_runtime::load()) {
        // No compliant SimConnect copy found in the game installation or
        // SDK. The Host turns this into plain-language repair guidance;
        // the user is never asked to find or copy a DLL manually.
        status("simconnect_runtime_missing");
        return 3;
    }
    if (argc == 3 && (std::string_view(argv[1]) == "--airport-navigation"
        || std::string_view(argv[1]) == "--airport-navigation-basic")) {
        std::string ident = argv[2];
        if (!normalizeIdent(ident, 3, 8)) {
            status("invalid_airport_identifier");
            return 64;
        }
        return queryNavigation(ident, std::string_view(argv[1]) == "--airport-navigation");
    }
    if (argc >= 2 && std::string_view(argv[1]) == "--terrain-samples")
        return queryTerrainSamples(argc, argv);
    if (argc >= 3 && std::string_view(argv[1]) == "--navigation-fixes")
        return queryNavigationFixes(argc, argv);
    Runtime runtime;
    if (argc == 2 && std::string_view(argv[1]) == "--airport-inventory") {
        runtime.inventoryMode = true;
        return runtime.run();
    }
    if (argc == 5 && std::string_view(argv[1]) == "--airport-nearby") {
        char* end{};
        runtime.nearbyLat = std::strtod(argv[2], &end);
        const bool latOk = end != argv[2] && *end == '\0';
        runtime.nearbyLon = std::strtod(argv[3], &end);
        const bool lonOk = end != argv[3] && *end == '\0';
        runtime.nearbyRadiusNm = std::strtod(argv[4], &end);
        const bool radiusOk = end != argv[4] && *end == '\0';
        if (!latOk || !lonOk || !radiusOk
            || !std::isfinite(runtime.nearbyLat) || !std::isfinite(runtime.nearbyLon)
            || !std::isfinite(runtime.nearbyRadiusNm)
            || runtime.nearbyLat < -90 || runtime.nearbyLat > 90
            || runtime.nearbyLon < -180 || runtime.nearbyLon > 180
            || runtime.nearbyRadiusNm <= 0 || runtime.nearbyRadiusNm > 200) {
            status("invalid_nearby_query");
            return 64;
        }
        runtime.nearbyMode = true;
        runtime.inventoryMode = true;
        return runtime.run();
    }
    if (argc == 3 && std::string_view(argv[1]) == "--airport-facility-batch") {
        std::ifstream manifest(argv[2], std::ios::binary);
        if (!manifest) {
            status("airport_batch_manifest_open_failed");
            return 66;
        }
        const std::string contents((std::istreambuf_iterator<char>(manifest)), std::istreambuf_iterator<char>());
        if (!parseFacilityManifest(contents, runtime.facilityBatch)) {
            status("invalid_airport_batch_manifest");
            return 64;
        }
        runtime.facilityBatchMode = true;
        runtime.facilityOnlyMode = true;
        return runtime.run();
    }
    if ((argc == 3 || argc == 4) && std::string_view(argv[1]) == "--airport-facility") {
        runtime.facilityOnlyMode = true;
        runtime.icao = argv[2];
        if (argc == 4) runtime.region = argv[3];
        if (!normalizeIdent(runtime.icao, 3, 8) ||
            (argc == 4 && !normalizeIdent(runtime.region, 1, 2))) {
            status("invalid_airport_identifier_or_region");
            return 64;
        }
        return runtime.run();
    }
    if (argc == 2) runtime.icao = argv[1];
    if (argc > 2 || (argc == 2 && !normalizeIdent(runtime.icao, 3, 7))) {
        status("invalid_airport_identifier");
        return 64;
    }
    if (runtime.icao.empty()) return runtime.run();

    const HANDLE output = GetStdHandle(STD_OUTPUT_HANDLE);
    if (!output || output == INVALID_HANDLE_VALUE) return 2;
    LiveOutput writer([output](const std::string& value) {
        std::size_t offset = 0;
        while (offset < value.size()) {
            DWORD written{};
            if (!WriteFile(output, value.data() + offset,
                           static_cast<DWORD>(value.size() - offset), &written, nullptr) || !written)
                return false;
            offset += written;
        }
        return true;
    });
    liveOutput = &writer;
    const int result = runtime.run();
    liveOutput = nullptr;
    const bool flushed = writer.close([](auto thread) { CancelSynchronousIo(thread); });
    return flushed ? result : 2;
}
