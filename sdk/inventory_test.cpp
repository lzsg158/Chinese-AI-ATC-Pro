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
