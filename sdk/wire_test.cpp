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

    auto localized = [](std::string_view input) {
        Reader r(std::as_bytes(std::span(input.data(), input.size())));
        std::ostringstream encoded;
        r.writeLocalizedJson(encoded, input.size());
        assert(r.ok);
        return encoded.str();
    };
    assert(localized("A\"\\B") == "\"A\\\"\\\\B\"");
    assert(localized("\xe6\x9c\xba\xe5\x9c\xba") == "\"\\u673A\\u573A\"");
    assert(localized("\xc3\xa9") == "\"\\u00E9\"");
    assert(localized("\xf0\xa0\x80\x80") == "\"\\uD840\\uDC00\"");
    for (const auto* invalidText : {"\xe6\x9c", "\x80", "\xc0\xaf", "\xed\xa0\x80",
                                    "\xf4\x90\x80\x80", "\xe0\x80\xaf", "\xe6x", "\n"})
        assert(localized(invalidText) == "\"\\uFFFD\"");
    const std::string fixed("A\0__ZB", 6);
    Reader consecutive(std::as_bytes(std::span(fixed.data(), fixed.size())));
    std::ostringstream localizedName;
    consecutive.writeLocalizedJson(localizedName, 4);
    assert(localizedName.str() == "\"A\"" && consecutive.ascii(2) == "ZB" && consecutive.ok);
    consecutive.writeLocalizedJson(localizedName, 1);
    assert(!consecutive.ok);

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
