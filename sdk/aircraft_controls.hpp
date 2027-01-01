#pragma once
#include <cmath>
#include <optional>

namespace yunji::sim::aircraft_controls {
enum class Kind { Autopilot, Flaps, Gear, IndicatedAirspeed };
struct Sample {
    bool available;
    std::optional<double> value;
};

// All capability groups are independent. Values are read-only observations;
// a valid SDK value is never proof that a custom model accepts commands.
inline std::optional<Sample> parse(Kind kind, double available, double value) {
    if (!std::isfinite(available) || (available != 0 && available != 1))
        return {};
    if (available == 0) return Sample{false, {}};
    if (!std::isfinite(value)) return {};
    switch (kind) {
    case Kind::Autopilot:
        if (value != 0 && value != 1) return {};
        break;
    case Kind::Flaps:
        if (value < 0 || value > 64 || std::floor(value) != value) return {};
        break;
    case Kind::IndicatedAirspeed:
        if (value < 0 || value > 1500) return {};
        break;
    case Kind::Gear:
        if (value < 0 || value > 1) return {};
        break;
    }
    return Sample{true, value};
}
}
