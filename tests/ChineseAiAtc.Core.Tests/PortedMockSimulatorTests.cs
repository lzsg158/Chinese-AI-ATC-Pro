using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class PortedMockSimulatorTests
{
    private static MockSimulatorFeed NewFeed(DateTimeOffset? start = null) =>
        new("CCA1234", 40.0, 116.0, 121.800m, start ?? new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero));

    [TestMethod]
    public void Initial_AtStand_IsColdAndParked()
    {
        var feed = NewFeed();
        var snapshot = feed.ToSnapshot();

        Assert.AreEqual(MockFlightStage.AtStand, feed.Stage);
        Assert.IsTrue(feed.State.IsOnGround);
        Assert.AreEqual(0, feed.State.GroundSpeedKnots);
        Assert.IsTrue(feed.State.ParkingBrakeSet);
        Assert.IsFalse(feed.State.EnginesRunning);
        Assert.AreEqual(20d, feed.State.AltitudeFeet);
        Assert.AreEqual("CCA1234", snapshot.Callsign);
        Assert.AreEqual(feed.State.Latitude, snapshot.Latitude);
        Assert.AreEqual(feed.State.GroundSpeedKnots, snapshot.IndicatedAirspeedKnots);
    }

    [TestMethod]
    public void AdvanceStage_FollowsScriptedOrder_AndStopsAtParked()
    {
        var feed = NewFeed();

        var seen = new List<MockFlightStage> { feed.Stage };
        for (int i = 0; i < 13; i++)
        {
            feed.AdvanceStage();
            seen.Add(feed.Stage);
        }

        CollectionAssert.AreEqual(
            new[]
            {
                MockFlightStage.AtStand, MockFlightStage.PushedBack, MockFlightStage.Taxiing,
                MockFlightStage.HoldingShort, MockFlightStage.LiningUp, MockFlightStage.TakeoffRoll,
                MockFlightStage.Climbing, MockFlightStage.Cruise, MockFlightStage.Descending,
                MockFlightStage.OnApproach, MockFlightStage.ShortFinal, MockFlightStage.Landed,
                MockFlightStage.TaxiingIn, MockFlightStage.Parked
            },
            seen);

        feed.AdvanceStage();
        Assert.AreEqual(MockFlightStage.Parked, feed.Stage);
        Assert.IsTrue(feed.State.ParkingBrakeSet);
        Assert.IsFalse(feed.State.EnginesRunning);
    }

    [TestMethod]
    public void Taxiing_MovesTowardHoldingPoint()
    {
        var feed = NewFeed();
        feed.SetStage(MockFlightStage.Taxiing);
        double startDistance = DistanceToTarget(feed.State);

        feed.Step(TimeSpan.FromSeconds(10));

        Assert.IsTrue(DistanceToTarget(feed.State) < startDistance || feed.State.TargetLatitude is null);
        Assert.IsTrue(feed.State.Latitude > 40.0);
        Assert.AreEqual(15d, feed.State.GroundSpeedKnots);
    }

    [TestMethod]
    public void TakeoffRoll_RotatesToClimbing()
    {
        var feed = NewFeed();
        feed.SetStage(MockFlightStage.TakeoffRoll);

        for (int i = 0; i < 10 && feed.Stage == MockFlightStage.TakeoffRoll; i++)
            feed.Step(TimeSpan.FromSeconds(0.5));

        Assert.AreEqual(MockFlightStage.Climbing, feed.Stage);
        Assert.IsFalse(feed.State.IsOnGround);
        Assert.IsTrue(feed.State.AltitudeFeet >= 1200);
        Assert.AreEqual(0.85 * feed.State.GroundSpeedKnots, feed.ToSnapshot().IndicatedAirspeedKnots!.Value, 0.001);
    }

    [TestMethod]
    public void ShortFinal_TouchesDown_ToLanded()
    {
        var feed = NewFeed();
        feed.SetStage(MockFlightStage.ShortFinal);

        for (int i = 0; i < 20 && feed.Stage == MockFlightStage.ShortFinal; i++)
            feed.Step(TimeSpan.FromSeconds(10));

        Assert.AreEqual(MockFlightStage.Landed, feed.Stage);
        Assert.IsTrue(feed.State.IsOnGround);
        Assert.AreEqual(20d, feed.State.AltitudeFeet);
    }

    [TestMethod]
    public void TriggerRunwayIncursion_And_GoAround_ChangePhysicalStateOnly()
    {
        var feed = NewFeed();

        feed.TriggerRunwayIncursion(40.5, 116.1);
        Assert.AreEqual(MockFlightStage.Taxiing, feed.Stage);
        Assert.IsTrue(feed.State.IsOnGround);
        Assert.AreEqual(12d, feed.State.GroundSpeedKnots);
        Assert.AreEqual(40.5, feed.State.Latitude);
        Assert.AreEqual(116.1, feed.State.Longitude);

        feed.TriggerGoAround();
        Assert.AreEqual(MockFlightStage.Climbing, feed.Stage);
        Assert.IsFalse(feed.State.IsOnGround);
        Assert.AreEqual(1800d, feed.State.VerticalSpeedFpm);
        Assert.IsTrue(feed.State.AltitudeFeet >= 800);
    }

    [TestMethod]
    public void Controls_SetParkedAndRadioAndTimestamp()
    {
        var start = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var feed = NewFeed(start);

        feed.Step(TimeSpan.FromSeconds(2));
        Assert.AreEqual(start.AddSeconds(2), feed.Timestamp);

        feed.SetParked(parkingBrakeSet: true, enginesRunning: false);
        Assert.IsTrue(feed.State.ParkingBrakeSet);
        Assert.IsFalse(feed.State.EnginesRunning);

        feed.SetCom1Active(124.075m);
        Assert.AreEqual(124.075m, feed.State.Com1ActiveMHz);
    }

    [TestMethod]
    public void Reset_ReturnsToInitialStandState()
    {
        var feed = NewFeed();
        feed.SetStage(MockFlightStage.Cruise);
        feed.SetCom1Active(126.125m);

        feed.Reset();

        Assert.AreEqual(MockFlightStage.AtStand, feed.Stage);
        Assert.AreEqual(20d, feed.State.AltitudeFeet);
        Assert.AreEqual(121.800m, feed.State.Com1ActiveMHz);
        Assert.IsTrue(feed.State.ParkingBrakeSet);
    }

    private static double DistanceToTarget(MockSimulatorState state)
    {
        if (state.TargetLatitude is not double targetLat || state.TargetLongitude is not double targetLon)
            return 0;

        double dLat = (targetLat - state.Latitude) * 60;
        double dLon = (targetLon - state.Longitude) * 60 * Math.Cos(state.Latitude * Math.PI / 180);
        return Math.Sqrt(dLat * dLat + dLon * dLon);
    }
}
