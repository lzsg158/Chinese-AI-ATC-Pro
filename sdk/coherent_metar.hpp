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

} // namespace yunji::sim::coherent_metar
