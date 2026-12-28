#pragma once
#include <charconv>
#include <cstdint>
#include <optional>
#include <string_view>

namespace yunji::sim::pushback {
inline constexpr std::uint64_t max_message_id = 9007199254740991ULL;

enum class Action { Start = 1, Stop = 2 };

struct Request {
    std::uint64_t id{}, generation{};
    Action action{Action::Start};
};

namespace detail {
// The whole frame is deliberately tiny: one frame is written per command and
// a malformed line is rejected, never guessed at or repaired.
inline std::optional<std::uint64_t> number(std::string_view token) {
    if (token.empty()) return {};
    std::uint64_t value{};
    const auto [end, error] = std::from_chars(
        token.data(), token.data() + token.size(), value, 10);
    if (error != std::errc{} || end != token.data() + token.size()) return {};
    return value;
}
} // namespace detail

inline std::optional<Request> parse(std::string_view line) {
    if (line.ends_with('\r')) line.remove_suffix(1);
    if (line.size() > 96 || !line.starts_with("PUSHBACK ")) return {};
    auto rest = line.substr(9);
    const auto first = rest.find(' ');
    if (first == std::string_view::npos) return {};
    const auto second = rest.find(' ', first + 1);
    if (second == std::string_view::npos) return {};
    if (rest.find(' ', second + 1) != std::string_view::npos) return {};
    const auto id = detail::number(rest.substr(0, first));
    const auto generation = detail::number(rest.substr(first + 1, second - first - 1));
    const auto action = rest.substr(second + 1);
    if (!id || !generation || *id == 0 || *generation == 0
        || *id > max_message_id || *generation > max_message_id) return {};
    if (action == "START") return Request{*id, *generation, Action::Start};
    if (action == "STOP") return Request{*id, *generation, Action::Stop};
    return {};
}
} // namespace yunji::sim::pushback
