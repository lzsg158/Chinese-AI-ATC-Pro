using System.Text.Json.Nodes;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Session = ChineseAiAtc.Core.Tests.LiveAirportFacilityReceiverTests.Session;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AirportStandClassifierTests
{
    private static readonly AirportStandKey A = new("CN-APT-0001", 12, 0, 701);
    private static readonly AirportStandKey B = new("CN-APT-0001", 13, 0, 702);

    private static void Publish(Session s, int pointsIndex = 1, int neighbourName = 13,
        int neighbourNumber = 702, int jetwaySuffix = 0, int gen = 1)
    {
        foreach (string line in s.Batch(gen, 0x20000000u + (uint)gen))
        {
            var node = JsonNode.Parse(line)!.AsObject();
            switch (node["kind"]?.GetValue<string>())
            {
                case "parking":
                    bool first = node["index"]!.GetValue<int>() == 0;
                    node["name"] = first ? 12 : neighbourName;
                    node["number"] = first ? 701 : neighbourNumber;
                    break;
                case "jetway":
                    node["parkingGate"] = 12;
                    node["parkingSuffix"] = jetwaySuffix;
                    node["parkingSpot"] = pointsIndex;
                    break;
            }
            s.Line(node.ToJsonString());
        }
        Assert.IsNotNull(s.Current);
    }

    private static ReviewedStandAssignment Remote(Session s, AirportStandKey key) =>
        new(s.Current!, key, s.Evidence.SceneEvidenceSha256, AirportStandKind.Remote);

    [TestMethod]
    public void TaxiPointOneDoesNotSelectParkingRowOneOrParkingNumberOne()
    {
        var s = new Session(stands: 2).Open();
        Publish(s);
        var a = s.Receiver.CurrentStand(s.Evidence, A);
        Assert.AreEqual(AirportStandKind.Jetway, a.Kind);
        Assert.AreEqual(StandIdentificationReason.UniqueJetwayAssignment, a.Reason);
        Assert.IsNull(a.JetwayAttached);
        var b = s.Receiver.CurrentStand(s.Evidence, B);
        Assert.AreEqual(AirportStandKind.Unknown, b.Kind);
        Assert.AreEqual(StandIdentificationReason.NoExplicitAssignment, b.Reason);
        Assert.AreEqual(AirportStandKind.Unknown, s.Receiver.CurrentStand(s.Evidence, A with { Number = 1 }).Kind);
    }

    [TestMethod]
    public void OnlyExactCurrentReviewedStandCanReportRemote()
    {
        var s = new Session(stands: 2).Open();
        Publish(s);
        var record = Remote(s, B);
        Assert.AreEqual(AirportStandKind.Remote, s.Receiver.CurrentStand(s.Evidence, B, record).Kind);
        Assert.IsNull(s.Receiver.CurrentStand(s.Evidence, B, record).JetwayAttached);
        Assert.AreEqual(AirportStandKind.Unknown, s.Receiver.CurrentStand(s.Evidence, A, Remote(s, A)).Kind);
        Assert.AreEqual(AirportStandKind.Unknown, s.Receiver.CurrentStand(s.Evidence, A, record).Kind);
        Assert.AreEqual(AirportStandKind.Unknown,
            s.Receiver.CurrentStand(s.Evidence, B, record with { SceneEvidenceSha256 = new string('C', 64) }).Kind);
        Assert.AreEqual(AirportStandKind.Unknown,
            s.Receiver.CurrentStand(s.Evidence, B with { AirportRecordId = "CN-APT-0002" }).Kind);
        Assert.AreEqual(AirportStandKind.Unknown,
            s.Receiver.CurrentStand(s.Evidence, B, record with { Kind = (AirportStandKind)99 }).Kind);
        s.Telemetry(2, 2);
        Assert.AreEqual(AirportStandKind.Unknown, s.Receiver.CurrentStand(s.Evidence, A).Kind);
        Publish(s, gen: 2);
        Assert.AreEqual(AirportStandKind.Unknown, s.Receiver.CurrentStand(s.Evidence, B, record).Kind);
        Assert.AreEqual(AirportStandKind.Remote, s.Receiver.CurrentStand(s.Evidence, B, Remote(s, B)).Kind);
    }

    [TestMethod]
    public void OutOfRangeStandNumberCannotBeClassified()
    {
        var s = new Session(stands: 2).Open();
        Publish(s, neighbourNumber: 65535);
        var bad = B with { Number = 65535 };
        Assert.AreEqual(StandIdentificationReason.UnsupportedReference,
            s.Receiver.CurrentStand(s.Evidence, bad, Remote(s, bad)).Reason);
    }

    [DataTestMethod]
    [DataRow(701)]
    [DataRow(702)]
    public void DuplicateExactOrSharedNameSuffixCannotBeGuessed(int neighbourNumber)
    {
        var s = new Session(stands: 2).Open();
        Publish(s, neighbourName: 12, neighbourNumber: neighbourNumber);
        Assert.AreEqual(StandIdentificationReason.AmbiguousStand, s.Receiver.CurrentStand(s.Evidence, A).Reason);
    }

    [DataTestMethod]
    [DataRow(-1)]
    [DataRow(2)]
    [DataRow(701)]
    [DataRow(65535)]
    public void InvalidOrUnresolvedTaxiPointIsNotABridgeOrRemote(int reference)
    {
        var s = new Session(stands: 2).Open();
        Publish(s, pointsIndex: reference);
        Assert.AreEqual(StandIdentificationReason.UnsupportedReference, s.Receiver.CurrentStand(s.Evidence, A).Reason);
    }

    [TestMethod]
    public void MissingTaxiDataAndSuffixMismatchAreNotAssignments()
    {
        var s = new Session(taxi: false, stands: 2).Open();
        Publish(s);
        Assert.AreEqual(AirportStandKind.Unknown, s.Receiver.CurrentStand(s.Evidence, A).Kind);
        var other = new Session(stands: 2).Open();
        Publish(other, jetwaySuffix: 12);
        Assert.AreEqual(AirportStandKind.Unknown, other.Receiver.CurrentStand(other.Evidence, A).Kind);
    }

    [TestMethod]
    public void StaleProcessAndWithdrawnSceneCannotProvideStandEvidence()
    {
        var s = new Session(stands: 2).Open();
        Publish(s);
        var record = Remote(s, B);
        var other = new Session(stands: 2).Open();
        Publish(other);
        Assert.AreEqual(AirportStandKind.Unknown, other.Receiver.CurrentStand(other.Evidence, B, record).Kind);
        s.Clock.Ticks = 6000;
        Assert.AreEqual(StandIdentificationReason.NoCurrentFacilities, s.Receiver.CurrentStand(s.Evidence, A).Reason);
        Assert.AreEqual(StandIdentificationReason.NoCurrentFacilities, other.Receiver.CurrentStand(null, A).Reason);
        Assert.IsNull(other.Current);
    }
}
