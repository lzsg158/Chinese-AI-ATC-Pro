#pragma once
// SimConnect runtime discovery (pure candidate logic, unit-tested on Linux).
//
// Redistribution of Microsoft's SimConnect.dll / SimConnect.msi is NOT
// confirmed for this project (no public authorization found on MSFS
// DevSupport), so the DLL is never bundled. Instead the Bridge loads the
// copy that already ships with the user's own MSFS 2024 installation:
// MSFS 2024 renamed the in-sim DLL to SimConnect_internal.dll, and per
// DevSupport staff it differs from the SDK-distributed SimConnect.dll only
// in same-process version handling, which does not affect external
// clients. The SDK copy remains a fallback for developer machines.
// Users never search for or copy a DLL by hand.
#include <algorithm>
#include <array>
#include <cctype>
#include <string>
#include <string_view>
#include <vector>

namespace yunji::sim::simconnect_loader {

// Every SimConnect export the Bridge calls. Loading is fail-closed: a
// candidate DLL missing any export is rejected and the next candidate is
// tried; if none qualifies the Bridge reports simconnect_runtime_missing.
inline constexpr std::array<std::string_view, 14> requiredExports{
    "SimConnect_Open",
    "SimConnect_Close",
    "SimConnect_AddToDataDefinition",
    "SimConnect_RequestDataOnSimObject",
    "SimConnect_RequestDataOnSimObjectType",
    "SimConnect_AddToFacilityDefinition",
    "SimConnect_RequestFacilityData",
    "SimConnect_RequestAllFacilities",
    "SimConnect_RequestFacilitiesList_EX1",
    "SimConnect_GetNextDispatch",
    "SimConnect_MapClientEventToSimEvent",
    "SimConnect_TransmitClientEvent",
    "SimConnect_SubscribeToSystemEvent",
    "SimConnect_SubscribeToCommBusEvent",
};

struct DiscoveryInputs {
    // Explicit file override (advanced/diagnostics only, never required).
    std::string overrideDllPath;
    // Directory of the running FlightSimulator2024.exe, if the sim runs.
    std::string runningSimDirectory;
    // MSFS 2024 install directories from registry / store / common paths.
    std::vector<std::string> installDirectories;
    // Directory containing ChineseAiAtcBridge.exe.
    std::string bridgeDirectory;
    // MSFS SDK roots (developer fallback only).
    std::vector<std::string> sdkRoots;
};

inline std::string joinPath(std::string_view dir, std::string_view leaf) {
    if (dir.empty()) return std::string(leaf);
    std::string out(dir);
    if (out.back() != '\\' && out.back() != '/') out += '\\';
    out += leaf;
    return out;
}

inline std::string lowerAscii(std::string_view text) {
    std::string out(text);
    std::transform(out.begin(), out.end(), out.begin(),
                   [](unsigned char c) { return static_cast<char>(std::tolower(c)); });
    return out;
}

// Ordered, de-duplicated candidate DLL paths. Game-provided copies come
// before the SDK fallback so a normal player install (no SDK) works.
inline std::vector<std::string> candidateDllPaths(const DiscoveryInputs& inputs) {
    std::vector<std::string> out;
    auto add = [&out](std::string path) {
        if (path.empty()) return;
        const auto key = lowerAscii(path);
        const bool seen = std::any_of(out.begin(), out.end(), [&key](const std::string& p) {
            return lowerAscii(p) == key;
        });
        if (!seen) out.push_back(std::move(path));
    };
    auto addSimDirectory = [&add](const std::string& dir) {
        if (dir.empty()) return;
        add(joinPath(dir, "SimConnect_internal.dll"));
        add(joinPath(dir, "SimConnect.dll"));
        // Xbox / Microsoft Store layout keeps binaries under Content\.
        add(joinPath(joinPath(dir, "Content"), "SimConnect_internal.dll"));
        add(joinPath(joinPath(dir, "Content"), "SimConnect.dll"));
    };

    add(inputs.overrideDllPath);
    addSimDirectory(inputs.runningSimDirectory);
    for (const auto& dir : inputs.installDirectories) addSimDirectory(dir);
    addSimDirectory(inputs.bridgeDirectory);
    for (const auto& root : inputs.sdkRoots) {
        if (root.empty()) continue;
        add(joinPath(joinPath(joinPath(root, "SimConnect SDK"), "lib"), "SimConnect.dll"));
    }
    return out;
}

} // namespace yunji::sim::simconnect_loader
