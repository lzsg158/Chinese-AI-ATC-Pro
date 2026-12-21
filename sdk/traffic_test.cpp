#include "traffic.hpp"
#include <cassert>
#include <cstdint>
#include <limits>
#include <numbers>

using yunji::sim::traffic::Batch;
using yunji::sim::traffic::IdentityRegistry;
using yunji::sim::traffic::Sample;

static Sample target(std::uint32_t id) {
    Sample value;
    value.object_id = id;
    value.latitude = 30.5;
    value.longitude = 114.3;
    value.altitude_ft = 12000;
    value.ground_speed_kt = 240;
    value.vertical_speed_fpm = -500;
    value.heading_deg_true = 180;
    value.track_deg_true = 179.5;
    value.agl_ft = 11900;
    value.callsign = "CCA1234";
    value.airline = "Air China";
    value.flight_number = "1234";
    value.title = "Airbus A320";
    return value;
}

int main() {
    static_assert(yunji::sim::traffic::definition_element_count == 58);
    assert(yunji::sim::traffic::numeric_fields[4].unit == "feet per minute");
    assert(yunji::sim::traffic::numeric_fields[9].variable == "GPS GROUND TRUE TRACK");
    assert(yunji::sim::traffic::numeric_fields[9].unit == "radians");
    const auto eastTrack = yunji::sim::traffic::ground_track_degrees(std::numbers::pi / 2, 200);
    assert(eastTrack && std::abs(*eastTrack - 90.0) < 1e-9);
    const auto stationaryTrack = yunji::sim::traffic::ground_track_degrees(
        std::numeric_limits<double>::quiet_NaN(), 0);
    assert(stationaryTrack && *stationaryTrack == 0.0);
    const auto movingWithoutTrack = yunji::sim::traffic::ground_track_degrees(
        std::numeric_limits<double>::quiet_NaN(), 120);
    assert(!movingWithoutTrack);
    assert(yunji::sim::traffic::valid_sample(target(42)));

    Batch batch;
    batch.begin(125, 7);
    assert(batch.observe(124, 1, 2, 42, true, false) == Batch::Result::WrongRequest);
    assert(batch.observe(125, 2, 2, 42, true, false) == Batch::Result::Target);
    assert(batch.observe(125, 1, 2, 0, true, true) == Batch::Result::UserAircraft);
    assert(batch.enumeration_complete());
    assert(batch.complete());
    assert(batch.received_count() == 2);
    assert(batch.target_count() == 1);
    assert(batch.user_aircraft_count() == 1);

    batch.begin(126, 7);
    assert(batch.observe(126, 1, 3, 42, true, false) == Batch::Result::Target);
    assert(!batch.enumeration_complete());
    assert(!batch.complete());
    assert(batch.received_count() == 1);

    batch.begin(127, 7);
    assert(batch.observe(127, 1, 2, 42, true, false) == Batch::Result::Target);
    assert(batch.observe(127, 1, 2, 43, true, false) == Batch::Result::Duplicate);
    assert(batch.duplicate_count() == 1);
    assert(!batch.complete());

    batch.begin(128, 7);
    assert(batch.observe(128, 1, 2, 42, true, false) == Batch::Result::Target);
    assert(batch.observe(128, 2, 2, 42, true, false) == Batch::Result::Duplicate);
    assert(batch.invalid_count() == 1);
    assert(batch.duplicate_count() == 1);
    assert(batch.enumeration_complete());
    assert(!batch.complete());

    batch.begin(129, 7);
    assert(batch.observe(129, 1, 2, 42, false, false) == Batch::Result::Invalid);
    assert(batch.observe(129, 2, 2, 43, true, false) == Batch::Result::Target);
    assert(batch.enumeration_complete());
    assert(!batch.complete());
    assert(batch.invalid_count() == 1);

    batch.begin(130, 7);
    assert(batch.observe(130, 1, 300, 42, true, false) == Batch::Result::Overflow);
    assert(batch.truncated());
    assert(!batch.enumeration_complete());
    assert(!batch.complete());

    batch.begin(131, 7);
    assert(batch.observe(131, 1, 2, 42, true, false) == Batch::Result::Target);
    assert(batch.observe(131, 2, 3, 43, true, false) == Batch::Result::Invalid);
    assert(batch.protocol_error());
    assert(!batch.enumeration_complete());

    auto invalid = target(42);
    invalid.latitude = 91;
    assert(!yunji::sim::traffic::valid_sample(invalid));
    invalid = target(42);
    invalid.ground_speed_kt = -1;
    assert(!yunji::sim::traffic::valid_sample(invalid));
    invalid = target(42);
    invalid.heading_deg_true = 361;
    assert(!yunji::sim::traffic::valid_sample(invalid));
    invalid = target(42);
    invalid.track_deg_true = 361;
    assert(!yunji::sim::traffic::valid_sample(invalid));

    batch.reset();
    assert(!batch.active());
    assert(!batch.expected_count());

    IdentityRegistry identities;
    auto first = target(50);
    auto second = target(51);
    second.callsign = first.callsign;
    identities.begin_snapshot();
    const auto firstToken = identities.observe(first);
    const auto secondToken = identities.observe(second);
    assert(firstToken != 0 && secondToken != 0 && firstToken != secondToken);
    identities.finish_snapshot(true);
    assert(identities.active_count() == 2);

    identities.begin_snapshot();
    assert(identities.observe(first) == firstToken);
    identities.finish_snapshot(true);
    assert(identities.active_count() == 1);

    identities.begin_snapshot();
    identities.finish_snapshot(false);
    assert(identities.active_count() == 1);
    identities.begin_snapshot();
    assert(identities.observe(first) == firstToken);
    identities.finish_snapshot(true);

    auto changed = first;
    changed.callsign = "CCA9999";
    identities.begin_snapshot();
    const auto changedToken = identities.observe(changed);
    assert(changedToken != firstToken);
    identities.finish_snapshot(true);
    assert(identities.active_count() == 1);

    identities.reset();
    assert(identities.active_count() == 0);
    identities.begin_snapshot();
    const auto afterResetToken = identities.observe(first);
    assert(afterResetToken != firstToken && afterResetToken != changedToken
        && afterResetToken > changedToken);
    identities.finish_snapshot(true);

    identities.begin_snapshot();
    identities.finish_snapshot(true);
    assert(identities.active_count() == 0);
    identities.begin_snapshot();
    const auto afterAbsenceToken = identities.observe(first);
    assert(afterAbsenceToken != afterResetToken);
    identities.finish_snapshot(false);
    assert(identities.active_count() == 1);

    auto user = first;
    user.user_aircraft = true;
    identities.begin_snapshot();
    assert(identities.observe(user) == 0);
    identities.finish_snapshot(false);
    assert(identities.active_count() == 1);
}
