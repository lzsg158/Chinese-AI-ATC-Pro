#pragma once
// Isolated, read-only SimConnect query. Never modifies the simulator's route.
#include <vector>

namespace yunji::sim {
inline std::vector<const char*> navigation_definition() {
    std::vector<const char*> fields{"OPEN AIRPORT", "ICAO", "REGION", "N_DEPARTURES", "N_ARRIVALS"};
    auto leg = [&] {
        fields.insert(fields.end(), {"OPEN APPROACH_LEG", "TYPE", "FIX_ICAO", "FIX_REGION",
            "FIX_TYPE", "FIX_LATITUDE", "FIX_LONGITUDE", "CLOSE APPROACH_LEG"});
    };
    auto procedure = [&](const char* open, const char* close) {
        fields.insert(fields.end(), {open, "NAME", "N_RUNWAY_TRANSITIONS",
            "N_ENROUTE_TRANSITIONS", "N_APPROACH_LEGS", "OPEN RUNWAY_TRANSITION",
            "RUNWAY_NUMBER", "RUNWAY_DESIGNATOR", "N_APPROACH_LEGS"});
        leg();
        fields.insert(fields.end(), {"CLOSE RUNWAY_TRANSITION", "OPEN ENROUTE_TRANSITION",
            "NAME", "N_APPROACH_LEGS"});
        leg();
        fields.push_back("CLOSE ENROUTE_TRANSITION");
        leg();
        fields.push_back(close);
    };
    procedure("OPEN DEPARTURE", "CLOSE DEPARTURE");
    procedure("OPEN ARRIVAL", "CLOSE ARRIVAL");
    fields.push_back("CLOSE AIRPORT");
    return fields;
}
}
