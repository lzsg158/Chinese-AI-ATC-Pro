#include "aircraft_controls.hpp"
#include <cassert>
#include <limits>
using namespace yunji::sim::aircraft_controls;
int main() {
    const auto ap = parse(Kind::Autopilot, 1, 0);
    assert(ap && ap->available && ap->value == 0);
    const auto fixed = parse(Kind::Gear, 0, 0);
    assert(fixed && !fixed->available && !fixed->value);
    assert(parse(Kind::Gear, 1, 0.5)->value == 0.5);
    assert(parse(Kind::Flaps, 1, 3)->value == 3);
    assert(parse(Kind::IndicatedAirspeed, 1, 140)->value == 140);
    assert(!parse(Kind::IndicatedAirspeed, 1, -1));
    assert(!parse(Kind::IndicatedAirspeed, 1, 1501));
    assert(!parse(Kind::Gear, 1, 1.001));
    assert(!parse(Kind::Flaps, 1, 3.5));
    assert(!parse(Kind::Flaps, 1, 65));
    assert(!parse(Kind::Autopilot, 1, 2));
    assert(!parse(Kind::Gear, 0.5, 0));
    assert(!parse(Kind::Flaps, 1, std::numeric_limits<double>::quiet_NaN()));
}
