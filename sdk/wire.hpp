#pragma once
#include <algorithm>
#include <array>
#include <bit>
#include <cmath>
#include <cstdint>
#include <cstring>
#include <limits>
#include <numbers>
#include <optional>
#include <ostream>
#include <span>
#include <string>
#include <string_view>
#include <unordered_set>
#include <type_traits>
#include <utility>

namespace yunji::sim {
class Reader {
public:
    explicit Reader(std::span<const std::byte> bytes) : bytes_(bytes) {}
    template <class T> T next() {
        static_assert(std::endian::native == std::endian::little);
        if (bytes_.size() < sizeof(T)) {
            ok = false;
            return {};
        }
        T value;
        std::memcpy(&value, bytes_.data(), sizeof value);
        bytes_ = bytes_.subspan(sizeof value);
        if constexpr (std::is_floating_point_v<T>) {
            if (!std::isfinite(value)) ok = false;
        }
        return value;
    }
    std::string ascii(std::size_t n) {
        if (bytes_.size() < n) {
            ok = false;
            return {};
        }
        std::string value;
        for (auto ch : bytes_.first(n)) {
            const auto c = std::to_integer<unsigned char>(ch);
            if (!c) break;
            value += c >= 0x20 && c <= 0x7e ? static_cast<char>(c) : '?';
        }
        bytes_ = bytes_.subspan(n);
        return value;
    }
    bool ok = true;
private:
    std::span<const std::byte> bytes_;
};

inline void quoted(std::ostream& out, std::string_view s) {
    out << '"';
    for (unsigned char c : s) {
        if (c == '\\' || c == '"') out << '\\' << static_cast<char>(c);
        else if (c >= 0x20 && c <= 0x7e) out << static_cast<char>(c);
        else out << '?';
    }
    out << '"';
}

struct Pos { double lat{}, lon{}; };
inline bool valid(Pos p) {
    return std::abs(p.lat) <= 90 && std::abs(p.lon) <= 180;
}

class Track {
public:
    std::optional<double> observe(Pos point, double realSeconds, double groundSpeedKt,
                                  double simRate, bool paused) {
        if (!valid(point) || !std::isfinite(realSeconds) || !std::isfinite(groundSpeedKt) ||
            simRate <= 0 || !std::isfinite(simRate) || paused) {
            reset();
            return {};
        }
        const auto before = std::exchange(prev_, Fix{point, realSeconds});
        if (!before || groundSpeedKt < 2) return {};
        const double seconds = realSeconds - before->time;
        if (seconds < 0.18 || seconds > 4.0) return {};
        const double d = std::numbers::pi_v<double> / 180;
        const double a = before->position.lat * d;
        const double b = point.lat * d;
        const double delta = std::remainder(point.lon - before->position.lon, 360.0) * d;
        const double x = std::cos(b) * std::sin(delta);
        const double y = std::cos(a) * std::sin(b) - std::sin(a) * std::cos(b) * std::cos(delta);
        const double dot = std::sin(a) * std::sin(b) + std::cos(a) * std::cos(b) * std::cos(delta);
        const double shift = std::atan2(std::hypot(x, y), dot) * 6371008.8;
        const double expected = groundSpeedKt * 0.514444 * seconds * simRate;
        if (shift < 2.0 || shift > std::max(100.0, expected * 2.5 + 40)) return {};
        return std::fmod(std::atan2(x, y) / d + 360.0, 360.0);
    }
    void reset() { prev_.reset(); }
private:
    struct Fix { Pos position; double time; };
    std::optional<Fix> prev_;
};

enum class Group : std::size_t { Runway, TaxiPoint, TaxiPath, Parking, TaxiName, Jetway, Start, Approach, Count };
class FacilityProgress {
public:
    static constexpr auto groups = static_cast<std::size_t>(Group::Count);
    static constexpr std::uint32_t maxCount = 65535;
    bool root(std::array<std::int32_t, groups> expected) {
        if (root_ || std::any_of(expected.begin(), expected.end(), [](auto count) {
            return count < 0 || static_cast<std::uint32_t>(count) > maxCount;
        })) {
            reject();
            return false;
        }
        root_ = expected;
        for (std::size_t i = 0; i < groups; ++i) {
            if (count_[i] && *count_[i] != static_cast<std::uint32_t>(expected[i])) reject();
        }
        return true;
    }
    bool row(Group group, std::uint32_t index, std::uint32_t listSize) {
        const auto i = static_cast<std::size_t>(group);
        if (i >= groups || listSize > maxCount || index >= listSize ||
            (count_[i] && *count_[i] != listSize) ||
            (root_ && static_cast<std::uint32_t>((*root_)[i]) != listSize)) {
            reject();
            return false;
        }
        count_[i] = listSize;
        if (!rows_[i].insert(index).second) {
            reject();
            return false;
        }
        return true;
    }
    void reject() { clean_ = false; }
    bool complete() const {
        if (!clean_ || !root_) return false;
        for (std::size_t i = 0; i < groups; ++i)
            if (rows_[i].size() != static_cast<std::size_t>((*root_)[i])) return false;
        return true;
    }
    bool any() const {
        if (root_) return true;
        return std::any_of(rows_.begin(), rows_.end(), [](const auto& r) { return !r.empty(); });
    }
private:
    std::optional<std::array<std::int32_t, groups>> root_;
    std::array<std::optional<std::uint32_t>, groups> count_{};
    std::array<std::unordered_set<std::uint32_t>, groups> rows_;
    bool clean_{true};
};
}
