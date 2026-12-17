#pragma once
#include <array>
#include <cmath>
#include <cstddef>
#include <cstdint>
#include <optional>
#include <numbers>
#include <string>
#include <string_view>
#include <unordered_set>

namespace yunji::sim::traffic {

struct NumericField {
    std::string_view variable;
    std::string_view unit;
};

inline constexpr std::array<NumericField, 10> numeric_fields{{
    {"PLANE LATITUDE", "degrees"},
    {"PLANE LONGITUDE", "degrees"},
    {"PLANE ALTITUDE", "feet"},
    {"GROUND VELOCITY", "knots"},
    {"VERTICAL SPEED", "feet per minute"},
    {"SIM ON GROUND", "bool"},
    {"PLANE HEADING DEGREES TRUE", "degrees"},
    {"IS USER SIM", "bool"},
    {"AIRCRAFT AGL", "feet"},
    {"GPS GROUND TRUE TRACK", "radians"}
}};
inline constexpr std::size_t string_payload_bytes = 32 + 64 + 32 + 256;
inline constexpr std::size_t definition_element_count =
    numeric_fields.size() + string_payload_bytes / sizeof(double);
static_assert(definition_element_count == 58);

inline std::optional<double> ground_track_degrees(double radians, double ground_speed_knots) {
    if (!std::isfinite(ground_speed_knots) || ground_speed_knots < 0.0
        || ground_speed_knots > 1500.0) return std::nullopt;
    if (std::isfinite(radians) && radians >= 0.0 && radians <= 2.0 * std::numbers::pi)
        return radians * 180.0 / std::numbers::pi;
    if (ground_speed_knots <= 1.0) return 0.0;
    return std::nullopt;
}

inline constexpr std::size_t max_objects_per_snapshot = 256;

struct Sample {
    std::uint32_t object_id{};
    double latitude{};
    double longitude{};
    double altitude_ft{};
    double ground_speed_kt{};
    double vertical_speed_fpm{};
    double heading_deg_true{};
    double track_deg_true{};
    double agl_ft{};
    bool on_ground{};
    bool user_aircraft{};
    std::string callsign;
    std::string airline;
    std::string flight_number;
    std::string title;
};

inline bool valid_sample(const Sample& value) {
    return (value.user_aircraft || value.object_id != 0)
        && std::isfinite(value.latitude) && value.latitude >= -90.0 && value.latitude <= 90.0
        && std::isfinite(value.longitude) && value.longitude >= -180.0 && value.longitude <= 180.0
        && std::isfinite(value.altitude_ft) && value.altitude_ft >= -2000.0 && value.altitude_ft <= 100000.0
        && std::isfinite(value.ground_speed_kt) && value.ground_speed_kt >= 0.0 && value.ground_speed_kt <= 1500.0
        && std::isfinite(value.vertical_speed_fpm) && value.vertical_speed_fpm >= -30000.0
        && value.vertical_speed_fpm <= 30000.0
        && std::isfinite(value.heading_deg_true) && value.heading_deg_true >= 0.0
        && value.heading_deg_true <= 360.0
        && std::isfinite(value.track_deg_true) && value.track_deg_true >= 0.0
        && value.track_deg_true <= 360.0
        && std::isfinite(value.agl_ft) && value.agl_ft >= -2000.0 && value.agl_ft <= 100000.0;
}

class Batch {
public:
    enum class Result { Target, UserAircraft, Invalid, Duplicate, WrongRequest, Overflow };

    void begin(std::uint32_t request_id, std::uint64_t generation) {
        reset();
        active_ = true;
        request_id_ = request_id;
        generation_ = generation;
    }

    void reset() {
        active_ = false;
        request_id_ = 0;
        generation_ = 0;
        expected_count_ = 0;
        received_count_ = 0;
        target_count_ = 0;
        user_aircraft_count_ = 0;
        invalid_count_ = 0;
        duplicate_count_ = 0;
        truncated_ = false;
        protocol_error_ = false;
        seen_.fill(false);
        object_ids_.clear();
    }

    Result observe(std::uint32_t request_id, std::uint32_t entry_number,
                   std::uint32_t reported_count, std::uint32_t object_id,
                   bool sample_valid, bool user_aircraft) {
        if (!active_ || request_id != request_id_) return Result::WrongRequest;
        if (reported_count == 0 || entry_number == 0 || entry_number > reported_count) {
            protocol_error_ = true;
            return Result::Invalid;
        }

        if (expected_count_ == 0) {
            expected_count_ = reported_count;
            if (reported_count > max_objects_per_snapshot) {
                truncated_ = true;
                return Result::Overflow;
            }
        } else if (expected_count_ != reported_count) {
            protocol_error_ = true;
            return Result::Invalid;
        }

        if (seen_[entry_number - 1]) {
            ++duplicate_count_;
            return Result::Duplicate;
        }

        seen_[entry_number - 1] = true;
        ++received_count_;
        if (!sample_valid) {
            ++invalid_count_;
            return Result::Invalid;
        }
        if (user_aircraft) {
            ++user_aircraft_count_;
            return Result::UserAircraft;
        }
        if (object_id == 0) {
            ++invalid_count_;
            return Result::Invalid;
        }
        if (!object_ids_.insert(object_id).second) {
            ++invalid_count_;
            ++duplicate_count_;
            return Result::Duplicate;
        }

        ++target_count_;
        return Result::Target;
    }

    bool active() const { return active_; }
    std::uint32_t request_id() const { return request_id_; }
    std::uint64_t generation() const { return generation_; }
    std::optional<std::uint32_t> expected_count() const {
        return expected_count_ == 0 ? std::nullopt : std::optional(expected_count_);
    }
    std::uint32_t received_count() const { return received_count_; }
    std::uint32_t target_count() const { return target_count_; }
    std::uint32_t user_aircraft_count() const { return user_aircraft_count_; }
    std::uint32_t invalid_count() const { return invalid_count_; }
    std::uint32_t duplicate_count() const { return duplicate_count_; }
    bool truncated() const { return truncated_; }
    bool protocol_error() const { return protocol_error_; }

    bool enumeration_complete() const {
        return expected_count_ != 0 && received_count_ == expected_count_ && !protocol_error_;
    }
    bool complete() const {
        return enumeration_complete() && invalid_count_ == 0 && duplicate_count_ == 0 && !truncated_;
    }

private:
    bool active_{};
    std::uint32_t request_id_{};
    std::uint64_t generation_{};
    std::uint32_t expected_count_{};
    std::uint32_t received_count_{};
    std::uint32_t target_count_{};
    std::uint32_t user_aircraft_count_{};
    std::uint32_t invalid_count_{};
    std::uint32_t duplicate_count_{};
    bool truncated_{};
    bool protocol_error_{};
    std::array<bool, max_objects_per_snapshot> seen_{};
    std::unordered_set<std::uint32_t> object_ids_;
};
} // namespace yunji::sim::traffic
