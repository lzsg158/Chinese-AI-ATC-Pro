using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class PortedAtcMonitorTests
{
    private static readonly DateTimeOffset T0 = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static AtcMonitorTelemetry Airborne(double altitude = 5000, double speed = 200, double heading = 90, double vs = 0) =>
        new()
        {
            IsOnGround = false,
            AltitudeFeet = altitude,
            IndicatedAirspeedKnots = speed,
            HeadingDegrees = heading,
            VerticalSpeedFpm = vs
        };

    [TestMethod]
    public void UpdateInstruction_ParsesAltitudeHeadingSpeedFrequencyAndHoldShort()
    {
        var monitor = new AtcInstructionMonitor();

        monitor.UpdateInstruction("Maintain 7000, fly heading 270, reduce speed to 220, contact center 125.100, hold short runway 18L", T0);

        Assert.AreEqual(7000d, monitor.Instructions.AltitudeFeet);
        Assert.AreEqual(270d, monitor.Instructions.HeadingDegrees);
        Assert.AreEqual(220d, monitor.Instructions.SpeedKnots);
        Assert.AreEqual(125.100d, monitor.Instructions.HandoffFrequencyMHz);
        Assert.AreEqual("18L", monitor.Instructions.HoldShortRunway);
        Assert.IsFalse(monitor.Instructions.TakeoffCleared);
        Assert.AreEqual(7000d, AtcInstructionMonitor.ParseAltitude("climb and maintain flight level 70"));
        Assert.AreEqual(29000d, AtcInstructionMonitor.ParseAltitude("climb flight level 290"));
    }

    [TestMethod]
    public void ParseTaxiRoute_ExtractsNamedTaxiways()
    {
        var route = AtcInstructionMonitor.ParseTaxiRoute("Taxi to runway 18L via A B12");

        CollectionAssert.AreEqual(new[] { "A", "B12" }, route.ToArray());
        Assert.AreEqual(0, AtcInstructionMonitor.ParseTaxiRoute("Hold position").Count);
    }

    [TestMethod]
    public void AltitudeDeviation_TriggersWhenAwayFromAssigned()
    {
        var monitor = new AtcInstructionMonitor();
        monitor.UpdateInstruction("Maintain 7000", T0);

        var issue = monitor.Evaluate(Airborne(altitude: 8100), "Center", T0.AddSeconds(20));

        Assert.IsNotNull(issue);
        Assert.AreEqual(AtcMonitorIssueTypes.AltitudeDeviation, issue.Type);
    }

    [TestMethod]
    public void HeadingAndSpeedDeviations_UseAssignedValues()
    {
        var headingMonitor = new AtcInstructionMonitor();
        headingMonitor.UpdateInstruction("Fly heading 090", T0);
        var headingIssue = headingMonitor.Evaluate(Airborne(heading: 150), "Approach", T0.AddSeconds(20));
        Assert.IsNotNull(headingIssue);
        Assert.AreEqual(AtcMonitorIssueTypes.HeadingDeviation, headingIssue.Type);

        var speedMonitor = new AtcInstructionMonitor();
        speedMonitor.UpdateInstruction("Maintain speed 220", T0);
        var speedIssue = speedMonitor.Evaluate(Airborne(speed: 280), "Approach", T0.AddSeconds(20));
        Assert.IsNotNull(speedIssue);
        Assert.AreEqual(AtcMonitorIssueTypes.SpeedDeviation, speedIssue.Type);
    }

    [TestMethod]
    public void Below10000Speed_TriggersOutsideCenter()
    {
        var monitor = new AtcInstructionMonitor();

        var issue = monitor.Evaluate(Airborne(altitude: 5000, speed: 300), "Tower", T0.AddSeconds(20));

        Assert.IsNotNull(issue);
        Assert.AreEqual(AtcMonitorIssueTypes.Below10000Speed, issue.Type);
        Assert.IsNull(monitor.Evaluate(Airborne(altitude: 12000, speed: 300), "Tower", T0.AddSeconds(60)));
    }

    [TestMethod]
    public void HandoffNotCompleted_TriggersOnWrongFrequency()
    {
        var monitor = new AtcInstructionMonitor();
        monitor.UpdateInstruction("Contact departure 125.100", T0);
        var aircraft = Airborne() with { Com1FrequencyMHz = 121.900 };

        var issue = monitor.Evaluate(aircraft, "Ground", T0.AddSeconds(60));

        Assert.IsNotNull(issue);
        Assert.AreEqual(AtcMonitorIssueTypes.HandoffNotCompleted, issue.Type);
    }

    [TestMethod]
    public void HoldShortViolation_And_LandingClearanceMissing()
    {
        var groundMonitor = new AtcInstructionMonitor();
        groundMonitor.UpdateInstruction("Hold short runway 18L", T0);
        var taxi = new AtcMonitorTelemetry { IsOnGround = true, IndicatedAirspeedKnots = 40, AltitudeFeet = 20 };
        var holdIssue = groundMonitor.Evaluate(taxi, "Ground", T0.AddSeconds(20));
        Assert.IsNotNull(holdIssue);
        Assert.AreEqual(AtcMonitorIssueTypes.HoldShortPossibleViolation, holdIssue.Type);

        var towerMonitor = new AtcInstructionMonitor();
        var final = Airborne(altitude: 600, speed: 140, vs: -200);
        var landingIssue = towerMonitor.Evaluate(final, "Tower", T0.AddSeconds(20));
        Assert.IsNotNull(landingIssue);
        Assert.AreEqual(AtcMonitorIssueTypes.LandingClearanceMissing, landingIssue.Type);
    }

    [TestMethod]
    public void RadarContactInitial_FiresOnce()
    {
        var monitor = new AtcInstructionMonitor();
        monitor.UpdateInstruction("Contact approach 119.600", T0);
        var aircraft = Airborne(altitude: 5000, speed: 200) with { Com1FrequencyMHz = 119.600 };

        var first = monitor.Evaluate(aircraft, "Approach", T0.AddSeconds(60));
        var second = monitor.Evaluate(aircraft, "Approach", T0.AddSeconds(180));

        Assert.IsNotNull(first);
        Assert.AreEqual(AtcMonitorIssueTypes.RadarContactInitial, first.Type);
        Assert.IsNull(second);
    }

    [TestMethod]
    public void TrafficProximityConflict_DetectsNearbyTraffic()
    {
        var monitor = new AtcInstructionMonitor();
        var aircraft = Airborne(altitude: 5000) with { Latitude = 40.0, Longitude = 116.0 };
        var traffic = new[]
        {
            new AtcTrafficTarget
            {
                Callsign = "CES1234", Latitude = 40.01, Longitude = 116.0, AltitudeFeet = 5500
            }
        };

        var issue = monitor.Evaluate(aircraft, "Approach", T0.AddSeconds(20), isVfr: false, traffic: traffic);

        Assert.IsNotNull(issue);
        Assert.AreEqual(AtcMonitorIssueTypes.TrafficProximityConflict, issue.Type);
    }

    [TestMethod]
    public void Cooldown_PreventsImmediateRepeat()
    {
        var monitor = new AtcInstructionMonitor();
        monitor.UpdateInstruction("Maintain 7000", T0);

        var first = monitor.Evaluate(Airborne(altitude: 8100), "Center", T0.AddSeconds(20));
        var second = monitor.Evaluate(Airborne(altitude: 8100), "Center", T0.AddSeconds(40));

        Assert.IsNotNull(first);
        Assert.IsNull(second);
    }
}
