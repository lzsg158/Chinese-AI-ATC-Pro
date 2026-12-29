#include "inventory.hpp"
#include <cassert>
#include <iostream>
using namespace yunji::sim;

int main() {
    InventoryProgress all;
    assert(!all.expected() && !all.accounted());
    assert(all.packet(2, 3, 1, 36, 36)); // SDK may deliver packets out of order.
    all.row(true);
    assert(all.expected() == 3 && all.received() == 1 && !all.complete());
    assert(all.packet(0, 3, 2, 36, 72));
    all.row(true); all.row(true);
    assert(!all.accounted());
    assert(all.packet(1, 3, 1, 36, 36));
    assert(all.accounted() && !all.complete()); // Packet receipt alone is not enough.
    all.row(true);
    assert(all.complete() && all.reportedRows() == 4 && all.validRows() == 4);

    InventoryProgress duplicate;
    assert(duplicate.packet(0, 2, 1, 36, 36));
    duplicate.row(true);
    assert(!duplicate.packet(0, 2, 1, 36, 36));
    assert(duplicate.packet(1, 2, 1, 36, 36));
    duplicate.row(true);
    assert(duplicate.accounted() && !duplicate.complete() && duplicate.rejectedPackets() == 1);

    InventoryProgress corrupted;
    assert(!corrupted.packet(0, 0, 1, 36, 36));
    assert(!corrupted.packet(0, 65537, 1, 36, 36));
    assert(!corrupted.packet(3, 3, 1, 36, 36));
    assert(!corrupted.packet(2, 3, 0, 36, 0));
    assert(!corrupted.packet(2, 3, 1, 0, 36));
    assert(!corrupted.packet(2, 3, 1000001, 36, 36000036));
    assert(!corrupted.packet(2, 3, 1, 36, 35));
    assert(!corrupted.packet(2, 3, 1, 36, 37));
    assert(!corrupted.packet(1, 3, 1, 36, 72));
    assert(!corrupted.packet(0, 1, 1, 36, 36)); // Conflicting packet total.
    assert(corrupted.received() == 0 && corrupted.rejectedPackets() == 10);

    InventoryProgress hole;
    assert(hole.packet(0, 3, 1, 36, 36));
    assert(hole.packet(2, 3, 1, 36, 36));
    hole.row(true); hole.row(true);
    assert(!hole.accounted() && !hole.complete() && hole.validRows() == 2);

    InventoryProgress oneInvalid;
    assert(oneInvalid.packet(0, 1, 2, 36, 72));
    oneInvalid.row(true); oneInvalid.row(false);
    assert(oneInvalid.accounted() && !oneInvalid.complete() && oneInvalid.invalidRows() == 1);

    InventoryProgress empty;
    assert(empty.packet(0, 1, 0, 36, 0));
    assert(empty.accounted() && !empty.complete());

    // MSFS 2024 airport list payloads use 36 data bytes with 36/40/41-byte strides.
    InventoryProgress padded41;
    assert(padded41.packet(0, 2, 2, 36, 82));
    assert(padded41.rowStride() == 41 && !padded41.accounted());
    assert(padded41.packet(1, 2, 1, 36, 41));
    padded41.row(true); padded41.row(true); padded41.row(true);
    assert(padded41.complete() && padded41.reportedRows() == 3);
    InventoryProgress aligned40;
    assert(aligned40.packet(0, 1, 2, 36, 80));
    assert(aligned40.rowStride() == 40);
    aligned40.row(true); aligned40.row(true);
    assert(aligned40.complete());
    // Bridge adaptive geometry accepts a self-consistent layout beyond the
    // fixed 36/40/41 legacy set (payload 96 = 2 rows x 48 bytes).
    InventoryProgress adaptive;
    assert(adaptive.packetWithGeometry(0, 1, 2, 96, {0, 48}));
    assert(adaptive.rowStride() == 48);
    adaptive.row(true); adaptive.row(true);
    assert(adaptive.complete());
    InventoryProgress trailingPadding;
    assert(trailingPadding.packetWithGeometry(0, 1, 1, 44, {0, 36}));
    assert(trailingPadding.rowStride() == 36);
    trailingPadding.row(true);
    assert(trailingPadding.complete());
    InventoryProgress unknownStride;
    assert(!unknownStride.packet(0, 1, 1, 36, 38));
    assert(!unknownStride.packet(0, 1, 2, 36, 76));
    assert(!unknownStride.packet(0, 1, 1, 36, 42));
    assert(unknownStride.received() == 0 && unknownStride.rejectedPackets() == 3);
    std::vector<std::byte> rowBytes(41, std::byte{0xAA});
    std::memcpy(rowBytes.data(), "ZBAA     ", 9);
    std::memcpy(rowBytes.data() + 9, "ZB ", 3);
    const double lat = 40.08010101318359, lon = 116.58499908447266, alt = 35.0;
    std::memcpy(rowBytes.data() + 12, &lat, sizeof lat);
    std::memcpy(rowBytes.data() + 20, &lon, sizeof lon);
    std::memcpy(rowBytes.data() + 28, &alt, sizeof alt);
    const auto decoded = decodeAirportInventoryRow(rowBytes);
    assert(decoded);
    auto decodedIdent = decoded->ident;
    auto decodedRegion = decoded->region;
    assert(normalizeIdent(decodedIdent, 1, 8) && decodedIdent == "ZBAA");
    assert(normalizeIdent(decodedRegion, 0, 2) && decodedRegion == "ZB");
    assert(decoded->latitude == lat && decoded->longitude == lon && decoded->altitude == alt);
    std::vector<std::byte> shortRow(rowBytes.begin(), rowBytes.begin() + 35);
    assert(!decodeAirportInventoryRow(shortRow));
    std::vector<std::byte> alignedRow(40, std::byte{0xAA});
    std::memcpy(alignedRow.data(), "ZBAA     ", 9);
    std::memcpy(alignedRow.data() + 9, "ZB ", 3);
    std::memcpy(alignedRow.data() + 16, &lat, sizeof lat);
    std::memcpy(alignedRow.data() + 24, &lon, sizeof lon);
    std::memcpy(alignedRow.data() + 32, &alt, sizeof alt);
    const auto alignedDecoded = decodeAirportInventoryRow(alignedRow, 16);
    assert(alignedDecoded);
    auto alignedIdent = alignedDecoded->ident;
    auto alignedRegion = alignedDecoded->region;
    assert(normalizeIdent(alignedIdent, 1, 8) && alignedIdent == "ZBAA");
    assert(normalizeIdent(alignedRegion, 0, 2) && alignedRegion == "ZB");
    assert(alignedDecoded->latitude == lat && alignedDecoded->longitude == lon &&
           alignedDecoded->altitude == alt);
    // PC-01 real packet geometry: declared count=1139, payload=41040.
    // Only the sizes are taken from the live diagnostic. The row bytes below
    // are synthetic test data, including the proposed all-zero spare slot.
    constexpr std::uint32_t observedRows = 1139;
    constexpr std::size_t packedStride = 36;
    std::vector<std::byte> observedShape((observedRows + 1) * packedStride);
    for (std::uint32_t i = 0; i < observedRows; ++i) {
        std::copy_n(rowBytes.begin(), packedStride,
                    observedShape.begin() + static_cast<std::size_t>(i) * packedStride);
    }
    assert(observedShape.size() == 41040);
    const auto spare = detectAirportInventoryLayout(observedRows, observedShape);
    assert(spare.packedExtraSlotShape && spare.layout && spare.layout->zeroedSpareSlot);
    assert(spare.packedDeclaredUsableRows == observedRows && spare.extraSlotAllZero &&
           !spare.extraSlotLooksLikeAirport);
    assert(spare.layout->geometry.leading == 0 && spare.layout->geometry.stride == 36 &&
           spare.layout->doubleOffset == 12);
    InventoryProgress spareProgress;
    for (std::uint32_t packet = 0; packet < 74; ++packet) {
        assert(spareProgress.packetWithZeroedSpareSlot(packet, 74, observedRows, observedShape));
        for (std::uint32_t i = 0; i < observedRows; ++i) spareProgress.row(true);
    }
    assert(spareProgress.complete() && spareProgress.received() == 74 &&
           spareProgress.zeroedSpareSlots() == 74 &&
           spareProgress.reportedRows() == std::uint64_t{74} * observedRows &&
           spareProgress.validRows() == spareProgress.reportedRows());
    // Do not silently truncate a plausible extra airport or arbitrary bytes.
    auto extraAirport = observedShape;
    std::copy_n(rowBytes.begin(), packedStride, extraAirport.end() - packedStride);
    const auto undeclared = detectAirportInventoryLayout(observedRows, extraAirport);
    assert(undeclared.packedExtraSlotShape && !undeclared.layout &&
           undeclared.packedDeclaredUsableRows == observedRows && undeclared.extraSlotLooksLikeAirport);
    auto unknownTail = observedShape;
    unknownTail.back() = std::byte{0xAA};
    const auto unknown = detectAirportInventoryLayout(observedRows, unknownTail);
    assert(unknown.packedExtraSlotShape && !unknown.layout && !unknown.extraSlotAllZero);
    InventoryProgress stray;
    assert(!stray.packetWithZeroedSpareSlot(0, 1, observedRows, extraAirport));
    assert(!stray.packetWithZeroedSpareSlot(0, 1, observedRows, unknownTail));
    assert(!stray.packetWithZeroedSpareSlot(0, 1, observedRows, std::span(observedShape).first(41039)));
    assert(stray.rejectedPackets() == 3 && !stray.complete() && stray.zeroedSpareSlots() == 0);
    auto invalidDeclared = observedShape;
    invalidDeclared[0] = std::byte{};
    const auto invalidLayout = detectAirportInventoryLayout(observedRows, invalidDeclared);
    assert(invalidLayout.packedExtraSlotShape && !invalidLayout.layout &&
           invalidLayout.packedDeclaredUsableRows == observedRows - 1);
    // Standard exact packed/aligned and padded arrays remain supported.
    auto exact = std::span(observedShape).first(observedRows * packedStride);
    const auto exactLayout = detectAirportInventoryLayout(observedRows, exact);
    assert(exactLayout.layout && !exactLayout.layout->zeroedSpareSlot &&
           exactLayout.layout->geometry.stride == packedStride);
    // Synthetic coordinates chosen so a shifted double field is invalid;
    // undocumented 40/41-byte layouts that are ambiguous must fail closed.
    const double lat2 = 45.678912345, lon2 = 115.78912345, alt2 = 36.789123;
    auto unambiguous40 = alignedRow;
    std::memcpy(unambiguous40.data() + 16, &lat2, sizeof lat2);
    std::memcpy(unambiguous40.data() + 24, &lon2, sizeof lon2);
    std::memcpy(unambiguous40.data() + 32, &alt2, sizeof alt2);
    auto unambiguous41 = rowBytes;
    std::memcpy(unambiguous41.data() + 12, &lat2, sizeof lat2);
    std::memcpy(unambiguous41.data() + 20, &lon2, sizeof lon2);
    std::memcpy(unambiguous41.data() + 28, &alt2, sizeof alt2);
    std::vector<std::byte> exact40, exact41, ambiguous40;
    for (int i = 0; i < 20; ++i) {
        exact40.insert(exact40.end(), unambiguous40.begin(), unambiguous40.end());
        exact41.insert(exact41.end(), unambiguous41.begin(), unambiguous41.end());
        ambiguous40.insert(ambiguous40.end(), alignedRow.begin(), alignedRow.end());
    }
    const auto alignedLayout = detectAirportInventoryLayout(20, exact40);
    assert(alignedLayout.layout && !alignedLayout.layout->zeroedSpareSlot &&
           alignedLayout.layout->geometry.stride == 40 && alignedLayout.layout->doubleOffset == 16);
    const auto paddedLayout = detectAirportInventoryLayout(20, exact41);
    assert(paddedLayout.layout && !paddedLayout.layout->zeroedSpareSlot &&
           paddedLayout.layout->geometry.stride == 41 && paddedLayout.layout->doubleOffset == 12);
    const auto ambiguous = detectAirportInventoryLayout(20, ambiguous40);
    assert(!ambiguous.layout && ambiguous.ambiguousLayout);
    std::string id = "abc123de ";
    assert(normalizeIdent(id, 1, 8) && id == "ABC123DE");
    id = "a";
    assert(normalizeIdent(id, 1, 8) && id == "A");
    id = "abcdeF012";
    assert(!normalizeIdent(id, 1, 8));
    id = "abc-";
    assert(!normalizeIdent(id, 1, 8));
    id.clear();
    assert(normalizeIdent(id, 0, 2) && !normalizeIdent(id, 1, 8));
    assert(valid({90, -180}) && !valid({90.001, 0}) &&
           !valid({0, std::numeric_limits<double>::quiet_NaN()}));
    std::vector<FacilityBatchRequest> batch;
    assert(parseFacilityManifest("ZBAA|CN\r\nZGGG|\nZSPD|CN\n", batch));
    assert(batch.size() == 3);
    assert(batch[0].icao == "ZBAA" && batch[0].region == "CN");
    assert(batch[1].icao == "ZGGG" && batch[1].region.empty());
    assert(batch[2].icao == "ZSPD" && batch[2].region == "CN");
    assert(parseFacilityManifest("ZAAA|CN\nZAAA|US\n", batch) && batch.size() == 2);
    assert(!parseFacilityManifest("ZAAA|CN\nZAAA|CN\n", batch));
    assert(!parseFacilityManifest("ZA|CN\n", batch));
    assert(!parseFacilityManifest("ZAAA|TOO\n", batch));
    assert(!parseFacilityManifest("ZAAA\n", batch));
    assert(!parseFacilityManifest("ZAAA|CN|EXTRA\n", batch));
    assert(!parseFacilityManifest("\n\r\n", batch));
    std::cout << "SDK airport inventory and batch manifest validation: all assertions passed (offline only).\n";
}
