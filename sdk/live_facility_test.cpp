#ifdef _WIN32
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#endif
#include "live_facility.hpp"
#include <cassert>
#include <future>
#include <iostream>
#include <vector>

using namespace std::chrono_literals;
using namespace yunji::sim;

static void retry_and_rollover() {
    LiveFacility job;
    const LiveFacility::Clock::time_point t{100s};
    auto first = job.begin(t);
    assert(first && job.attempt() == 1 && !job.begin(t));
    assert(job.stage("first partial row"));
    assert(!job.expired(t + 14999ms) && job.expired(t + 15s));
    assert(job.retry(t + 15s));
    assert(!job.accepts(*first) && !job.begin(t + 15999ms));
    auto second = job.begin(t + 16s);
    assert(second && job.attempt() == 2 && !job.accepts(*first));
    job.counts(1, 1, 0);
    job.path(0, 1);
    assert(!job.indicesValid());
    assert(job.stage("invalid topology"));
    assert(job.retry(t + 16s));
    assert(!job.begin(t + 18999ms));
    auto third = job.begin(t + 19s);
    assert(third && job.attempt() == 3 && job.accepts(*third));
    assert(!job.accepts(*second) && !job.retry(t + 20s));
    job.path(1, 0); // child before the root
    job.counts(2, 1, 0);
    assert(job.indicesValid() && job.hasTaxi());
    assert(job.stage("new row"));
    assert((job.finish(true, "end") == LiveFacility::Lines{"new row", "end"}));
    assert(!job.begin(t + 1h) && !job.accepts(*third));

    job.reset(t + 2h);
    assert(!job.begin(t + 2h));
    auto next = job.begin(t + 2h + 1s);
    assert(next && *next != *first && !job.accepts(*third));
    assert(!job.hasTaxi() && job.attempt() == 1);
    job.path(0, -1);
    job.counts(2, 1, 3);
    assert(!job.indicesValid());
    assert(job.stage("damaged"));
    job.reset(t + 3h);
    assert(!job.accepts(*next));
    assert(job.begin(t + 3h + 1s));
    job.counts(0, 0, 4);
    assert(job.indicesValid() && !job.hasTaxi());
    assert((job.finish(true, "missing") == LiveFacility::Lines{"missing"}));
}

static void missing_or_invalid_taxi() {
    using D = LiveFacility::Decision;
    LiveFacility flight;
    const auto t = LiveFacility::Clock::now();
    for (auto dt : {0s, 1s, 4s}) {
        assert(flight.begin(t + dt));
        assert(flight.stage("valid airport"));
        flight.counts(10, 0, 2);
        const auto decision = flight.assess(t + dt, true);
        assert(decision == (dt == 4s ? D::MissingTaxi : D::Retry));
    }
    assert((flight.finish(true, "missing") == LiveFacility::Lines{"valid airport", "missing"}));

    flight.reset(t);
    assert(flight.begin(t + 1s));
    flight.counts(10, 7, 5);
    flight.path(0, 10);
    assert(flight.assess(t + 1s, true) == D::Retry);
    assert(flight.begin(t + 2s));
    flight.counts(10, 7, 5);
    assert(flight.assess(t + 17s, true) == D::Retry); // late END
    assert(flight.begin(t + 20s));
    flight.counts(10, 7, 5);
    flight.path(1, 9);
    assert(flight.assess(t + 20s, true) == D::Complete);
    flight.finish(true, "done");

    flight.reset(t);
    assert(flight.begin(t + 1s));
    assert(flight.assess(t + 1s, false, false) == D::Failed);
    flight.finish(false, "permanent error");
    assert(!flight.begin(t + 1h));
}

static void bounded_failure() {
    LiveFacility job;
    const auto t = LiveFacility::Clock::now();
    for (auto dt : {0s, 1s, 4s}) {
        assert(job.begin(t + dt));
        assert(job.stage("untrusted"));
        assert(job.retry(t + dt) == (dt != 4s));
    }
    assert((job.finish(false, "failure") == LiveFacility::Lines{"failure"}));
    assert(!job.begin(t + 10h));
    job.reset(t);
    assert(job.begin(t + 1s));
    assert(job.stage(std::string(LiveFacility::maxBytes, 'a')));
    assert(!job.stage("x"));
    assert(job.finish(false, "over limit").size() == 1);
    job.reset(t);
    assert(job.begin(t + 1s));
    for (std::size_t i = 0; i < LiveFacility::maxRows; ++i) assert(job.stage("x"));
    assert(!job.stage("x"));
    assert(job.finish(false, "too many rows").size() == 1);
}

// Gate the sink mid-row. Dispatch must still be able to publish telemetry,
// cancel stale batches, and receive a new aircraft generation without waiting.
static void slow_host(bool reset) {
    std::promise<void> entered, resume;
    auto gate = resume.get_future();
    std::vector<std::string> written;
    LiveOutput output([&](const std::string& s) {
        if (written.empty()) {
            entered.set_value();
            gate.wait();
        }
        written.push_back(s);
        return true;
    });
    output.replaceBatch({"in progress", "old row", "old end"});
    assert(entered.get_future().wait_for(5s) == std::future_status::ready);
    for (int i = 0; i < 50000; ++i) assert(output.send(std::to_string(i), true));
    if (reset) {
        output.invalidate();
        output.replaceBatch({"new row", "new end"});
        assert(output.send("new sample", true));
    }
    assert(output.send("radio result"));
    resume.set_value();
    assert(output.close([](auto) { assert(false); }));
    const std::vector<std::string> expected = {
        "in progress\n", "radio result\n", reset ? "new sample\n" : "49999\n",
        reset ? "new row\n" : "old row\n", reset ? "new end\n" : "old end\n"};
    assert(written == expected);
}

static void disconnected_host() {
    LiveOutput broken([](const std::string&) { return false; });
    assert(broken.send("first"));
    assert(!broken.close([](auto) {}));
    assert(broken.failed() && !broken.send("second"));

    std::promise<void> entered, resume;
    auto gate = resume.get_future();
    LiveOutput stalled([&](const std::string&) {
        entered.set_value();
        gate.wait();
        return true;
    });
    assert(stalled.send("blocked"));
    assert(entered.get_future().wait_for(5s) == std::future_status::ready);
    bool interrupted = false;
    assert(!stalled.close([&](auto) { interrupted = true; resume.set_value(); }));
    assert(interrupted);
}

#ifdef _WIN32
// A host which stops draining a real Windows pipe must not strand the
// simulator dispatch thread or prevent the child process from closing.
static void windows_stalled_pipe() {
    HANDLE reader{}, writer{};
    assert(CreatePipe(&reader, &writer, nullptr, 4096));
    std::promise<void> started;
    LiveOutput output([writer, &started](const std::string& line) {
        started.set_value();
        DWORD count{};
        return WriteFile(writer, line.data(), static_cast<DWORD>(line.size()), &count, nullptr)
            && count == line.size();
    });
    assert(output.send(std::string(1024 * 1024, 'x')));
    assert(started.get_future().wait_for(5s) == std::future_status::ready);
    assert(output.send("latest sample", true));
    bool cancelled = false;
    assert(!output.close([&](auto thread) { cancelled = CancelSynchronousIo(thread) != FALSE; }));
    assert(cancelled);
    CloseHandle(reader);
    CloseHandle(writer);
}
#endif

int main() {
#ifdef _WIN32
    windows_stalled_pipe();
#endif
    retry_and_rollover();
    bounded_failure();
    missing_or_invalid_taxi();
    slow_host(false);
    slow_host(true);
    disconnected_host();
    std::cout << "Live facility bounded retry, isolation and stalled output tests passed (offline only).\n";
}
