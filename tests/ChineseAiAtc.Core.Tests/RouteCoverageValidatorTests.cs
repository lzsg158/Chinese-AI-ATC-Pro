using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// Only synthetic airport, fix, position and frequency keys. No radio or simulator evidence.
[TestClass]
public sealed class RouteCoverageValidatorTests
{
    private const string Coverage = "COV-1";
    private const string Revision = "FREQ-1";
    private const string Original = "project-authored-fictional";

    private static RoutePlan Plan(string via = "N") =>
        new("AP-A", "AP-B", "NAV-1", new RouteLeg[]
        {
            new("AP-A", via + "1"), new(via + "1", via + "2"), new(via + "2", "AP-B")
        });

    private static RouteAssignment[] Slots(string via = "N") =>
        new RouteAssignment[] { new(0, "C-A", "FX-A"), new(1, "C-" + via, "FX-" + via), new(2, "C-B", "FX-B") };

    private static RouteCoverageDefinition Definition(RoutePlan route, params RouteAssignment[] slots) =>
        new(RouteCoverageValidator.GetRouteKey(route), Coverage, Revision, slots);

    private static RouteFrequency[] Frequencies() => new RouteFrequency[]
    {
        new("FX-A", "C-A", Original), new("FX-N", "C-N", Original),
        new("FX-S", "C-S", Original), new("FX-B", "C-B", Original)
    };

    private static RouteEdge[] Edges() => new RouteEdge[]
    {
        new("C-A", "C-N"), new("C-N", "C-B"), new("C-A", "C-S"), new("C-S", "C-B")
    };

    private static RouteCoverageResult Check(RoutePlan plan, RouteCoverageDefinition[] definitions,
        RouteFrequency[]? frequencies = null, RouteEdge[]? edges = null) =>
        RouteCoverageValidator.Validate(plan, Coverage, Revision, definitions,
            frequencies ?? Frequencies(), edges ?? Edges());

    private static void Blocked(RouteCoverageResult result)
    {
        Assert.IsFalse(result.IsReady);
        Assert.AreEqual(0, result.Assignments.Count, "Partial coverage must not be publishable.");
        Assert.IsTrue(result.Diagnostics.Any(message => !string.IsNullOrWhiteSpace(message)));
    }

    [TestMethod]
    public void SameAirportPair_UsesExactOrderedPathRegardlessOfDefinitionOrder()
    {
        var north = Plan();
        var south = Plan("S");
        var routes = new[] { Definition(south, Slots("S")), Definition(north, Slots()) };
        var first = Check(north, routes);
        var second = Check(south, routes);
        Assert.IsTrue(first.IsReady);
        Assert.IsTrue(second.IsReady);
        Assert.AreNotEqual(first.RouteKey, second.RouteKey);
        Assert.AreEqual(RouteCoverageValidator.GetRouteKey(Plan()), first.RouteKey);
        CollectionAssert.AreEqual(Slots(), first.Assignments.ToArray());
        CollectionAssert.AreEqual(Slots("S"), second.Assignments.ToArray());
    }

    [TestMethod]
    public void MissingMiddle_OnlyBlocksAffectedPlan_AndRecheckIsStable()
    {
        var north = Plan();
        var south = Plan("S");
        var slots = Slots();
        var defs = new[] { Definition(north, slots[0], slots[2]), Definition(south, Slots("S")) };
        var failed = Check(north, defs);
        Blocked(failed);
        Assert.IsTrue(failed.Diagnostics.Any(message => message.Contains("leg[1]", StringComparison.Ordinal)));
        CollectionAssert.AreEqual(failed.Diagnostics.ToArray(), Check(Plan(), defs).Diagnostics.ToArray());
        Assert.IsTrue(Check(south, defs).IsReady);
        defs[0] = Definition(north, slots);
        Assert.IsTrue(Check(north, defs).IsReady);
    }

    [TestMethod]
    public void ConflictingOrDuplicateLegs_AreNotResolvedByFirstMatch()
    {
        var plan = Plan();
        var slots = Slots();
        foreach (var duplicate in new[] { slots[1], Slots("S")[1] })
        {
            var conflict = slots.Append(duplicate).ToArray();
            Blocked(Check(plan, new[] { Definition(plan, conflict) }));
            Blocked(Check(plan, new[] { Definition(plan, conflict.Reverse().ToArray()) }));
        }
    }

    [DataTestMethod]
    [DataRow(-1)]
    [DataRow(3)]
    [DataRow(int.MaxValue)]
    public void OutOfRangeIndex_IsNotSilentlyDiscarded(int index)
    {
        var plan = Plan();
        var extra = Slots().Append(new RouteAssignment(index, "C-A", "FX-A")).ToArray();
        Blocked(Check(plan, new[] { Definition(plan, extra) }));
    }

    [TestMethod]
    public void DefinitionMustBeUniqueCurrentAndNonempty()
    {
        var plan = Plan();
        var good = Definition(plan, Slots());
        Blocked(Check(plan, Array.Empty<RouteCoverageDefinition>()));
        Blocked(Check(plan, new[] { Definition(plan) }));
        Blocked(Check(plan, new[] { good, good }));
        Blocked(Check(plan, new[] { good with { CoverageVersion = "COV-0" } }));
        Blocked(Check(plan, new[] { good with { FrequencyVersion = "FREQ-0" } }));
        Blocked(Check(plan, new[] { Definition(Plan("S"), Slots("S")) }));
    }

    [TestMethod]
    public void NavigationRevisionAirportIdentityAndDirectionCannotBorrowCoverage()
    {
        var plan = Plan();
        var defs = new[] { Definition(plan, Slots()) };
        var reversed = new RoutePlan("AP-B", "AP-A", "NAV-1",
            plan.Legs.Reverse().Select(leg => new RouteLeg(leg.ToFixId, leg.FromFixId)).ToArray());
        foreach (var changed in new[]
        {
            plan with { NavigationVersion = "NAV-2" },
            plan with { OriginAirportId = "AP-OTHER" },
            plan with { DestinationAirportId = "AP-OTHER" },
            reversed
        })
        {
            Assert.AreNotEqual(RouteCoverageValidator.GetRouteKey(plan), RouteCoverageValidator.GetRouteKey(changed));
            Blocked(Check(changed, defs));
        }
    }

    [TestMethod]
    public void RepeatedFixAndRepeatedSector_AreNotCollapsedOrDeduplicated()
    {
        var loop = new RoutePlan("AP-A", "AP-B", "NAV-1", new RouteLeg[]
        {
            new("AP-A", "X"), new("X", "Y"), new("Y", "X"), new("X", "AP-B")
        });
        var direct = loop with { Legs = new[] { loop.Legs[0], loop.Legs[3] } };
        var loopSlots = new[] { Slots()[0], Slots()[1],
            new RouteAssignment(2, "C-A", "FX-A"), new RouteAssignment(3, "C-B", "FX-B") };
        var defs = new[] { Definition(loop, loopSlots) };
        var edges = new[] { new RouteEdge("C-A", "C-N"), new RouteEdge("C-N", "C-A"), new RouteEdge("C-A", "C-B") };
        var result = Check(loop, defs, edges: edges);
        Assert.IsTrue(result.IsReady);
        CollectionAssert.AreEqual(loopSlots, result.Assignments.ToArray());
        Assert.AreNotEqual(result.RouteKey, RouteCoverageValidator.GetRouteKey(direct));
        Blocked(Check(direct, defs, edges: edges));
    }

    [TestMethod]
    public void EmptyDisconnectedOrMalformedPlan_NeverPublishes()
    {
        var plan = Plan();
        var defs = new[] { Definition(plan, Slots()) };
        Blocked(Check(plan with { Legs = Array.Empty<RouteLeg>() }, defs));
        Blocked(Check(plan with { Legs = new[] { plan.Legs[0], new RouteLeg("WRONG", "N2"), plan.Legs[2] } }, defs));
        Blocked(Check(plan with { NavigationVersion = " " }, defs));
        Blocked(Check(plan with { Legs = new[] { plan.Legs[0], null!, plan.Legs[2] } }, defs));
    }

    [DataTestMethod]
    [DataRow("external")]
    [DataRow("msfs")]
    [DataRow("project-authored-fictional ")]
    [DataRow("")]
    public void UnapprovedFrequencyOrigin_NeverFallsBack(string origin)
    {
        var plan = Plan();
        var table = Frequencies();
        table[1] = table[1] with { Origin = origin };
        Blocked(Check(plan, new[] { Definition(plan, Slots()) }, table));
    }

    [TestMethod]
    public void MissingDuplicateOrWrongSeatFrequency_BlocksPublication()
    {
        var plan = Plan();
        var defs = new[] { Definition(plan, Slots()) };
        var table = Frequencies();
        Blocked(Check(plan, defs, table.Where(x => x.FrequencyId != "FX-N").ToArray()));
        Blocked(Check(plan, defs, table.Append(table[1]).ToArray()));
        table[1] = table[1] with { PositionId = "C-S" };
        Blocked(Check(plan, defs, table));
    }

    [TestMethod]
    public void ReverseEdgeOrReachableDetour_DoesNotAuthorizeDirectTransfer()
    {
        var plan = Plan();
        var defs = new[] { Definition(plan, Slots()) };
        var edges = Edges().Skip(1).Append(new RouteEdge("C-N", "C-A")).Append(new RouteEdge("C-S", "C-N"));
        Blocked(Check(plan, defs, edges: edges.ToArray()));
    }

    [TestMethod]
    public void UnchangedAdjacentSeat_DoesNotRequireSelfTransfer()
    {
        var plan = Plan();
        var slots = Slots();
        slots[1] = slots[0] with { LegIndex = 1 };
        var result = Check(plan, new[] { Definition(plan, slots) }, edges: new[] { new RouteEdge("C-A", "C-B") });
        Assert.IsTrue(result.IsReady);
        CollectionAssert.AreEqual(slots, result.Assignments.ToArray());
    }

    [TestMethod]
    public void AirportKeysWithSeparators_AreDistinct_AndSlotOrderDoesNotChangeThePlan()
    {
        var first = Plan() with { OriginAirportId = "AB|C", DestinationAirportId = "D" };
        var second = Plan() with { OriginAirportId = "AB", DestinationAirportId = "C|D" };
        Assert.AreNotEqual(RouteCoverageValidator.GetRouteKey(first), RouteCoverageValidator.GetRouteKey(second));
        var defs = new[] { Definition(first, Slots().Reverse().ToArray()) };
        var result = Check(first, defs);
        Assert.IsTrue(result.IsReady);
        CollectionAssert.AreEqual(Slots(), result.Assignments.ToArray());
        Blocked(Check(second, defs));
    }

    [TestMethod]
    public void PublishedAssignments_DoNotAliasMutableInput()
    {
        var plan = Plan();
        var slots = Slots();
        var result = Check(plan, new[] { Definition(plan, slots) });
        Assert.IsTrue(result.IsReady);
        slots[1] = Slots("S")[1];
        CollectionAssert.AreEqual(Slots(), result.Assignments.ToArray());
    }

    [TestMethod]
    public void TerminalPair_BothBoundaryDirectionsAreRequiredWhenSpecified()
    {
        var plan = Plan() with { DeparturePositionId = "DEP-A", ApproachPositionId = "APP-B" };
        var defs = new[] { Definition(plan, Slots()) };
        var edges = Edges().Append(new RouteEdge("DEP-A", "C-A")).Append(new RouteEdge("C-B", "APP-B")).ToArray();
        Assert.IsTrue(Check(plan, defs, edges: edges).IsReady);
        Blocked(Check(plan, defs, edges: edges[..^1]));
        Blocked(Check(plan, defs, edges: edges.Append(edges[^1]).ToArray()));
        Assert.AreEqual(string.Empty, RouteCoverageValidator.GetRouteKey(plan with { ApproachPositionId = null }));
    }

    [TestMethod]
    public void ChangedAltitudeBand_RequiresAnExactNewDefinition()
    {
        var original = Plan();
        var updated = original with
        {
            Legs = new[] { original.Legs[0], original.Legs[1] with { AltitudeBandId = "SIM-UPPER" }, original.Legs[2] }
        };
        Assert.AreNotEqual(RouteCoverageValidator.GetRouteKey(original), RouteCoverageValidator.GetRouteKey(updated));
        Blocked(Check(updated, new[] { Definition(original, Slots()) }));
        Assert.IsTrue(Check(updated, new[] { Definition(updated, Slots()) }).IsReady);
    }
}
