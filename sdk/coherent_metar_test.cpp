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

    const std::string header = "COMM-BUS-HEADER";
    std::string packet = header + valid;
    packet.push_back('\0');
    const auto bounded = bounded_single_packet_payload(
        0, 1, packet, header.size());
    assert(bounded && *bounded == valid);

    // The received buffer must contain the complete header offset and a
    // terminating NUL inside its own byte range.
    assert(!bounded_single_packet_payload(0, 1, header, header.size()));
    assert(!bounded_single_packet_payload(0, 1, header, header.size() + 1));
    assert(!bounded_single_packet_payload(0, 1, header + valid, header.size()));
    assert(!bounded_single_packet_payload(0, 1, packet, packet.size()));

    std::string emptyPayload = header;
    emptyPayload.push_back('\0');
    assert(!bounded_single_packet_payload(0, 1, emptyPayload, header.size()));

    std::string oversizedPacket = header + oversized;
    oversizedPacket.push_back('\0');
    assert(!bounded_single_packet_payload(0, 1, oversizedPacket, header.size()));

    assert(!bounded_single_packet_payload(1, 1, packet, header.size()));
    assert(!bounded_single_packet_payload(0, 2, packet, header.size()));

    return 0;
}
