#pragma once

#include <algorithm>
#include <cstddef>
#include <cstdint>
#include <optional>
#include <string_view>

namespace yunji::sim::coherent_metar {

inline constexpr std::size_t maximum_payload_bytes = 1024;

// The METAR result is intentionally bounded to one CommBus packet. The SDK
// exposes packet index/count but no message correlation token for interleaved
// senders. Rejecting multi-packet messages is safer than joining fragments
// from different panel instances into a syntactically plausible report.
inline std::optional<std::string_view> single_packet_payload(
    std::uint32_t entry_number,
    std::uint32_t packet_count,
    std::string_view payload) noexcept {
    if (entry_number != 0 || packet_count != 1 || payload.empty()
        || payload.size() > maximum_payload_bytes
        || std::find(payload.begin(), payload.end(), '\0') != payload.end()) {
        return std::nullopt;
    }
    return payload;
}

// Resolve the CommBus payload from the received packet's bounded byte view.
// The offset is derived from the official SDK structure by the caller. Never
// read beyond the received packet and never accept an unterminated fragment.
inline std::optional<std::string_view> bounded_single_packet_payload(
    std::uint32_t entry_number,
    std::uint32_t packet_count,
    std::string_view packet,
    std::size_t payload_offset) noexcept {
    if (payload_offset >= packet.size()) return std::nullopt;

    const auto terminator = packet.find('\0', payload_offset);
    if (terminator == std::string_view::npos) return std::nullopt;

    return single_packet_payload(
        entry_number, packet_count,
        packet.substr(payload_offset, terminator - payload_offset));
}

} // namespace yunji::sim::coherent_metar
