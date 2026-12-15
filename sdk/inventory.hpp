#pragma once
#include "wire.hpp"
#include <cstdint>
#include <vector>

namespace yunji::sim {

inline bool normalizeIdent(std::string& value, std::size_t min, std::size_t max) {
    while (!value.empty() && value.back() == ' ') value.pop_back();
    if (value.size() < min || value.size() > max) return false;
    for (char& ch : value) {
        if (ch >= 'a' && ch <= 'z') ch -= 'a' - 'A';
        if (!((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9'))) return false;
    }
    return true;
}

class InventoryProgress {
public:
    static constexpr std::uint32_t MaxPackets = 65536;
    static constexpr std::uint64_t MaxRows = 1000000;

    // Foreign request IDs must be filtered before calling this function.
    bool packet(std::uint32_t index, std::uint32_t count, std::uint32_t rows,
                std::size_t rowBytes, std::size_t payloadBytes) {
        if (count == 0 || count > MaxPackets || index >= count ||
            (count > 1 && rows == 0) || rowBytes == 0 || rows > MaxRows - reportedRows_ ||
            (expected() && *expected() != count)) {
            rejectPacket();
            return false;
        }
        if (seen_.empty()) seen_.resize(count, false);
        if (seen_[index] || payloadBytes / rowBytes != rows || payloadBytes % rowBytes != 0) {
            rejectPacket();
            return false;
        }
        seen_[index] = true;
        ++received_;
        reportedRows_ += rows;
        return true;
    }

    void rejectPacket() { ++rejectedPackets_; }
    void row(bool valid) {
        if (valid) ++validRows_;
        else ++invalidRows_;
    }
    bool accounted() const { return expected() && received_ == *expected(); }
    bool complete() const {
        return accounted() && rejectedPackets_ == 0 && invalidRows_ == 0 &&
               validRows_ > 0 && validRows_ == reportedRows_;
    }
    std::optional<std::uint32_t> expected() const {
        return seen_.empty() ? std::nullopt : std::optional(static_cast<std::uint32_t>(seen_.size()));
    }
    auto received() const { return received_; }
    auto reportedRows() const { return reportedRows_; }
    auto validRows() const { return validRows_; }
    auto invalidRows() const { return invalidRows_; }
    auto rejectedPackets() const { return rejectedPackets_; }
private:
    std::vector<bool> seen_;
    std::uint32_t received_{};
    std::uint64_t reportedRows_{}, validRows_{}, invalidRows_{}, rejectedPackets_{};
};

} // namespace yunji::sim
