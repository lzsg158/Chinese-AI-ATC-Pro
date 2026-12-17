#pragma once

#include <array>
#include <cmath>
#include <optional>

namespace yunji::sim::weather {

struct Sample {
    std::optional<double> pressureAltitudeFt;
    std::optional<double> barometerHpa;
    std::optional<double> ambientPressureHpa;
    std::optional<bool> barometerStd;
    std::optional<double> windVelocityKt;
    std::optional<double> windDirectionDegTrue;
    std::optional<double> ambientVisibilityM;
    std::optional<double> ambientTemperatureC;
    std::optional<double> precipitationRateMm;
    std::optional<int> precipitationStateMask;
};

inline std::optional<double> bounded(double value, double minimum, double maximum) {
    if (!std::isfinite(value) || value < minimum || value > maximum) return {};
    return value;
}

inline std::optional<bool> boolean(double value) {
    if (!std::isfinite(value)) return {};
    return value == 0.0 ? false : true;
}

inline std::optional<int> precipitationState(double value) {
    if (!std::isfinite(value) || std::trunc(value) != value) return {};
    const auto mask = static_cast<int>(value);
    // MSFS documents 2 = none, 4 = rain and 8 = snow.
    // Preserve the combined rain/snow bit mask without interpreting it.
    if (mask != 2 && mask != 4 && mask != 8 && mask != 12) return {};
    return mask;
}

// Field order matches the SimConnect weather definition in bridge.cpp.
inline Sample parse(const std::array<double, 10>& values) {
    return {
        bounded(values[0], -2000.0, 100000.0),
        bounded(values[1], 800.0, 1100.0),
        bounded(values[2], 100.0, 1100.0),
        boolean(values[3]),
        bounded(values[4], 0.0, 400.0),
        bounded(values[5], 0.0, 360.0),
        bounded(values[6], 0.0, 100000.0),
        bounded(values[7], -100.0, 80.0),
        bounded(values[8], 0.0, 1000.0),
        precipitationState(values[9])
    };
}

} // namespace yunji::sim::weather
