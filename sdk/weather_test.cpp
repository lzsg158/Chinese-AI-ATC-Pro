#include "weather.hpp"

#include <array>
#include <cassert>
#include <cmath>
#include <limits>

using namespace yunji::sim::weather;

int main() {
    const auto sample = parse(std::array<double, 10>{
        8500.0, 1013.25, 1000.0, 0.0, 18.5, 275.0, 5000.0, 16.0, 0.2, 4.0
    });
    assert(sample.pressureAltitudeFt == 8500.0);
    assert(sample.barometerHpa == 1013.25);
    assert(sample.ambientPressureHpa == 1000.0);
    assert(sample.barometerStd == false);
    const auto sdkTrueBoolean = parse(std::array<double, 10>{
        8500.0, 1013.25, 1000.0, -1.0, 18.5, 275.0, 5000.0, 16.0, 0.2, 4.0
    });
    assert(sdkTrueBoolean.barometerStd == true);
    assert(sample.windVelocityKt == 18.5);
    assert(sample.windDirectionDegTrue == 275.0);
    assert(sample.ambientVisibilityM == 5000.0);
    assert(sample.ambientTemperatureC == 16.0);
    assert(sample.precipitationRateMm == 0.2);
    assert(sample.precipitationStateMask == 4);

    const auto invalid = parse(std::array<double, 10>{
        std::numeric_limits<double>::quiet_NaN(), 1200.0, 0.0,
        std::numeric_limits<double>::quiet_NaN(), -1.0, 361.0, 100001.0, -101.0, -0.1, 3.5
    });
    assert(!invalid.pressureAltitudeFt);
    assert(!invalid.barometerHpa);
    assert(!invalid.ambientPressureHpa);
    assert(!invalid.barometerStd);
    assert(!invalid.windVelocityKt);
    assert(!invalid.windDirectionDegTrue);
    assert(!invalid.ambientVisibilityM);
    assert(!invalid.ambientTemperatureC);
    assert(!invalid.precipitationRateMm);
    assert(!invalid.precipitationStateMask);

    const auto partial = parse(std::array<double, 10>{
        0.0, 1013.0, 1010.0, 1.0, 12.0, 90.0, 10000.0, 22.0, 0.0, 2.0
    });
    assert(partial.pressureAltitudeFt == 0.0);
    assert(partial.barometerStd == true);
    assert(partial.precipitationStateMask == 2);

    const auto mixed = parse(std::array<double, 10>{
        0.0, 1013.0, 1010.0, 1.0, 12.0, 90.0, 10000.0, 22.0, 0.0, 12.0
    });
    assert(mixed.precipitationStateMask == 12);

    return 0;
}
