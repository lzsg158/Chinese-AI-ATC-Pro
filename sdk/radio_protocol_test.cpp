#include "radio_protocol.hpp"
#include <cassert>
#include <iostream>
#include <limits>
#include <sstream>
#include <string>
#include <vector>

using namespace yunji::sim::radio;
using namespace std::chrono_literals;

static void test_standby_readback() {
    Clock::time_point now{134s};
    StandbyReadback standby;
    const auto& first = standby_channels[0];
    const auto& second = standby_channels[1];
    assert(std::string_view(first.variable) == "COM STANDBY FREQUENCY:1");
    assert(std::string_view(second.variable) == "COM STANDBY FREQUENCY:2");
    auto json = [&](Clock::time_point time) {
        std::ostringstream out;
        standby.append_json(out, time);
        return out.str();
    };
    auto report = [&](const StandbyChannel& channel, double hz, Clock::time_point time) {
        standby.observe(channel.request, channel.definition, 1, std::as_bytes(std::span{&hz, 1}), time);
    };
    constexpr auto empty = R"(,"com1StandbyKhz":null,"com2StandbyKhz":null)";
    constexpr auto second_only = R"(,"com1StandbyKhz":null,"com2StandbyKhz":123500)";
    constexpr auto both = R"(,"com1StandbyKhz":118025,"com2StandbyKhz":123500)";
    assert(json(now) == empty);
    report(first, 118025000, now);
    assert(json(now - 1ms) == empty);
    assert(json(now) == R"(,"com1StandbyKhz":118025,"com2StandbyKhz":null)");
    report(second, 123499999.99, now + 1s);
    assert(json(now + 2s) == both);
    assert(json(now + 2001ms) == second_only);
    assert(json(now + 3001ms) == empty);
    standby.clear();
    assert(json(now + 1s) == empty);

    report(second, 123500000, now);
    for (double bad : {0.0, 118008333.0, 137000000.0, std::numeric_limits<double>::infinity(),
                       std::numeric_limits<double>::quiet_NaN()}) {
        report(first, 118025000, now);
        report(first, bad, now);
        assert(json(now) == second_only);
    }

    const std::array<double, 2> values{118025000, 123500000};
    const auto bytes = std::as_bytes(std::span{values});
    const auto one = bytes.first(sizeof(double));
    for (auto malformed : {bytes.first(0), bytes.first(7), bytes.first(16)}) {
        report(first, 118025000, now);
        standby.observe(first.request, first.definition, 1, malformed, now);
        assert(json(now) == second_only);
    }
    report(first, 118025000, now);
    standby.observe(first.request, second.definition, 1, one, now);
    assert(json(now) == second_only);
    report(first, 118025000, now);
    standby.observe(first.request, first.definition, 2, one, now);
    assert(json(now) == second_only);
    standby.observe(121, first.definition, 1, one, now); // active COM1 request
    assert(json(now) == second_only);
    report(first, 118025000, now);
    assert(json(now) == both);
}

int main() {
    test_standby_readback();
    const auto cmd = parse("TUNE 8 2 1 118000 127025\r");
    assert(cmd && cmd->id == 8 && cmd->generation == 2 && cmd->radio == 1 &&
           cmd->expected_khz == 118000 && cmd->target_khz == 127025);
    assert(!parse("TUNE 8 2 1 118000 127025 extra"));
    assert(!parse("TUNE  8 2 1 118000 127025"));
    assert(!parse("TUNE 8 2 1 118000 127025 "));
    assert(!parse("TUNE 0 2 1 118000 127025"));
    assert(!parse("TUNE +8 2 1 118000 127025"));
    assert(!parse("TUNE 9007199254740992 2 1 118000 127025"));
    assert(!parse("TUNE 8 18446744073709551616 1 118000 127025"));
    Framer f;
    std::vector<std::string> lines;
    auto save = [&](std::string_view text) { lines.emplace_back(text); };
    f.feed("TUNE 8 2 ", save);
    assert(lines.empty());
    f.feed("1 118000 127025\r\nTUNE 9 2 2 120025 127000\n", save);
    assert(lines.size() == 2 && parse(lines[0])->id == 8 && parse(lines[1])->id == 9);
    f.feed(std::string(1000, '8') + "\nTUNE 10 2 1 120025 127000\n", save);
    assert(lines.size() == 4 && lines[2].empty() && parse(lines[3])->id == 10);
    assert(frequency_khz(118000000.0) == 118000);
    assert(frequency_khz(123499999.99) == 123500);
    assert(!frequency_khz(118008333));
    assert(!frequency_khz(137000000));
    assert(!frequency_khz(std::numeric_limits<double>::quiet_NaN()));
    assert(selected_tx(1, 0, 0) == 1);
    assert(selected_tx(0, -1, 0) == 2);
    assert(!selected_tx(0, 0, 1));
    assert(!selected_tx(1, 1, 0));
    assert(!selected_tx(1, 0, 2));
    assert(!selected_tx(0, 0, 0));

    Clock::time_point now{134s};
    Snapshot s{};
    s.generation = 2; s.connected = true; s.running = true; s.paused = false; s.on_ground = false;
    s.com1_khz = 118000; s.com2_khz = 118500; s.transmit_radio = 1;
    s.telemetry_at = now - 500ms; s.radio_at = now - 300ms;
    s.com1_sequence = 1;
    s.com2_sequence = 1;
    Guard guard;
    assert(guard.check(*cmd, s, now).empty());
    guard.issued(*cmd, now);
    assert(guard.check(*cmd, s, now) == "duplicate_or_out_of_order");
    auto request = *cmd;
    ++request.id;
    assert(guard.check(request, s, now) == "request_pending");
    s.com1_khz = 127025;
    guard.observe(s);
    request.expected_khz = 127025;
    request.target_khz = 130000;
    ++request.id;
    assert(guard.check(request, s, now).empty());

    auto deny = [&](Snapshot updated, std::string_view reason) {
        ++request.id;
        assert(guard.check(request, updated, now) == reason);
    };
    auto changed = s;
    changed.generation = 3;
    deny(changed, "wrong_generation");
    changed = s;
    changed.connected = false;
    deny(changed, "sim_not_running");
    changed = s;
    changed.running.reset();
    deny(changed, "sim_not_running");
    changed = s;
    changed.paused = true;
    deny(changed, "paused_or_unknown");
    changed.paused.reset();
    deny(changed, "paused_or_unknown");
    changed = s;
    changed.on_ground = true;
    deny(changed, "ground_or_unknown");
    changed = s;
    changed.telemetry_at.reset();
    deny(changed, "stale_readback");
    changed = s;
    changed.radio_at = now - 3s;
    deny(changed, "stale_readback");
    changed.radio_at = now + 1s;
    deny(changed, "stale_readback");
    changed = s;
    changed.transmit_radio = 2;
    deny(changed, "transmit_radio_changed_or_unknown");
    changed.transmit_radio.reset();
    deny(changed, "transmit_radio_changed_or_unknown");
    changed = s;
    changed.com1_khz = 131000;
    deny(changed, "frequency_changed_or_unknown");
    changed.com1_khz.reset();
    deny(changed, "frequency_changed_or_unknown");
    request.target_khz = 130010;
    deny(s, "target_outside_supported_channels");
    request.target_khz = 127025;
    deny(s, "already_tuned");
    request.radio = 2;
    request.expected_khz = 118500;
    request.target_khz = 120025;
    changed = s;
    changed.transmit_radio = 2;
    ++request.id;
    assert(guard.check(request, changed, now).empty());
    // STANDBY / SWAP grammar, exact postconditions and metadata fail-closed.
    auto standby = parse_command("STANDBY 20 2 1 118000 118500 121500\r");
    assert(standby && standby->kind == CommandKind::SetStandby && standby->id == 20 &&
           standby->generation == 2 && standby->radio == 1 && standby->expected_khz == 118000 &&
           standby->expected_standby_khz == 118500 && standby->target_khz == 121500);
    auto swap = parse_command("SWAP 21 2 2 118500 118000");
    assert(swap && swap->kind == CommandKind::Swap && swap->radio == 2 &&
           swap->expected_khz == 118500 && swap->expected_standby_khz == 118000);
    assert(!parse_command("STANDBY 20 2 1 118000 118500"));
    assert(!parse_command("STANDBY 20 2 1 118000 118500 121500 extra"));
    assert(!parse_command("SWAP 21 2 1 118000"));
    assert(!parse_command("SWAP 21 2 1 118000 118500 extra"));
    assert(!parse_command("SWAP 0 2 1 118000 118500"));
    assert(parse_command("TUNE 8 2 1 118000 127025\r"));

    Snapshot safe{};
    safe.generation = 2; safe.connected = true; safe.running = true; safe.paused = false; safe.on_ground = false;
    safe.com1_khz = 118000; safe.com2_khz = 118500; safe.transmit_radio = 1;
    safe.telemetry_at = now - 500ms; safe.radio_at = now - 300ms;
    safe.com1_sequence = 4; safe.com2_sequence = 7;
    safe.com1_standby_khz = 118500; safe.com2_standby_khz = 118000;
    safe.com1_available = true; safe.com2_available = true;
    safe.com1_status = 0; safe.com2_status = 0;
    safe.com1_spacing_mode = 0; safe.com2_spacing_mode = 0;
    safe.com1_standby_at = now - 200ms; safe.com2_standby_at = now - 200ms;
    safe.com1_metadata_at = now - 150ms; safe.com2_metadata_at = now - 150ms;
    Guard g2;
    auto pick = [&](Tune command) { return command; };
    auto standby1 = *standby; standby1.radio = 1;
    assert(g2.check(standby1, safe, now).empty());
    g2.issued(standby1, now, 4);
    assert(g2.check(pick(standby1), safe, now) == "duplicate_or_out_of_order");
    auto standby2 = standby1; ++standby2.id; standby2.target_khz = 121500;
    assert(g2.check(standby2, safe, now) == "request_pending");
    safe.com1_standby_khz = 121500;
    safe.com1_sequence = 5;
    g2.observe(safe, now);
    assert(g2.pending(now) && !g2.take_settlement());
    auto settledAt = now + 1s;
    safe.com1_standby_at = settledAt;
    g2.observe(safe, settledAt);
    assert(g2.pending(settledAt) && !g2.take_settlement());
    safe.radio_at = safe.com1_metadata_at = safe.telemetry_at = settledAt;
    safe.transmit_radio = 2;
    g2.observe(safe, settledAt);
    assert(g2.pending(settledAt) && !g2.take_settlement());
    safe.transmit_radio = 1;
    g2.observe(safe, settledAt);
    assert(!g2.pending(settledAt));
    const auto standbySettlement = g2.take_settlement();
    assert(standbySettlement && standbySettlement->kind == CommandKind::SetStandby &&
           standbySettlement->id == standby1.id && standbySettlement->sequence == 5 &&
           standbySettlement->active_khz == 118000 && standbySettlement->standby_khz == 121500);
    assert(!g2.take_settlement());

    now = settledAt;
    auto swap2 = *swap; swap2.id = 30;
    auto beforeSwap = safe;
    beforeSwap.com1_khz = 121500; beforeSwap.com1_standby_khz = 118000;
    beforeSwap.com1_sequence = 6;
    auto swap1 = swap2; swap1.radio = 1; swap1.id = 31; swap1.expected_khz = 121500;
    assert(g2.check(swap1, beforeSwap, now).empty());
    g2.issued(swap1, now, 6);
    auto afterSwap = beforeSwap;
    afterSwap.com1_khz = 118000; afterSwap.com1_standby_khz = 121500; afterSwap.com1_sequence = 7;
    afterSwap.radio_at = afterSwap.com1_standby_at = afterSwap.com1_metadata_at =
        afterSwap.telemetry_at = now + 1s;
    g2.observe(afterSwap, now + 1s);
    const auto swapSettlement = g2.take_settlement();
    assert(swapSettlement && swapSettlement->kind == CommandKind::Swap && swapSettlement->sequence == 7 &&
           swapSettlement->active_khz == 118000 && swapSettlement->standby_khz == 121500);

    // A timed-out command releases the guard; a late readback must not settle it.
    auto timeoutCommand = *standby;
    timeoutCommand.id = 32; timeoutCommand.radio = 1; timeoutCommand.kind = CommandKind::SetStandby;
    timeoutCommand.expected_khz = 118000; timeoutCommand.expected_standby_khz = 121500;
    timeoutCommand.target_khz = 124000;
    Guard timeoutGuard;
    assert(timeoutGuard.check(timeoutCommand, safe, now).empty());
    timeoutGuard.issued(timeoutCommand, now);
    auto timeoutState = safe;
    timeoutState.com1_standby_khz = 124000;
    timeoutState.com1_sequence = 8;
    timeoutState.com1_standby_at = now + acknowledgement_window;
    timeoutState.com1_metadata_at = now + acknowledgement_window;
    timeoutState.telemetry_at = now + acknowledgement_window;
    timeoutState.radio_at = now + acknowledgement_window;
    timeoutGuard.observe(timeoutState, now + acknowledgement_window);
    assert(!timeoutGuard.take_settlement());
    auto timeoutRetry = timeoutCommand;
    ++timeoutRetry.id;
    auto retryState = safe;
    retryState.telemetry_at = now + acknowledgement_window;
    retryState.radio_at = now + acknowledgement_window;
    retryState.com1_standby_at = now + acknowledgement_window;
    retryState.com2_standby_at = now + acknowledgement_window;
    retryState.com1_metadata_at = now + acknowledgement_window;
    retryState.com2_metadata_at = now + acknowledgement_window;
    assert(timeoutGuard.check(timeoutRetry, retryState, now + acknowledgement_window).empty());

    auto stale = safe;
    stale.com1_standby_at = now - 3s;
    Guard g3;
    auto s1 = *standby; s1.id = 40; s1.kind = CommandKind::SetStandby; s1.radio = 1;
    s1.expected_standby_khz = 118000; s1.target_khz = 121500;
    stale.com1_standby_khz = 118000; stale.com1_standby_at = now - 100ms;
    s1.id = 41;
    assert(g3.check(s1, stale, now).empty());
    stale.com1_standby_at = now - 3s;
    s1.id = 42;
    assert(g3.check(s1, stale, now) == "stale_readback");

    auto missingMeta = stale;
    missingMeta.com1_standby_at = now - 100ms;
    missingMeta.com1_available.reset();
    s1.id = 43;
    Guard g4;
    assert(g4.check(s1, missingMeta, now) == "radio_metadata_unavailable");
    missingMeta = stale; missingMeta.com1_standby_at = now - 100ms;
    missingMeta.com1_available = false; s1.id = 44;
    assert(g4.check(s1, missingMeta, now) == "radio_unavailable");
    missingMeta = stale; missingMeta.com1_standby_at = now - 100ms;
    missingMeta.com1_status = -1; s1.id = 45;
    assert(g4.check(s1, missingMeta, now) == "radio_status_not_normal");
    missingMeta = stale; missingMeta.com1_standby_at = now - 100ms;
    missingMeta.com1_spacing_mode = 1; s1.id = 46;
    assert(g4.check(s1, missingMeta, now) == "spacing_mode_unsupported");
    missingMeta = stale; missingMeta.com1_standby_at = now - 100ms;
    missingMeta.com1_metadata_at = now - 3s; s1.id = 47;
    assert(g4.check(s1, missingMeta, now) == "stale_readback");
    missingMeta = stale; missingMeta.com1_standby_at = now - 100ms;
    missingMeta.com1_standby_khz = 118500; s1.id = 48;
    assert(g4.check(s1, missingMeta, now) == "frequency_changed_or_unknown");
    missingMeta = stale; missingMeta.com1_standby_at = now - 100ms;
    missingMeta.com1_standby_khz = 118000; s1.target_khz = 118000; s1.id = 49;
    assert(g4.check(s1, missingMeta, now) == "already_tuned");
    missingMeta = stale; missingMeta.com1_standby_at = now - 100ms;
    missingMeta.com1_standby_khz = 118000; s1.target_khz = 121505; s1.id = 50;
    assert(g4.check(s1, missingMeta, now) == "target_outside_supported_channels");

    MetadataReadback metadata;
    auto metadataJson = [&](Clock::time_point time) {
        std::ostringstream out;
        out << "{";
        metadata.append_json(out, time);
        out << "}";
        auto json = out.str();
        if (json.size() > 1 && json[1] == ',') json.erase(1, 1);
        return json;
    };
    const auto& mc1 = metadata_channels[0];
    const std::array<double, 3> good{1, 0, 0};
    metadata.observe(mc1.request, mc1.definition, 3, std::as_bytes(std::span{good}), now);
    assert(metadata.available(1) == true && metadata.status(1) == 0 && metadata.spacing(1) == 0);
    assert(metadataJson(now) == R"({"com1Available":true,"com1Status":0,"com1SpacingMode":0,"com2Available":null,"com2Status":null,"com2SpacingMode":null})");
    const std::array<double, 3> bad{2, 0, 0};
    metadata.observe(mc1.request, mc1.definition, 3, std::as_bytes(std::span{bad}), now);
    assert(!metadata.available(1) && !metadata.status(1) && !metadata.spacing(1));
    const std::array<double, 1> one{1};
    metadata.observe(mc1.request, mc1.definition, 2, std::as_bytes(std::span{one}), now);
    assert(!metadata.available(1));
    metadata.observe(mc1.request, mc1.definition, 3, std::as_bytes(std::span{good}), now);
    assert(metadataJson(now + 3s) == R"({"com1Available":null,"com1Status":null,"com1SpacingMode":null,"com2Available":null,"com2Status":null,"com2SpacingMode":null})");

    ObservationSequence coherent;
    assert(!coherent.observe(now, now, {}, now));
    assert(coherent.observe(now, now, now, now) == 1);
    assert(coherent.observe(now, now, now, now + 100ms) == 1);
    assert(coherent.observe(now + 1s, now, now, now + 1s) == 1);
    assert(coherent.observe(now + 1s, now + 1s, now + 1s, now + 1s) == 2);
    assert(!coherent.observe(now, now, now, now + 3s));

    std::cout << "Simulator COM standby readback, pipe framing and retune guards passed (offline only).\n";
}
