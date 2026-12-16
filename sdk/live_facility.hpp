#pragma once
#include <chrono>
#include <condition_variable>
#include <cstdint>
#include <deque>
#include <memory>
#include <mutex>
#include <optional>
#include <string>
#include <thread>
#include <utility>

namespace yunji::sim {

// Only used for a normal flight with an airport argument. The scanner owns
// its own retries and must keep its original streaming/evidence semantics.
class LiveFacility {
public:
    using Clock = std::chrono::steady_clock;
    using Lines = std::deque<std::string>;
    static constexpr auto timeout = std::chrono::seconds{15};
    static constexpr unsigned maxAttempts = 3;
    static constexpr std::size_t maxBytes = 16 * 1024 * 1024;
    static constexpr std::size_t maxRows = 100000;

    // Request IDs must never be recycled when a flight or aircraft changes.
    void reset(Clock::time_point now) {
        attempt_ = 0;
        active_ = false;
        due_ = now + std::chrono::seconds{1};
        discard();
    }

    std::optional<std::uint32_t> begin(Clock::time_point now) {
        if (active_ || !due_ || now < *due_) return {};
        due_.reset();
        active_ = true;
        deadline_ = now + timeout;
        ++attempt_;
        return ++serial_;
    }

    unsigned attempt() const { return attempt_; }
    bool accepts(std::uint32_t id) const { return active_ && id == serial_; }
    bool expired(Clock::time_point now) const { return active_ && now >= deadline_; }

    // The SDK allows a path endpoint to refer to a taxi point or stand.
    // Check only bounds provable here, not whether a route is traversable.
    void counts(int points, int paths, int stands) {
        hasTaxi_ = points > 0 && paths > 0;
        endpointLimit_ = points > stands ? points : stands;
    }
    void path(int start, int end) {
        if (start < 0 || end < 0) invalidPath_ = true;
        if (start > largestEndpoint_) largestEndpoint_ = start;
        if (end > largestEndpoint_) largestEndpoint_ = end;
    }
    bool indicesValid() const { return !invalidPath_ && largestEndpoint_ < endpointLimit_; }
    bool hasTaxi() const { return hasTaxi_; }

    bool stage(std::string row) {
        if (!active_ || rows_.size() >= maxRows || row.size() > maxBytes - bytes_) return false;
        bytes_ += row.size();
        rows_.push_back(std::move(row));
        return true;
    }

    enum class Decision { Retry, Complete, MissingTaxi, Failed };

    Decision assess(Clock::time_point now, bool complete, bool transient = true) {
        if (!active_) return Decision::Failed;
        complete = complete && !expired(now) && indicesValid();
        if (complete && hasTaxi_) return Decision::Complete;
        if (transient && retry(now)) return Decision::Retry;
        return complete ? Decision::MissingTaxi : Decision::Failed;
    }

    // The caller publishes only a validated batch. Failed attempts never
    // share a root, list index, or record with a later request.
    bool retry(Clock::time_point now) {
        if (!active_ || attempt_ >= maxAttempts) return false;
        active_ = false;
        discard();
        due_ = now + std::chrono::seconds{attempt_ == 1 ? 1 : 3};
        return true;
    }

    Lines finish(bool complete, std::string result) {
        active_ = false;
        due_.reset();
        if (!complete) discard();
        rows_.push_back(std::move(result));
        Lines finished;
        finished.swap(rows_);
        bytes_ = 0;
        return finished;
    }

private:
    void discard() {
        rows_.clear();
        bytes_ = 0;
        hasTaxi_ = invalidPath_ = false;
        endpointLimit_ = 0;
        largestEndpoint_ = -1;
    }
    bool hasTaxi_{}, invalidPath_{};
    int endpointLimit_{}, largestEndpoint_{-1};
    std::uint32_t serial_{0x20000000u};
    unsigned attempt_{};
    bool active_{};
    std::optional<Clock::time_point> due_{Clock::time_point::min()};
    Clock::time_point deadline_{};
    Lines rows_;
    std::size_t bytes_{};
};

// One writer owns stdout. Never hold the queue mutex across a pipe write.
// A blocked host can retain one batch, one latest sample and bounded control
// traffic. Lost control messages are fatal to this isolated connection.
class LiveOutput {
    struct State {
        std::mutex mutex;
        std::condition_variable changed;
        LiveFacility::Lines control, batch;
        std::optional<std::string> telemetry;
        bool closing{}, failed{}, exited{};

        std::string take() {
            if (control.empty() && telemetry) {
                auto value = std::move(*telemetry);
                telemetry.reset();
                return value;
            }
            auto& queue = control.empty() ? batch : control;
            auto value = std::move(queue.front());
            queue.pop_front();
            return value;
        }
    };
    std::shared_ptr<State> state_ = std::make_shared<State>();
    std::thread writer_;

public:
    template<class Sink> explicit LiveOutput(Sink sink)
        : writer_([state = state_, sink = std::move(sink)]() mutable {
            std::unique_lock lock(state->mutex);
            while (!state->failed) {
                state->changed.wait(lock, [&] {
                    return state->closing || state->failed || !state->control.empty()
                        || state->telemetry || !state->batch.empty();
                });
                if (state->failed || (state->closing && state->control.empty()
                        && !state->telemetry && state->batch.empty())) break;
                auto value = state->take();
                lock.unlock();
                value.push_back('\n');
                const bool ok = sink(value);
                lock.lock();
                if (!ok) state->failed = true;
            }
            state->exited = true;
            state->changed.notify_all();
        }) {}

    LiveOutput(const LiveOutput&) = delete;
    LiveOutput& operator=(const LiveOutput&) = delete;

    bool send(std::string line, bool telemetry = false) {
        auto& state = *state_;
        std::lock_guard lock(state.mutex);
        if (state.closing || state.failed) return false;
        if (telemetry) state.telemetry = std::move(line);
        else if (state.control.size() < 512) state.control.push_back(std::move(line));
        else state.failed = true;
        state.changed.notify_one();
        return !state.failed;
    }

    void replaceBatch(LiveFacility::Lines lines) {
        std::lock_guard lock(state_->mutex);
        state_->batch.swap(lines);
        state_->changed.notify_one();
    }

    void invalidate() {
        LiveFacility::Lines obsolete;
        std::lock_guard lock(state_->mutex);
        state_->batch.swap(obsolete);
        state_->telemetry.reset();
    }

    bool failed() const {
        std::lock_guard lock(state_->mutex);
        return state_->failed;
    }

    // Called once by the isolated executable. The sink owns its handles by
    // value, never a reference to Runtime or any SimConnect object.
    template<class Interrupt> bool close(Interrupt interrupt) {
        auto& state = *state_;
        std::unique_lock lock(state.mutex);
        state.closing = true;
        state.changed.notify_one();
        auto wait = [&] {
            return state.changed.wait_for(lock, std::chrono::milliseconds{500},
                                          [&] { return state.exited; });
        };
        if (!wait()) {
            state.failed = true;
            lock.unlock();
            interrupt(writer_.native_handle());
            lock.lock();
            if (!wait()) {
                writer_.detach(); // stuck OS write; only the shared state survives process shutdown
                return false;
            }
        }
        const bool ok = !state.failed;
        lock.unlock();
        writer_.join();
        return ok;
    }

    ~LiveOutput() {
        if (writer_.joinable()) close([](auto) {});
    }
};
} // namespace yunji::sim
