using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// MOD-09 R05.01/R05.02/R05.09 adversarial offline tests.
[TestClass]
public sealed class AirportMapServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 6, 0, 0, TimeSpan.Zero);
    private readonly AirportMapService _svc = new();

    private static AirportMapFeatureRecord Feature(string id,
        AirportMapLayerKind layer = AirportMapLayerKind.Runways,
        string source = RunwayEvidenceSources.TrustedSimulator,
        bool? reliable = true, long? east = 1000) => new()
        {
            FeatureId = id, Layer = layer, Name = id, AirportRecordId = "CN-APT-0001",
            EastMm = east, NorthMm = 2000, GeometryReliable = reliable,
            Source = source, ObservedAtUtc = Now.AddSeconds(-5)
        };

    private AirportMapViewRequest MapReq(params AirportMapFeatureRecord?[] features) => new()
    {
        AirportRecordId = "CN-APT-0001", EvaluationTimeUtc = Now,
        Features = features, FeatureSetComplete = true, ZoomLevel = 12
    };

    [TestMethod]
    public void MapAssemblesLayersAndLabelsEmptyOnes()
    {
        var r = _svc.BuildMapView(MapReq(Feature("RWY18L"),
            Feature("TWY-A", AirportMapLayerKind.Taxiways)));
        Assert.AreEqual(AirportMapStatus.Accepted, r.Status);
        Assert.AreEqual(4, r.Layers.Count);
        Assert.AreEqual(1, r.Layers.Single(l => l.Layer == AirportMapLayerKind.Runways).Features.Count);
        StringAssert.Contains(
            r.Layers.Single(l => l.Layer == AirportMapLayerKind.Aprons).Note, "无可靠数据");
    }

    [TestMethod]
    public void MapRejectsIncompleteSetBadZoomAndInventedSourceDegrades()
    {
        Assert.AreEqual(AirportMapStatus.Rejected, _svc.BuildMapView(
            MapReq(Feature("A")) with { FeatureSetComplete = null }).Status);
        Assert.AreEqual(AirportMapStatus.Rejected, _svc.BuildMapView(
            MapReq(Feature("A")) with { ZoomLevel = double.NaN }).Status);
        Assert.AreEqual(AirportMapStatus.Rejected, _svc.BuildMapView(
            MapReq(Feature("A")) with { ZoomLevel = 12.5 }).Status);
        var degraded = _svc.BuildMapView(MapReq(Feature("A", source: "x")));
        Assert.AreEqual(AirportMapStatus.Degraded, degraded.Status);
        Assert.AreEqual(0, degraded.Layers.Sum(l => l.Features.Count));
    }

    [TestMethod]
    public void UnreliableGeometryIsCoordinateLessNeverZeroZero()
    {
        var r = _svc.BuildMapView(MapReq(Feature("A", reliable: false)));
        Assert.AreEqual(AirportMapStatus.Degraded, r.Status);
        var f = r.Layers.SelectMany(l => l.Features).Single();
        Assert.IsNull(f.EastMm);
        Assert.IsNull(f.NorthMm);
    }

    private static SceneryObservationRecord Obs(SceneryOrigin origin, string? pkg = null,
        string source = RunwayEvidenceSources.TrustedSimulator) => new()
        {
            AirportRecordId = "CN-APT-0001", Origin = origin, PackageId = pkg,
            Source = source, ObservedAtUtc = Now.AddSeconds(-5)
        };

    private SceneryIdentificationRequest SceneryReq(params SceneryObservationRecord?[] obs) => new()
    {
        AirportRecordId = "CN-APT-0001", EvaluationTimeUtc = Now,
        Observations = obs, ObservationSetComplete = true
    };

    [TestMethod]
    public void SceneryAgreedOriginAcceptedConflictDegradedUnknown()
    {
        var ok = _svc.IdentifyScenery(SceneryReq(
            Obs(SceneryOrigin.ThirdParty, "pkg-a"), Obs(SceneryOrigin.ThirdParty, "pkg-a")));
        Assert.AreEqual(AirportMapStatus.Accepted, ok.Status);
        Assert.AreEqual(SceneryOrigin.ThirdParty, ok.Origin);
        var conflict = _svc.IdentifyScenery(SceneryReq(
            Obs(SceneryOrigin.Default), Obs(SceneryOrigin.ThirdParty, "pkg-a")));
        Assert.AreEqual(AirportMapStatus.Degraded, conflict.Status);
        Assert.AreEqual(SceneryOrigin.Unknown, conflict.Origin);
        var invented = _svc.IdentifyScenery(SceneryReq(
            Obs(SceneryOrigin.Default, source: "x")));
        Assert.AreEqual(SceneryOrigin.Unknown, invented.Origin);
        Assert.AreEqual(AirportMapStatus.Rejected,
            _svc.IdentifyScenery(SceneryReq()).Status);
    }

    private static readonly TaxiNodeId Stand = new(TaxiNodeKind.Stand, 0);
    private static readonly TaxiNodeId A = new(TaxiNodeKind.Point, 0);
    private static readonly TaxiNodeId Hold = new(TaxiNodeKind.Point, 1);
    private static TaxiReviewKey Key(Guid revision) => new(
        new LiveAirportEvidence(Guid.NewGuid(), "CN-APT-0001",
            new string('A', 64), new string('B', 64), "fixture", new string('C', 64)),
        1, 1, revision);
    private static ReviewedTaxiGraph Graph(TaxiReviewKey key) =>
        ReviewedTaxiGraph.Create(key, Now.AddMinutes(-1), Now.AddMinutes(5),
            new TaxiBounds(-10000, 10000, -10000, 10000),
            [new(Stand, TaxiStop.Normal, -1000, 0), new(A, TaxiStop.Normal, 0, 0),
             new(Hold, TaxiStop.HoldShort, 1000, 0)],
            [new(1, Stand, A, 1500, TaxiUse.Aircraft, true, true, true, true),
             new(2, A, Hold, 1500, TaxiUse.Aircraft, true, true, true, true)])!;

    [TestMethod]
    public void RecalculationInvalidatesPreviousAndUnreliableKeepsStale()
    {
        var oldKey = Key(Guid.NewGuid());
        var previous = OfflineTaxiRoutePlanner.Plan(Graph(oldKey), oldKey, Now, Stand, Hold)!;
        var newKey = Key(Guid.NewGuid());
        var ok = _svc.Recalculate(new GeometryRecalculationRequest
        {
            EvaluationTimeUtc = Now, PreviousRoute = previous,
            NewGraph = Graph(newKey), CurrentKey = newKey, NewGeometryReliable = true
        });
        Assert.AreEqual(GeometryRecalculationStatus.Recalculated, ok.Status);
        Assert.IsTrue(ok.PreviousInvalidated);
        var stale = _svc.Recalculate(new GeometryRecalculationRequest
        {
            EvaluationTimeUtc = Now, PreviousRoute = previous,
            NewGraph = Graph(newKey), CurrentKey = newKey, NewGeometryReliable = null
        });
        Assert.AreEqual(GeometryRecalculationStatus.KeptPreviousStale, stale.Status);
        Assert.IsTrue(stale.PreviousInvalidated);
        Assert.AreSame(previous, stale.Route);
    }
}
