#include "simconnect_loader.hpp"
#include <cassert>
#include <iostream>
using namespace yunji::sim::simconnect_loader;

int main() {
    // Required export table covers every function the Bridge calls.
    assert(requiredExports.size() == 14);
    for (const auto name : requiredExports) assert(name.starts_with("SimConnect_"));

    DiscoveryInputs inputs;
    inputs.runningSimDirectory = R"(C:\XboxGames\Microsoft Flight Simulator 2024\Content)";
    inputs.installDirectories = {
        R"(D:\SteamLibrary\steamapps\common\Microsoft Flight Simulator 2024)",
        R"(C:\XboxGames\Microsoft Flight Simulator 2024)",
        // Duplicate of the running sim dir must be de-duplicated.
        R"(c:\xboxgames\microsoft flight simulator 2024\content)",
    };
    inputs.bridgeDirectory = R"(C:\ChineseAiAtcPro\bridge)";
    inputs.sdkRoots = {R"(C:\MSFS 2024 SDK)"};
    const auto paths = candidateDllPaths(inputs);
    assert(!paths.empty());
    // Game-provided internal DLL is tried before any SDK copy: a player
    // without the developer SDK must still connect.
    assert(paths.front() ==
           R"(C:\XboxGames\Microsoft Flight Simulator 2024\Content\SimConnect_internal.dll)");
    const auto sdkPos = std::find_if(paths.begin(), paths.end(), [](const std::string& p) {
        return p.find("MSFS 2024 SDK") != std::string::npos;
    });
    assert(sdkPos != paths.end());
    assert(sdkPos == paths.end() - 1);
    assert(*sdkPos == R"(C:\MSFS 2024 SDK\SimConnect SDK\lib\SimConnect.dll)");
    // Steam install dir and its Content variant are both probed.
    assert(std::any_of(paths.begin(), paths.end(), [](const std::string& p) {
        return p == R"(D:\SteamLibrary\steamapps\common\Microsoft Flight Simulator 2024\SimConnect_internal.dll)";
    }));
    // Case-insensitive de-duplication.
    for (std::size_t i = 0; i < paths.size(); ++i)
        for (std::size_t j = i + 1; j < paths.size(); ++j)
            assert(lowerAscii(paths[i]) != lowerAscii(paths[j]));

    // Empty inputs produce no candidates (fail-closed, no guessing).
    assert(candidateDllPaths(DiscoveryInputs{}).empty());

    // Override wins when explicitly provided.
    DiscoveryInputs overridden;
    overridden.overrideDllPath = R"(E:\diag\SimConnect.dll)";
    overridden.runningSimDirectory = R"(C:\Sim)";
    assert(candidateDllPaths(overridden).front() == R"(E:\diag\SimConnect.dll)");

    std::cout << "simconnect_loader_test OK\n";
    return 0;
}
