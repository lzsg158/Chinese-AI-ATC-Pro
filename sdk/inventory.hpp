#pragma once
#include "wire.hpp"
#include <cstdint>
#include <sstream>
#include <string>
#include <string_view>
#include <unordered_set>
#include <utility>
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

    struct Geometry {
        std::size_t leading{};
        std::size_t stride{};
    };

    // Bridge-side adaptive path: the caller has already validated the row
    // layout against the received bytes. Only structural limits are checked
    // here; trailing bytes are limited to the SDK alignment padding range.
    bool packetWithGeometry(std::uint32_t index, std::uint32_t count, std::uint32_t rows,
                            std::size_t payloadBytes, Geometry geometry) {
        if (count == 0 || count > MaxPackets || index >= count ||
            (count > 1 && rows == 0) || geometry.stride < 32 || geometry.stride > 64 ||
            geometry.leading > 16 || rows > MaxRows - reportedRows_ ||
            (expected() && *expected() != count)) {
            rejectPacket();
            return false;
        }
        if (seen_.empty()) seen_.resize(count, false);
        if (seen_[index]) { rejectPacket(); return false; }
        const auto dataBytes = geometry.leading + static_cast<std::size_t>(rows) * geometry.stride;
        if (payloadBytes < dataBytes || payloadBytes - dataBytes > 8) {
            rejectPacket();
            return false;
        }
        seen_[index] = true;
        ++received_;
        reportedRows_ += rows;
        lastRowStride_ = geometry.stride;
        lastRowLeading_ = geometry.leading;
        return true;
    }

    // The SDK count is authoritative. A full additional packed slot can be
    // treated as an unused allocation only when every byte is zero. Do not
    // consume a plausible undeclared airport or arbitrary nonzero padding.
    bool packetWithZeroedSpareSlot(std::uint32_t index, std::uint32_t count,
                                  std::uint32_t rows, std::span<const std::byte> payload) {
        constexpr std::size_t stride = 36;
        if (rows == 0 || rows > MaxRows ||
            payload.size() != (static_cast<std::size_t>(rows) + 1) * stride ||
            !std::all_of(payload.end() - stride, payload.end(),
                         [](std::byte b) { return b == std::byte{}; })) {
            rejectPacket();
            return false;
        }
        if (!packetWithGeometry(index, count, rows, payload.size() - stride, {0, stride}))
            return false;
        ++zeroedSpareSlots_;
        return true;
    }

    // Foreign request IDs must be filtered before calling this function.
    bool packet(std::uint32_t index, std::uint32_t count, std::uint32_t rows,
                std::size_t rowBytes, std::size_t payloadBytes) {
        if (count == 0 || count > MaxPackets || index >= count ||
            (count > 1 && rows == 0) || rowBytes == 0 || rowBytes > 64 ||
            rows > MaxRows - reportedRows_ || (expected() && *expected() != count)) {
            rejectPacket();
            return false;
        }
        if (seen_.empty()) seen_.resize(count, false);
        const auto stride = rowStrideFor(rows, rowBytes, payloadBytes);
        if (seen_[index] || !stride) {
            rejectPacket();
            return false;
        }
        seen_[index] = true;
        ++received_;
        reportedRows_ += rows;
        lastRowStride_ = *stride;
        return true;
    }

    // MSFS 2024 airport list entries carry Ident[9] + Region[3] + 3x double
    // (36 data bytes), but list payloads have been observed with 36, 40 and
    // 41-byte strides (the 41-byte form has 5 trailing bytes per entry).
    // Keep the data width strict: trailing bytes are only accepted as part of
    // one of those known entry strides, never as arbitrary packet padding.
    std::size_t rowStride() const { return lastRowStride_; }
    std::size_t rowLeading() const { return lastRowLeading_; }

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
    auto zeroedSpareSlots() const { return zeroedSpareSlots_; }
private:
    static std::optional<std::size_t> rowStrideFor(std::uint32_t rows,
                                                   std::size_t rowBytes,
                                                   std::size_t payloadBytes) {
        if (rows == 0) return payloadBytes == 0 ? std::optional<std::size_t>(rowBytes) : std::nullopt;
        for (const auto stride : {rowBytes, rowBytes + 4, rowBytes + 5}) {
            if (payloadBytes == static_cast<std::size_t>(rows) * stride) return stride;
        }
        return std::nullopt;
    }

    std::vector<bool> seen_;
    std::uint32_t received_{};
    std::uint64_t reportedRows_{}, validRows_{}, invalidRows_{}, rejectedPackets_{}, zeroedSpareSlots_{};
    std::size_t lastRowStride_{};
    std::size_t lastRowLeading_{};
};



struct AirportInventoryRow {
    std::string ident;
    std::string region;
    double latitude{};
    double longitude{};
    double altitude{};
};

// MSFS 2024 SIMCONNECT_DATA_FACILITY_AIRPORT wire data:
// Ident[9] @0, Region[3] @9, Latitude @12, Longitude @20, Altitude @28.
// The host compiler's struct sizeof() is not the wire stride; strides of 36,
// 40 and 41 bytes have all been observed in multi-entry list payloads.
inline std::optional<AirportInventoryRow> decodeAirportInventoryRow(
    std::span<const std::byte> row, std::size_t doubleOffset = 12) {
    if (doubleOffset < 12 || doubleOffset > 16 || row.size() < doubleOffset + 24)
        return std::nullopt;
    std::array<double, 3> values{};
    std::memcpy(values.data(), row.data() + doubleOffset, sizeof values);
    return AirportInventoryRow{
        Reader(row.subspan(0, 9)).ascii(9),
        Reader(row.subspan(9, 3)).ascii(3),
        values[0], values[1], values[2]};
}

inline bool usableAirportInventoryRow(const AirportInventoryRow& row) {
    auto ident = row.ident;
    auto region = row.region;
    return normalizeIdent(ident, 1, 8) && normalizeIdent(region, 0, 2) &&
           valid({row.latitude, row.longitude}) && std::isfinite(row.altitude) &&
           std::abs(row.altitude) < 20000;
}

struct AirportInventoryLayout {
    InventoryProgress::Geometry geometry;
    std::size_t doubleOffset{};
    bool zeroedSpareSlot{};
};

struct AirportInventoryLayoutResult {
    std::optional<AirportInventoryLayout> layout;
    bool packedExtraSlotShape{};
    std::uint32_t packedDeclaredUsableRows{};
    bool extraSlotAllZero{};
    bool extraSlotLooksLikeAirport{};
    bool ambiguousLayout{};
};

// Use the documented count, not sizeof a compiler struct or payload-derived
// row count. PC-01 (MSFS 2024) observed count=1139 and payload=41040, exactly
// one 36-byte slot beyond the declared 1139 packed rows. The captured head
// establishes the packed candidate but not the tail's contents: accept that
// shape only with all declared rows usable and a fully zeroed extra slot;
// otherwise leave it unverified and report the tail. Keep ordinary layout
// handling for the previous exact/short-padding formats.
inline AirportInventoryLayoutResult detectAirportInventoryLayout(
    std::uint32_t rows, std::span<const std::byte> bytes) {
    AirportInventoryLayoutResult result;
    if (rows == 0 || rows > InventoryProgress::MaxRows) return result;
    const auto scoreRows = [&](std::size_t leading, std::size_t stride, std::size_t offset)
        -> std::optional<std::uint32_t> {
        const auto end = leading + static_cast<std::size_t>(rows) * stride;
        if (end > bytes.size() || stride < offset + 24) return std::nullopt;
        std::uint32_t usable = 0;
        for (std::uint32_t i = 0; i < rows; ++i) {
            const auto row = decodeAirportInventoryRow(
                bytes.subspan(leading + static_cast<std::size_t>(i) * stride, stride), offset);
            if (!row) return std::nullopt;
            if (usableAirportInventoryRow(*row)) ++usable;
        }
        return usable;
    };
    constexpr std::size_t packedStride = 36;
    const auto packedDataBytes = static_cast<std::size_t>(rows) * packedStride;
    if (bytes.size() == packedDataBytes + packedStride) {
        result.packedExtraSlotShape = true;
        const auto tail = bytes.subspan(packedDataBytes, packedStride);
        result.extraSlotAllZero = std::all_of(tail.begin(), tail.end(),
            [](std::byte b) { return b == std::byte{}; });
        if (const auto extra = decodeAirportInventoryRow(tail))
            result.extraSlotLooksLikeAirport = usableAirportInventoryRow(*extra);
        result.packedDeclaredUsableRows = scoreRows(0, packedStride, 12).value_or(0);
        if (result.packedDeclaredUsableRows == rows) {
            if (result.extraSlotAllZero)
                result.layout = AirportInventoryLayout{{0, packedStride}, 12, true};
            // Never reinterpret the tail as a larger stride to conceal an
            // undeclared/unknown row after a completely valid packed array.
            return result;
        }
    }
    std::uint32_t bestUsable = 0;
    // rgData is the documented start of the array. Do not guess a shifted
    // first airport. Also refuse equally plausible but differently decoded
    // layouts; finite misaligned doubles can otherwise look like positions.
    for (const auto offset : {std::size_t{12}, std::size_t{16}}) {
        for (std::size_t stride = 32; stride <= 64; ++stride) {
            const auto end = static_cast<std::size_t>(rows) * stride;
            if (end > bytes.size() || bytes.size() - end > 8) continue;
            const auto score = scoreRows(0, stride, offset);
            if (!score || *score == 0) continue;
            if (*score > bestUsable) {
                bestUsable = *score;
                result.layout = AirportInventoryLayout{{0, stride}, offset, false};
                result.ambiguousLayout = false;
            } else if (*score == bestUsable && result.layout &&
                       (result.layout->doubleOffset != offset ||
                        (rows > 1 && result.layout->geometry.stride != stride))) {
                result.ambiguousLayout = true;
            }
        }
    }
    if (result.ambiguousLayout) result.layout.reset();
    return result;
}

struct FacilityBatchRequest {
    std::string icao;
    std::string region;
};

// Manifest rows are ASCII "ICAO|REGION"; an empty region is valid.
// Duplicate composite keys are rejected, while the same ICAO in distinct regions is retained.
inline bool parseFacilityManifest(std::string_view text, std::vector<FacilityBatchRequest>& output) {
    std::istringstream input{std::string(text)};
    std::string line;
    std::vector<FacilityBatchRequest> parsed;
    std::unordered_set<std::string> keys;
    while (std::getline(input, line)) {
        if (!line.empty() && line.back() == '\r') line.pop_back();
        if (line.empty()) continue;
        const auto separator = line.find('|');
        if (separator == std::string::npos || line.find('|', separator + 1) != std::string::npos)
            return false;
        auto icao = line.substr(0, separator);
        auto region = line.substr(separator + 1);
        if (!normalizeIdent(icao, 3, 8) || !normalizeIdent(region, 0, 2))
            return false;
        const auto key = icao + "|" + region;
        if (!keys.insert(key).second) return false;
        parsed.push_back({std::move(icao), std::move(region)});
        if (parsed.size() > 100000) return false;
    }
    if (parsed.empty()) return false;
    output = std::move(parsed);
    return true;
}

} // namespace yunji::sim
