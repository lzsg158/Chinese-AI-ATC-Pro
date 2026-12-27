using System.Security.Cryptography;
using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

public sealed partial class RadioWriteCoordinatorV2Tests
{
    private const string Original = "project-authored-fictional";

    private static CenterChannelV2 CenterChannel(string id) =>
        new(id, "F-" + id, Original, true, new FrequencyAssignment
        {
            RadioUnit = RadioUnit.COM1, SpacingKHz = 25m,
            FrequencyMHz = id switch { "A" => 121.775m, "B" => 118.275m, _ => 119.275m }
        });

    private static CenterBoundaryV2 Crossing(ActiveRouteSnapshot plan, int index) =>
        new(plan.Stamp, index, plan.Plan.Legs[index].ToFixId, "F1",
            CenterChannel(plan.Assignments[index].PositionId), CenterChannel(plan.Assignments[index + 1].PositionId));

    private static (RoutePlan Plan, ReviewedRouteCatalog? Catalog) CenterPlan(
        string owners, bool reverse = false, bool omitLast = false)
    {
        var ids = owners.Select(c => c.ToString()).ToArray();
        var legs = ids.Select((_, i) => new RouteLeg("X" + i, "X" + (i + 1))).ToArray();
        var plan = new RoutePlan("START", "END", "NAV", legs)
            { DeparturePositionId = "DEP", ApproachPositionId = "APP" };
        var assignments = ids.Select((id, i) => new RouteAssignment(i, id, "F-" + id))
            .Take(ids.Length - (omitLast ? 1 : 0)).ToArray();
        var edges = new List<RouteEdge> { new("DEP", ids[0]), new(ids[^1], "APP") };
        for (var i = 1; i < ids.Length; i++)
            if (ids[i - 1] != ids[i])
                edges.Add(reverse ? new(ids[i], ids[i - 1]) : new(ids[i - 1], ids[i]));
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = 1, coverageVersion = "C1", frequencyVersion = "F1",
            definitions = new[] { new RouteCoverageDefinition(RouteCoverageValidator.GetRouteKey(plan),
                "C1", "F1", assignments) },
            frequencies = ids.Distinct().Select(id => new RouteFrequency("F-" + id, id, Original)),
            edges = edges.Distinct()
        }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return (plan, ReviewedRouteCatalog.Load(bytes, Convert.ToHexString(SHA256.HashData(bytes)), out _));
    }

    private RadioHandoffSessionV2 CenterSession()
    {
        var s = new RadioHandoffSessionV2(coordinator, AtcStation.Center, "A",
            new AircraftSnapshot { Callsign = "CCA1234" });
        var phase = FlightPhase.Unknown;
        foreach (var next in new[] { FlightPhase.Parked, FlightPhase.Taxi, FlightPhase.Takeoff,
            FlightPhase.Climb, FlightPhase.Cruise })
        {
            Assert.IsTrue(s.Transition(phase, next));
            phase = next;
        }
        return s;
    }

    private static ActiveRouteSnapshot ActivateCenters(RadioHandoffSessionV2 s, string owners)
    {
        var (plan, catalog) = CenterPlan(owners);
        var decision = s.CenterRoutes.Activate(plan, catalog);
        Assert.IsTrue(decision.Accepted, string.Join(", ", decision.Diagnostics));
        return decision.Active!;
    }

    private static HandoffOperationContext BeginCrossing(RadioHandoffSessionV2 s,
        ActiveRouteSnapshot plan, int index, long baseline)
    {
        var route = s.SetCenterBoundary(Crossing(plan, index));
        Assert.IsNotNull(route);
        var request = s.Begin(route, 7, 9, baseline, route.TargetMHz);
        Assert.IsNotNull(request);
        Assert.AreEqual(plan.Stamp.ToString("N"), request.PlanVersion);
        Assert.AreEqual(plan.RouteKey, request.RouteKey);
        Assert.AreEqual(index, request.LegIndex!.Value);
        Assert.AreEqual("C1", request.CoverageVersion);
        Assert.AreEqual("F1", request.FrequencyPlanVersion);
        Assert.IsNotNull(request.DirectedHandoffLinkId);
        return request;
    }

    [TestMethod]
    public async Task Center_ConsecutiveCrossingsKeepRoleAndChangeExactPositionOnce()
    {
        var s = CenterSession();
        var active = ActivateCenters(s, "ABC");
        var first = BeginCrossing(s, active, 0, 100);
        Assert.IsTrue(await SessionSwap(s, first, () => Assert.AreEqual("A", s.PositionId)));
        Assert.AreEqual("B", s.PositionId);
        Assert.AreEqual("B", s.TakeNotice()!.PositionId);
        Assert.IsNull(s.TakeNotice());
        var second = BeginCrossing(s, active, 1, 105);
        Assert.AreNotEqual(first.HandoffId, second.HandoffId);
        Assert.AreNotEqual(first.DirectedHandoffLinkId, second.DirectedHandoffLinkId);
        Assert.IsTrue(await SessionSwap(s, second, () =>
        {
            Assert.IsFalse(s.TryComplete(Proof(first, "swap-" + first.HandoffId), Read(first)));
            Assert.AreEqual("B", s.PositionId);
            Assert.IsNull(s.TakeNotice());
        }));
        Assert.AreEqual(AtcStation.Center, s.ActiveStation);
        Assert.AreEqual("C", s.PositionId);
        Assert.AreEqual(second.HandoffId, s.TakeNotice()!.HandoffId);
        Assert.IsNull(s.TakeNotice());
        Assert.AreEqual(2, adapter.Calls);
    }

    [TestMethod]
    public async Task Center_CannotSkipOrReplayRepeatedOwner()
    {
        var s = CenterSession();
        var active = ActivateCenters(s, "ABAC");
        Assert.IsNull(s.SetCenterBoundary(Crossing(active, 2)));
        Assert.IsTrue(await SessionSwap(s, BeginCrossing(s, active, 0, 100), () => { }));
        Assert.IsTrue(await SessionSwap(s, BeginCrossing(s, active, 1, 105), () => { }));
        Assert.AreEqual("A", s.PositionId);
        Assert.IsNull(s.SetCenterBoundary(Crossing(active, 0)));
        Assert.IsTrue(s.CenterRoutes.CancelReroutes(active.Stamp));
        var renewed = s.CenterRoutes.Active!;
        Assert.IsNull(s.SetCenterBoundary(Crossing(renewed, 0)));
        Assert.IsNotNull(s.SetCenterBoundary(Crossing(renewed, 2)));
    }

    [TestMethod]
    public async Task Center_RerouteCannotSkipOrRewindAtRepeatedPosition()
    {
        var s = CenterSession();
        var active = ActivateCenters(s, "ABAC");
        var same = CenterPlan("ABAC");
        RouteReleaseDecision At(int i) => s.CenterRoutes.Reroute(active.Stamp, i, "X" + i,
            "A", same.Plan, same.Catalog);

        Assert.IsFalse(At(2).Accepted);
        Assert.AreSame(active, s.CenterRoutes.Active);
        Assert.IsTrue(await SessionSwap(s, BeginCrossing(s, active, 0, 100), () => { }));
        Assert.IsTrue(await SessionSwap(s, BeginCrossing(s, active, 1, 105), () => { }));
        var stale = At(0);
        Assert.IsFalse(stale.Accepted);
        Assert.AreSame(active, stale.Active);
        StringAssert.StartsWith(stale.Diagnostics.Single(), "STALE_CENTER_LEG");
        var accepted = At(2);
        Assert.IsTrue(accepted.Accepted);
        Assert.IsNull(s.SetCenterBoundary(Crossing(accepted.Active!, 0)));
        Assert.IsNotNull(s.SetCenterBoundary(Crossing(accepted.Active!, 2)));
    }

    [TestMethod]
    public void Center_SameOwnerNeedsNoSwapAndApproachCannotCross()
    {
        var s = CenterSession();
        var plan = ActivateCenters(s, "AAB");
        Assert.IsNull(s.SetCenterBoundary(Crossing(plan, 0)));
        Assert.IsTrue(s.Transition(FlightPhase.Cruise, FlightPhase.Descent));
        var c = BeginCrossing(s, plan, 1, 100);
        Assert.AreEqual(FlightPhase.Descent, c.FlightPhase);
        Assert.IsTrue(s.Transition(FlightPhase.Descent, FlightPhase.Approach));
        Assert.IsNull(s.SetCenterBoundary(Crossing(plan, 1)));
        Assert.AreEqual(0, adapter.Calls);
    }

    [TestMethod]
    public void Center_ApprovalAndLegacyRoleAloneCannotBypassCoverage()
    {
        var s = CenterSession();
        var reverse = CenterPlan("ABC", reverse: true);
        Assert.IsNull(reverse.Catalog);
        Assert.IsFalse(s.CenterRoutes.Activate(reverse.Plan, reverse.Catalog).Accepted);
        var gap = CenterPlan("ABC", omitLast: true);
        Assert.IsNotNull(gap.Catalog);
        Assert.IsFalse(s.CenterRoutes.Activate(gap.Plan, gap.Catalog).Accepted);
        var active = ActivateCenters(s, "ABC");
        var route = s.SetCenterBoundary(Crossing(active, 0))!;
        s.SetRoute(route);
        Assert.IsNull(s.Begin(route, 7, 9, 100, route.TargetMHz));
        var legacy = new AtcSession();
        legacy.SetActiveStation(AtcStation.Center);
        Assert.AreEqual(ControllerHandoffStatus.AlreadyActive,
            legacy.TryBeginControllerHandoff(AtcStation.Center, CenterChannel("B").Channel).Status);
        Assert.AreEqual(0, adapter.Calls);
    }

    [TestMethod]
    public void Center_RejectsWrongAnchorPositionVersionAndChannelBeforeDispatch()
    {
        var s = CenterSession();
        var plan = ActivateCenters(s, "ABC");
        var b = Crossing(plan, 0);
        foreach (var invalid in new[]
        {
            b with { ActivationStamp = Guid.NewGuid() }, b with { SourceLegIndex = -1 },
            b with { SourceLegIndex = int.MaxValue }, b with { ConfirmedFixId = "X2" },
            b with { FrequencyVersion = "OLD" }, b with { Source = CenterChannel("C") },
            b with { Target = CenterChannel("C") }, b with { Target = b.Source },
            b with { Target = b.Target with { FrequencyId = "F-A" } },
            b with { Target = b.Target with { Origin = "msfs" } },
            b with { Source = b.Source with { PositionEnabled = false } },
            b with { Target = b.Target with { Channel = b.Source.Channel } },
            b with { Target = b.Target with { Channel = b.Target.Channel with { Enabled = false } } },
            b with { Target = b.Target with { Channel = b.Target.Channel with { RadioUnit = RadioUnit.COM2 } } }
        }) Assert.IsNull(s.SetCenterBoundary(invalid));
        var route = s.SetCenterBoundary(b)!;
        Assert.IsNull(s.Begin(route with { TargetMHz = 119.275m }, 7, 9, 100, route.TargetMHz));
        Assert.IsNull(s.Begin(route with { CoverageVersion = "OTHER" }, 7, 9, 100, route.TargetMHz));
        Assert.AreEqual(0, adapter.Calls);
    }

    [TestMethod]
    public async Task Center_ReactivationOfSamePlanRevokesInFlightRequest()
    {
        var s = CenterSession();
        var plan = ActivateCenters(s, "ABC");
        var c = BeginCrossing(s, plan, 0, 100);
        Assert.IsFalse(await SessionSwap(s, c, () =>
        {
            var same = CenterPlan("ABC");
            Assert.IsTrue(s.CenterRoutes.Reroute(plan.Stamp, 0, "X0", "A", same.Plan, same.Catalog).Accepted);
            Assert.IsNull(s.SetCenterBoundary(Crossing(plan, 0)));
        }));
        Assert.AreEqual("A", s.PositionId);
        Assert.IsNull(s.TakeNotice());
        Assert.IsNotNull(s.SetCenterBoundary(Crossing(s.CenterRoutes.Active!, 0)));
    }

    [TestMethod]
    public async Task Center_ReadbackOrWithdrawnAuthorityCannotChangePosition()
    {
        var s = CenterSession();
        var plan = ActivateCenters(s, "ABC");
        var c = BeginCrossing(s, plan, 0, 100);
        Assert.IsFalse(await SessionSwap(s, c, () => s.SetCenterBoundary(null)));
        var route = s.SetCenterBoundary(Crossing(plan, 0))!;
        s.RequireReadback(new ReadbackInstruction { Callsign = "CCA1234", Runway = "36" });
        Assert.IsNull(s.Begin(route, 7, 9, 105, route.TargetMHz));
        Assert.IsNull(s.TakeNotice());
        Assert.AreEqual("A", s.PositionId);
    }
}
