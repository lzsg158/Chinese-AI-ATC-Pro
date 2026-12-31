#pragma once

#include <charconv>
#include <cmath>
#include <optional>
#include <string>
#include <string_view>
#include <vector>

namespace yunji::sim::terrain_query {
inline constexpr std::size_t maximum_points = 20;
inline constexpr std::size_t maximum_payload = 1023; // leave space for the terminating NUL
inline constexpr std::string_view prefix = "ATCTERRAIN1|";
inline constexpr char request_event[] = "ChineseAiAtc.Terrain.Request.v1";
inline constexpr char result_event[] = "ChineseAiAtc.Terrain.Result.v1";

inline bool valid_id(std::string_view id) {
    if (id.size() != 32) return false;
    for (char c : id) if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
    return true;
}
inline std::optional<double> number(std::string_view s, double low, double high) {
    if (s.empty() || s.size() > 32) return {};
    double n{};
    const auto r = std::from_chars(s.data(), s.data() + s.size(), n);
    if (r.ec != std::errc{} || r.ptr != s.data() + s.size() || !std::isfinite(n)
        || n < low || n > high) return {};
    return n;
}
inline bool valid_point(std::string_view point) {
    const auto comma = point.find(',');
    return comma != std::string_view::npos && number(point.substr(0, comma), -90, 90)
        && number(point.substr(comma + 1), -180, 180);
}
inline std::optional<std::string> request(std::string_view id, const std::vector<std::string_view>& points) {
    if (!valid_id(id) || points.empty() || points.size() > maximum_points) return {};
    std::string out(prefix);
    out.append(id);
    out += '|';
    for (auto point : points) {
        if (!valid_point(point)) return {};
        if (out.back() != '|') out += ';';
        out.append(point);
    }
    if (out.size() > maximum_payload) return {};
    return out;
}
inline std::optional<std::vector<double>> response(std::string_view payload, std::string_view id, std::size_t count) {
    if (!valid_id(id) || count == 0 || count > maximum_points || payload.size() > maximum_payload
        || !payload.starts_with(prefix)) return {};
    payload.remove_prefix(prefix.size());
    if (!payload.starts_with(id) || payload.size() <= id.size() || payload[id.size()] != '|') return {};
    payload.remove_prefix(id.size() + 1);
    std::vector<double> values;
    for (;;) {
        const auto comma = payload.find(',');
        const auto n = number(payload.substr(0, comma), -12000, 12000);
        if (!n || values.size() >= count) return {};
        values.push_back(*n);
        if (comma == std::string_view::npos) break;
        payload.remove_prefix(comma + 1);
    }
    return values.size() == count ? std::optional{values} : std::nullopt;
}
}
