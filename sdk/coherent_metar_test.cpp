#include "coherent_metar.hpp"

#include <cassert>
#include <string>

using namespace yunji::sim::coherent_metar;

int main() {
    const std::string valid = R"({"schemaVersion":1,"messageType":"metarReport"})";
    const auto accepted = single_packet_payload(0, 1, valid);
    assert(accepted && *accepted == valid);

    assert(!single_packet_payload(1, 1, valid));
    assert(!single_packet_payload(0, 0, valid));
    assert(!single_packet_payload(0, 2, valid));
    assert(!single_packet_payload(1, 2, valid));
    assert(!single_packet_payload(0, 1, {}));
    assert(!single_packet_payload(0, 1, std::string_view("a\0b", 3)));

    const std::string oversized(maximum_payload_bytes + 1, 'x');
    assert(!single_packet_payload(0, 1, oversized));

    return 0;
}
