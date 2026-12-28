#pragma once
#include "wire.hpp"
#include <algorithm>
#include <array>
#include <charconv>
#include <chrono>
#include <cmath>
#include <cstdint>
#include <optional>
#include <ostream>
#include <span>
#include <string_view>

namespace yunji::sim::radio {
using Clock = std::chrono::steady_clock;
inline constexpr auto freshness = std::chrono::seconds{2};
inline constexpr auto acknowledgement_window = std::chrono::seconds{5};
inline constexpr std::uint64_t max_message_id = 9007199254740991ULL;

enum class CommandKind { Tune = 1, SetStandby = 2, Swap = 3 };

struct Tune {
    std::uint64_t id{}, generation{};
    int radio{}, expected_khz{}, target_khz{};
    CommandKind kind{CommandKind::Tune};
    int expected_standby_khz{};
};

namespace detail {
inline std::optional<std::array<std::uint64_t, 6>> parse_fields(
    std::string_view line, std::size_t count) {
    std::array<std::uint64_t, 6> fields{};
    for (std::size_t i = 0; i < count; ++i) {
        const auto space = line.find(' ');
        const auto token = line.substr(0, space);
        if (token.empty() || (i + 1 == count) != (space == line.npos)) return {};
        const auto [end, err] = std::from_chars(
            token.data(), token.data() + token.size(), fields[i], 10);
        if (err != std::errc{} || end != token.data() + token.size()) return {};
        if (space != line.npos) line.remove_prefix(space + 1);
    }
    return fields;
}
} // namespace detail

inline std::optional<Tune> parse(std::string_view line) {
    if (line.ends_with('\r')) line.remove_suffix(1);
    if (line.size() > 96 || !line.starts_with("TUNE ")) return {};
    const auto fields = detail::parse_fields(line.substr(5), 5);
    if (!fields) return {};
    const auto& f = *fields;
    if (f[0] == 0 || f[1] == 0 || f[0] > max_message_id || f[1] > max_message_id ||
        f[2] > 9 || f[3] > 999999 || f[4] > 999999) return {};
    return Tune{f[0], f[1], static_cast<int>(f[2]),
                static_cast<int>(f[3]), static_cast<int>(f[4])};
}

inline std::optional<Tune> parse_command(std::string_view line) {
    if (line.ends_with('\r')) line.remove_suffix(1);
    if (line.size() > 96) return {};
    if (line.starts_with("TUNE ")) return parse(line);
    if (line.starts_with("STANDBY ")) {
        const auto fields = detail::parse_fields(line.substr(8), 6);
        if (!fields) return {};
        const auto& f = *fields;
        if (f[0] == 0 || f[1] == 0 || f[0] > max_message_id || f[1] > max_message_id ||
            f[2] > 9 || f[3] > 999999 || f[4] > 999999 || f[5] > 999999) return {};
        Tune command{f[0], f[1], static_cast<int>(f[2]), static_cast<int>(f[3]),
                     static_cast<int>(f[5]), CommandKind::SetStandby, static_cast<int>(f[4])};
        return command;
    }
    if (line.starts_with("SWAP ")) {
        const auto fields = detail::parse_fields(line.substr(5), 5);
        if (!fields) return {};
        const auto& f = *fields;
        if (f[0] == 0 || f[1] == 0 || f[0] > max_message_id || f[1] > max_message_id ||
            f[2] > 9 || f[3] > 999999 || f[4] > 999999) return {};
        return Tune{f[0], f[1], static_cast<int>(f[2]), static_cast<int>(f[3]), 0,
                    CommandKind::Swap, static_cast<int>(f[4])};
    }
    return {};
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

inline std::optional<int> sdk_int(double datum, int minimum, int maximum) noexcept {
    if (!std::isfinite(datum) || datum < minimum || datum > maximum) return {};
    const double rounded = std::round(datum);
    if (std::abs(datum - rounded) > 0.01) return {};
    return static_cast<int>(rounded);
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
    std::optional<int> com1_standby_khz, com2_standby_khz;
    std::optional<bool> com1_available, com2_available;
    std::optional<int> com1_status, com2_status;
    std::optional<int> com1_spacing_mode, com2_spacing_mode;
    std::optional<Clock::time_point> com1_standby_at, com2_standby_at;
    std::optional<Clock::time_point> com1_metadata_at, com2_metadata_at;
    std::optional<std::uint64_t> com1_sequence, com2_sequence;
};

// A V2 sequence advances only when a complete new set of active/TX,
 // standby and metadata observations is available. Telemetry publication
 // and isolated radio callbacks cannot advance it.
class ObservationSequence {
public:
    std::optional<std::uint64_t> observe(
        std::optional<Clock::time_point> active, std::optional<Clock::time_point> standby,
        std::optional<Clock::time_point> metadata, Clock::time_point now) noexcept {
        const auto fresh = [now](auto at) {
            return at && now >= *at && now - *at <= freshness;
        };
        if (!fresh(active) || !fresh(standby) || !fresh(metadata)) return {};
        if (!last_ || (*active > *last_ && *standby > *last_ && *metadata > *last_)) {
            last_ = std::max(*active, std::max(*standby, *metadata));
            ++sequence_;
        }
        return sequence_ ? std::optional<std::uint64_t>{sequence_} : std::nullopt;
    }
private:
    std::optional<Clock::time_point> last_;
    std::uint64_t sequence_{};
};

struct RadioSettlement {
    std::uint64_t id{}, generation{}, sequence{};
    CommandKind kind{CommandKind::Tune};
    int radio{};
    int active_khz{}, standby_khz{};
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
        if (tune.kind == CommandKind::Tune) {
            if (!allowed_target(tune.target_khz)) return "target_outside_supported_channels";
            if (actual == tune.target_khz) return "already_tuned";
        } else {
            const auto standby = tune.radio == 1 ? state.com1_standby_khz : state.com2_standby_khz;
            if (!standby || *standby != tune.expected_standby_khz || !allowed_target(*standby))
                return "frequency_changed_or_unknown";
            if (!recent(tune.radio == 1 ? state.com1_standby_at : state.com2_standby_at, now))
                return "stale_readback";
            if (tune.kind == CommandKind::SetStandby) {
                if (!allowed_target(tune.target_khz)) return "target_outside_supported_channels";
                if (tune.target_khz == actual || tune.target_khz == *standby) return "already_tuned";
            } else if (actual == *standby) {
                return "already_tuned";
            }
        }
        if (pending_ && now < pending_->expires) return "request_pending";
        if (tune.kind != CommandKind::Tune) {
            const auto available = tune.radio == 1 ? state.com1_available : state.com2_available;
            const auto status = tune.radio == 1 ? state.com1_status : state.com2_status;
            const auto spacing = tune.radio == 1 ? state.com1_spacing_mode : state.com2_spacing_mode;
            const auto metadata_at = tune.radio == 1 ? state.com1_metadata_at : state.com2_metadata_at;
            if (!available || !status || !spacing) return "radio_metadata_unavailable";
            if (!*available) return "radio_unavailable";
            if (*status != 0) return "radio_status_not_normal";
            if (*spacing != 0) return "spacing_mode_unsupported";
            if (!recent(metadata_at, now)) return "stale_readback";
            if (!(tune.radio == 1 ? state.com1_sequence : state.com2_sequence))
                return "radio_observation_unavailable";
        }
        return {};
    }

    void issued(const Tune& tune, Clock::time_point now,
                std::uint64_t baseline_sequence = 0) noexcept {
        settlement_.reset();
        pending_ = Pending{tune.kind, tune.id, tune.generation, tune.radio,
                           tune.expected_khz, tune.expected_standby_khz, tune.target_khz,
                           now + acknowledgement_window, baseline_sequence, now};
    }

    void observe(const Snapshot& state, Clock::time_point now = Clock::now()) noexcept {
        if (!pending_) return;
        if (pending_->kind != CommandKind::Tune && now >= pending_->expires) return;
        const auto active = pending_->radio == 1 ? state.com1_khz : state.com2_khz;
        // Keep the legacy TUNE acknowledgement rule byte-for-byte in behavior:
        // only the active readback matching the target clears pending.
        if (pending_->kind == CommandKind::Tune) {
            if (active && *active == pending_->target_khz) pending_.reset();
            return;
        }
        if (state.generation != pending_->generation || !state.connected
            || state.running != true || state.paused != false || state.on_ground != false
            || state.transmit_radio != pending_->radio)
            return;
        if (!recent(state.telemetry_at, now) || !recent(state.radio_at, now)) return;
        const auto standby = pending_->radio == 1 ? state.com1_standby_khz : state.com2_standby_khz;
        const auto standby_at = pending_->radio == 1 ? state.com1_standby_at : state.com2_standby_at;
        const auto metadata_at = pending_->radio == 1 ? state.com1_metadata_at : state.com2_metadata_at;
        const auto available = pending_->radio == 1 ? state.com1_available : state.com2_available;
        const auto status = pending_->radio == 1 ? state.com1_status : state.com2_status;
        const auto spacing = pending_->radio == 1 ? state.com1_spacing_mode : state.com2_spacing_mode;
        if (!recent(standby_at, now) || !recent(metadata_at, now)
            || !available || !*available || !status || *status != 0
            || !spacing || *spacing != 0)
            return;
        // Every constituent of a settlement must have been independently
        // observed after transmission, not just the changed frequency.
        if (*state.radio_at <= pending_->issued_at || *standby_at <= pending_->issued_at
            || *metadata_at <= pending_->issued_at || *state.telemetry_at <= pending_->issued_at)
            return;
        if (!active || !standby) return;
        bool matched = pending_->kind == CommandKind::SetStandby
            ? *active == pending_->expected_khz && *standby == pending_->target_khz
            : *active == pending_->expected_standby_khz && *standby == pending_->expected_khz;
        if (!matched) return;
        const auto sequence = pending_->radio == 1 ? state.com1_sequence : state.com2_sequence;
        if (!sequence || *sequence <= pending_->baseline_sequence) return;
        settlement_ = RadioSettlement{pending_->id, pending_->generation, *sequence,
                                      pending_->kind, pending_->radio, *active, *standby};
        pending_.reset();
    }

    std::optional<RadioSettlement> take_settlement() noexcept {
        auto result = settlement_;
        settlement_.reset();
        return result;
    }

    bool pending(Clock::time_point now) const noexcept {
        return pending_ && now < pending_->expires;
    }

    void reset_generation() noexcept { pending_.reset(); settlement_.reset(); }

    static bool recent(std::optional<Clock::time_point> at, Clock::time_point now) noexcept {
        return at && now >= *at && now - *at <= freshness;
    }

private:
    struct Pending {
        CommandKind kind{CommandKind::Tune};
        std::uint64_t id{}, generation{};
        int radio{}, expected_khz{}, expected_standby_khz{}, target_khz{};
        Clock::time_point expires{};
        std::uint64_t baseline_sequence{};
        Clock::time_point issued_at{};
    };
    std::uint64_t newest_{};
    std::optional<Pending> pending_;
    std::optional<RadioSettlement> settlement_;
};

// Keep optional standby subscriptions separate from the active/TX frames.
// The Guard requires these readbacks for STANDBY/SWAP commands; they never
// participate in the legacy TUNE guard.
struct StandbyChannel {
    std::uint32_t definition, request;
    const char* variable;
    const char* json_key;
};
inline constexpr std::array<StandbyChannel, 2> standby_channels{{
    {128, 130, "COM STANDBY FREQUENCY:1", "com1StandbyKhz"},
    {129, 131, "COM STANDBY FREQUENCY:2", "com2StandbyKhz"},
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

    std::optional<int> value(int radio) const noexcept {
        if (radio < 1 || radio > 2) return {};
        const auto& sample = samples_[static_cast<std::size_t>(radio - 1)];
        if (!sample) return std::nullopt;
        return sample->khz;
    }

    std::optional<Clock::time_point> observed(int radio) const noexcept {
        if (radio < 1 || radio > 2) return {};
        const auto& sample = samples_[static_cast<std::size_t>(radio - 1)];
        if (!sample) return std::nullopt;
        return sample->observed;
    }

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

struct MetadataChannel {
    std::uint32_t definition, request;
    int radio;
    const char* available_var;
    const char* status_var;
    const char* spacing_var;
    const char* available_key;
    const char* status_key;
    const char* spacing_key;
};
inline constexpr std::array<MetadataChannel, 2> metadata_channels{{
    {132, 134, 1, "COM AVAILABLE:1", "COM STATUS:1", "COM SPACING MODE:1",
     "com1Available", "com1Status", "com1SpacingMode"},
    {133, 135, 2, "COM AVAILABLE:2", "COM STATUS:2", "COM SPACING MODE:2",
     "com2Available", "com2Status", "com2SpacingMode"},
}};

class MetadataReadback {
public:
    void observe(std::uint32_t request, std::uint32_t definition, std::uint32_t count,
                 std::span<const std::byte> payload, Clock::time_point now) {
        for (std::size_t i = 0; i < metadata_channels.size(); ++i) {
            const auto& channel = metadata_channels[i];
            if (request != channel.request) continue;
            auto& sample = samples_[i];
            sample.reset();
            if (definition != channel.definition || count != 3 ||
                payload.size() != sizeof(double) * 3) return;
            Reader reader(payload);
            const auto available = sdk_bool(reader.next<double>());
            const auto status = sdk_int(reader.next<double>(), -1, 255);
            const auto spacing = sdk_int(reader.next<double>(), 0, 2);
            if (reader.ok && available && status && spacing)
                sample = Sample{now, *available, *status, *spacing};
            return;
        }
    }

    void clear() noexcept { samples_ = {}; }

    std::optional<bool> available(int radio) const noexcept {
        const auto* sample = raw(radio);
        if (!sample) return std::nullopt;
        return sample->available;
    }

    std::optional<int> status(int radio) const noexcept {
        const auto* sample = raw(radio);
        if (!sample) return std::nullopt;
        return sample->status;
    }

    std::optional<int> spacing(int radio) const noexcept {
        const auto* sample = raw(radio);
        if (!sample) return std::nullopt;
        return sample->spacing;
    }

    std::optional<Clock::time_point> observed(int radio) const noexcept {
        const auto* sample = raw(radio);
        if (!sample) return std::nullopt;
        return sample->observed;
    }

    void append_json(std::ostream& out, Clock::time_point now) const {
        for (std::size_t i = 0; i < metadata_channels.size(); ++i) {
            const auto& channel = metadata_channels[i];
            const auto& sample = samples_[i];
            const bool fresh = sample && Guard::recent(sample->observed, now);
            out << ",\"" << channel.available_key << "\":";
            if (fresh) out << (sample->available ? "true" : "false");
            else out << "null";
            out << ",\"" << channel.status_key << "\":";
            if (fresh) out << sample->status;
            else out << "null";
            out << ",\"" << channel.spacing_key << "\":";
            if (fresh) out << sample->spacing;
            else out << "null";
        }
    }

private:
    struct Sample {
        Clock::time_point observed;
        bool available;
        int status;
        int spacing;
    };
    const Sample* raw(int radio) const noexcept {
        if (radio < 1 || radio > 2) return nullptr;
        const auto& sample = samples_[static_cast<std::size_t>(radio - 1)];
        return sample ? &*sample : nullptr;
    }
    std::array<std::optional<Sample>, metadata_channels.size()> samples_{};
};
} // namespace yunji::sim::radio
