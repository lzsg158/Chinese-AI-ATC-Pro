#include "wire.hpp"
#include <cassert>
#include <iostream>
#include <limits>
#include <sstream>
using namespace yunji::sim;

int main() {
    const std::array bytes{std::byte{0x01}, std::byte{0x02}, std::byte{0x03}, std::byte{0x04},
                           std::byte{'A'}, std::byte{0x01}, std::byte{0}, std::byte{'C'}};
    Reader wire(bytes);
    assert(wire.next<std::uint32_t>() == 0x04030201u);
    assert(wire.ascii(4) == "A?" && wire.ok);
    assert(wire.next<double>() == 0 && !wire.ok);
    const auto invalid = std::bit_cast<std::array<std::byte, sizeof(double)>>(
        std::numeric_limits<double>::quiet_NaN());
    Reader bad(invalid);
    (void)bad.next<double>();
    assert(!bad.ok);
    std::ostringstream quote;
    quoted(quote, "a\"\\\r\n");
    assert(quote.str() == "\"a\\\"\\\\??\"");

    Track east;
    assert(!east.observe({0, 179.999}, 1, 450, 1, false));
    const auto antimeridian = east.observe({0, -179.999}, 2, 450, 1, false);
    assert(antimeridian && std::abs(*antimeridian - 90) < 0.01);
    assert(!east.observe({0, -179.999}, 3, 0, 1, false));
    assert(!east.observe({0, -179.999}, 4, 123, 1, true));
    assert(!east.observe({0, -179.998}, 5, 123, 1, false));
    assert(!east.observe({20, 40}, 6, 123, 1, false));
    const auto north = east.observe({20.001, 40}, 7, 100, 2, false);
    assert(north && std::abs(*north) < 0.01);
    assert(!east.observe({20.002, 40}, 12, 100, 2, false));
    assert(!east.observe({91, 40}, 13, 100, 2, false));
    assert(!east.observe({20.002, 40}, 14, 100, 2, false));
    assert(!east.observe({20.003, 40}, 15, 100, 0, false));

    FacilityProgress arrivals;
    assert(arrivals.row(Group::Runway, 1, 2));
    assert(arrivals.root({2, 0, 0, 0, 0, 0, 0, 0}));
    assert(arrivals.any() && !arrivals.complete());
    assert(arrivals.row(Group::Runway, 0, 2));
    assert(arrivals.complete());
    assert(!arrivals.row(Group::Runway, 1, 2));
    assert(!arrivals.complete());
    FacilityProgress malformed;
    assert(!malformed.row(Group::Runway, 2, 2));
    assert(!malformed.any() && !malformed.complete());
    FacilityProgress broken;
    assert(broken.row(Group::TaxiPath, 0, 1));
    assert(broken.root({0, 0, 2, 0, 0, 0, 0, 0}));
    assert(broken.any() && !broken.complete());
    FacilityProgress huge;
    assert(!huge.root({65536, 0, 0, 0, 0, 0, 0, 0}));
    assert(!huge.any());
    FacilityProgress empty;
    assert(empty.root({0, 0, 0, 0, 0, 0, 0, 0}));
    assert(empty.complete());
    std::cout << "SDK bridge wire helpers: all assertions passed (offline only).\n";
}
