#pragma once
#include "wire.hpp"
#include <array>
#include <charconv>
#include <chrono>
#include <cmath>
#include <cstdint>
#include <optional>
#include <string_view>

namespace yunji::sim::radio {
using Clock = std::chrono::steady_clock;
inline constexpr auto freshness = std::chrono::seconds{2};
inline constexpr auto acknowledgement_window = std::chrono::seconds{5};
inline constexpr std::uint64_t max_message_id = 9007199254740991ULL;

struct Tune {
    std::uint64_t id{}, generation{};
    int radio{}, expected_khz{}, target_khz{};
};

inline std::optional<Tune> parse(std::string_view line) {
    if (line.ends_with('\r')) line.remove_suffix(1);
    if (!line.starts_with("TUNE ")) return {};
    line.remove_prefix(5);
    std::array<std::uint64_t,5> fields{};
    for (std::size_t i = 0; i < fields.size(); ++i) {
        const auto space = line.find(' ');
        const auto token = line.substr(0, space);
        if (token.empty() || (i + 1 == fields.size()) != (space == line.npos)) return {};
        const auto [end, err] = std::from_chars(token.data(), token.data() + token.size(), fields[i], 10);
        if (err != std::errc{} || end != token.data() + token.size()) return {};
        if (space != line.npos) line.remove_prefix(space + 1);
    }
    if (fields[0] == 0 || fields[1] == 0 || fields[0] > max_message_id || fields[1] > max_message_id ||
        fields[2] > 9 || fields[3] > 999999 || fields[4] > 999999) return {};
    return Tune{fields[0], fields[1], static_cast<int>(fields[2]),
                static_cast<int>(fields[3]), static_cast<int>(fields[4])};
}

class Framer {
public:
    template<class Handler> void feed(std::string_view bytes, Handler&& handler) {
        for (const char c : bytes) {
            if (c == '\n') {
                if (discard_) handler(std::string_view{});
                else handler(std::string_view(buf_.data(), size_));
                size_ = 0;
                discard_ = false;
            } else if (!discard_) {
                if (size_ == buf_.size()) discard_ = true;
                else buf_[size_++] = c;
            }
        }
    }
private:
    std::array<char, 96> buf_{};
    std::size_t size_{};
    bool discard_{};
};

inline std::optional<int> frequency_khz(double hz) noexcept {
    if (!std::isfinite(hz) || hz < 117999999.0 || hz > 136995001.0) return {};
    const double integral = std::round(hz / 1000.0);
    if (std::abs(hz - integral * 1000.0) > 1.0) return {}; // never invent an 8.33 channel from a carrier
    return static_cast<int>(integral);
}

inline std::optional<bool> sdk_bool(double datum) noexcept {
    if (datum == 0.0) return false;
    if (datum == 1.0 || datum == -1.0) return true;
    return {};
}

inline std::optional<int> selected_tx(double first, double second, double third) noexcept {
    const auto a = sdk_bool(first);
    const auto b = sdk_bool(second);
    const auto c = sdk_bool(third);
    if (!a || !b || !c || *c || *a == *b) return {};
    return *a ? 1 : 2;
}

inline bool allowed_target(int khz) noexcept {
    // Chinese AI ATC Pro's assigned channels use 25 kHz spacing. Do not round or
    // write non-grid targets to aircraft that may use 8.33 channel labels.
    return khz >= 118000 && khz <= 136975 && khz % 25 == 0;
}

struct Snapshot {
    std::uint64_t generation{};
    bool connected{};
    std::optional<bool> running, paused, on_ground;
    std::optional<int> com1_khz, com2_khz, transmit_radio;
    std::optional<Clock::time_point> telemetry_at, radio_at;
};

class Guard {
public:
    std::string_view check(const Tune& tune, const Snapshot& state, Clock::time_point now) noexcept {
        if (tune.id <= newest_) return "duplicate_or_out_of_order";
        newest_ = tune.id;
        if (tune.generation != state.generation) return "wrong_generation";
        if (!state.connected || state.running != true) return "sim_not_running";
        if (state.paused != false) return "paused_or_unknown";
        if (state.on_ground != false) return "ground_or_unknown";
        if (!recent(state.telemetry_at, now) || !recent(state.radio_at, now)) return "stale_readback";
        if ((tune.radio != 1 && tune.radio != 2) || state.transmit_radio != tune.radio)
            return "transmit_radio_changed_or_unknown";
        const auto actual = tune.radio == 1 ? state.com1_khz : state.com2_khz;
        if (actual != tune.expected_khz) return "frequency_changed_or_unknown";
        if (!allowed_target(tune.target_khz)) return "target_outside_supported_channels";
        if (actual == tune.target_khz) return "already_tuned";
        if (pending_ && now < pending_->expires) return "request_pending";
        return {};
    }

    void issued(const Tune& tune, Clock::time_point now) noexcept {
        pending_ = Pending{tune.radio, tune.target_khz, now + acknowledgement_window};
    }

    void observe(const Snapshot& state) noexcept {
        if (pending_ && (pending_->radio == 1 ? state.com1_khz : state.com2_khz) == pending_->target_khz)
            pending_.reset();
    }

    void reset_generation() noexcept { pending_.reset(); }

    static bool recent(std::optional<Clock::time_point> at, Clock::time_point now) noexcept {
        return at && now >= *at && now - *at <= freshness;
    }

private:
    struct Pending { int radio{}, target_khz{}; Clock::time_point expires{}; };
    std::uint64_t newest_{};
    std::optional<Pending> pending_;
};

// Keep optional standby subscriptions separate from the active/TX frames.
// Neither standby observations nor their timestamps participate in Guard.
struct StandbyChannel {
    std::uint32_t definition, request;
    const char* variable;
    const char* json_key;
};
inline constexpr std::array<StandbyChannel, 2> standby_channels{{
    {124, 126, "COM STANDBY FREQUENCY:1", "com1StandbyKhz"},
    {125, 127, "COM STANDBY FREQUENCY:2", "com2StandbyKhz"},
}};

class StandbyReadback {
public:
    void observe(std::uint32_t request, std::uint32_t definition, std::uint32_t count,
                 std::span<const std::byte> payload, Clock::time_point now) {
        for (std::size_t i = 0; i < standby_channels.size(); ++i) {
            const auto& channel = standby_channels[i];
            if (request != channel.request) continue;
            auto& sample = samples_[i];
            sample.reset();
            if (definition != channel.definition || count != 1 || payload.size() != sizeof(double))
                return;
            Reader reader(payload);
            const auto khz = frequency_khz(reader.next<double>());
            if (reader.ok && khz) sample = Sample{now, *khz};
            return;
        }
    }

    void clear() noexcept { samples_ = {}; }

    void append_json(std::ostream& out, Clock::time_point now) const {
        for (std::size_t i = 0; i < standby_channels.size(); ++i) {
            out << ",\"" << standby_channels[i].json_key << "\":";
            const auto& sample = samples_[i];
            if (sample && Guard::recent(sample->observed, now)) out << sample->khz;
            else out << "null";
        }
    }

private:
    struct Sample {
        Clock::time_point observed;
        int khz;
    };
    std::array<std::optional<Sample>, standby_channels.size()> samples_{};
};
} // namespace yunji::sim::radio
