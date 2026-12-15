#include "radio_protocol.hpp"
#include <cassert>
#include <iostream>
#include <limits>
#include <string>
#include <vector>

using namespace yunji::sim::radio;
using namespace std::chrono_literals;

int main() {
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

    const Clock::time_point now{134s};
    Snapshot s{2, true, true, false, false, 118000, 118500, 1, now - 500ms, now - 300ms};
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
    std::cout << "Simulator COM pipe framing and retune guards passed (offline only).\n";
}
