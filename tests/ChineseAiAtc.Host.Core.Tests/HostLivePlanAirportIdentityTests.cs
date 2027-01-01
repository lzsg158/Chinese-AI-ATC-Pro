using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostLivePlanAirportIdentityTests
{
    private static readonly DateTimeOffset Now = new(2027,1,1,0,0,0,TimeSpan.Zero);
    private static readonly Guid Process = Guid.NewGuid();
    private static ActiveFlightPlan Plan(string? selectedOrigin = null) => new()
    {
        PreviewVersion = 1, RouteSyntaxValid = true,
        Plan = new() { Status = SimBriefPlanStatus.Parsed, Callsign = "CCA1234",
            OriginIcao = "ZAAA", DestinationIcao = "ZBBB", OriginAirportRecordId = selectedOrigin, RouteTokens = ["TEST"] }
    };
    private static Pc01RuntimeAirportIdentification.RuntimeIdentification Observed(string icao, string recordId) =>
        new("identified", new(recordId, "测试机场", [icao], ["测试机场"], null, null, false),
            new(icao, "测试机场", "ZZ", 0, 0, 0, 1, 0, 0, "unknown"), null, null, "ident", "synthetic test only");
    private static readonly Pc01RuntimeAirportIdentification.RuntimeIdentification Origin = Observed("ZAAA", "CN-APT-0017");
    private static readonly Pc01RuntimeAirportIdentification.RuntimeIdentification Destination = Observed("ZBBB", "CN-APT-0074");

    [TestMethod]
    public void CompletePairIsSharedOnlyForExactSessionAndPlan()
    {
        var identity = new HostLivePlanAirportIdentity();
        var plan = Plan();
        var request = identity.TryBegin(Process, 1, 1, "a", plan, Now)!;
        Assert.IsNotNull(request);
        Assert.IsNull(identity.Get("a", plan));
        Assert.IsNull(identity.TryBegin(Process, 1, 1, "a", plan, Now));
        Assert.IsTrue(identity.Complete(request, Origin, Destination));
        Assert.AreEqual(Origin.Airport!.AirportRecordId, identity.Get("a", plan)!.Origin.RecordId);
        Assert.AreSame(identity.Get("a", plan), identity.Get("a", plan.Plan));
        Assert.IsNull(identity.Get("b", plan));
        Assert.IsNull(identity.Get("a", plan with {}));
        Assert.IsNull(identity.Get("a", plan.Plan with {}));
        Assert.IsNull(identity.TryBegin(Process, 1, 1, "a", plan, Now.AddMinutes(1)));
    }

    [TestMethod]
    public void PartialConflictAndWrongIdentifierDoNotPublishOrFallBack()
    {
        foreach (var invalid in new Pc01RuntimeAirportIdentification.RuntimeIdentification?[]
        {
            null, Origin with { Status = "ambiguous" }, Origin with { Status = "conflict" },
            Origin with { Status = "unmatched-facility", Airport = null },
            Origin with { Facility = Origin.Facility! with { Ident = "ZCCC" } },
            Origin with { Facility = Origin.Facility! with { RunwayCount = 0 } },
            Origin with { Facility = Origin.Facility! with { Latitude = double.NaN } },
            Observed("ZAAA", Destination.Airport!.AirportRecordId)
        })
        {
            var identity = new HostLivePlanAirportIdentity();
            var plan = Plan();
            var request = identity.TryBegin(Process, 1, 1, "a", plan, Now)!;
            Assert.IsFalse(identity.Complete(request, invalid, Destination));
            Assert.IsNull(identity.Get("a", plan));
            Assert.IsNull(identity.TryBegin(Process, 1, 1, "a", plan, Now.AddSeconds(1)));
            Assert.IsNotNull(identity.TryBegin(Process, 1, 1, "a", plan, Now.AddSeconds(30)));
        }
        var selected = new HostLivePlanAirportIdentity();
        var conflicting = Plan("different-record");
        Assert.IsFalse(selected.Complete(selected.TryBegin(Process, 1, 1, "a", conflicting, Now)!,
            Origin, Destination));
    }

    [TestMethod]
    public void NewGenerationAndPlanRejectLateResultsWithoutErasingNewPair()
    {
        var identity = new HostLivePlanAirportIdentity();
        var plan = Plan();
        var old = identity.TryBegin(Process, 1, 1, "a", plan, Now)!;
        var changed = Plan();
        var fresh = identity.TryBegin(Process, 2, 2, "a", changed, Now)!;
        Assert.IsFalse(identity.Complete(old, Origin, Destination));
        Assert.IsTrue(identity.Complete(fresh, Origin, Destination));
        Assert.IsNull(identity.Get("a", plan));
        Assert.IsNotNull(identity.Get("a", changed));
        identity.Invalidate();
        Assert.IsNull(identity.Get("a", changed));
        Assert.IsFalse(identity.Complete(fresh, Origin, Destination));
    }

    [TestMethod]
    public void LatestActualTelemetryMustStillMatchBeforeCompletionAndRead()
    {
        BridgeTelemetryObservation? latest = new(Process, 1, 1, "{\"flightSequence\":1}");
        var identity = new HostLivePlanAirportIdentity(() => latest);
        var plan = Plan();
        var first = identity.TryBegin(Process, 1, 1, "a", plan, Now)!;
        latest = new(Process, 1, 2, "{\"flightSequence\":2}");
        Assert.IsFalse(identity.Complete(first, Origin, Destination));
        var second = identity.TryBegin(Process, 1, 2, "a", plan, Now)!;
        Assert.IsTrue(identity.Complete(second, Origin, Destination));
        Assert.IsNotNull(identity.Get("a", plan));
        latest = new(Guid.NewGuid(), 1, 3, "{\"flightSequence\":2}");
        Assert.IsNull(identity.Get("a", plan));
        latest = null;
        Assert.IsNull(identity.Get("a", plan));
    }

    private static ActiveFlightPlan Manual(string? origin = null, string? destination = null)
    {
        var active = Plan();
        return active with { Plan = active.Plan with
        {
            Source = SimBriefPlanSource.ManualInput, OriginIcao = origin, DestinationIcao = destination,
            OriginAirportRecordId = Origin.Airport!.AirportRecordId,
            DestinationAirportRecordId = Destination.Airport!.AirportRecordId
        } };
    }

    [TestMethod]
    public void ProjectOnlyManualUsesOnlyObservedExactRecordHintsThenRequeriesBoth()
    {
        var identity = new HostLivePlanAirportIdentity();
        var plan = Manual();
        Assert.IsNull(identity.TryBegin(Process, 1, 1, "a", plan, Now));
        identity.ObserveCurrent(Process, 1, 1, Origin);
        Assert.AreEqual("ZAAA", identity.GetObservedIdent(Origin.Airport!.AirportRecordId));
        Assert.IsNull(identity.TryBegin(Process, 1, 1, "a", plan, Now));
        identity.ClearPlan(); // browsing before plan activation preserves only observed hints
        identity.ObserveCurrent(Process, 1, 1, Destination);
        var request = identity.TryBegin(Process, 1, 1, "a", plan, Now)!;
        Assert.IsNotNull(request);
        Assert.AreEqual("ZAAA", request.OriginIdent);
        Assert.AreEqual("ZBBB", request.DestinationIdent);
        Assert.IsNull(identity.Get("a", plan));
        Assert.IsFalse(identity.Complete(request, Origin, null));
        request = identity.TryBegin(Process, 1, 1, "a", plan, Now.AddSeconds(30))!;
        Assert.IsTrue(identity.Complete(request, Origin, Destination));
        Assert.AreEqual("ZBBB", identity.Get("a", plan)!.Destination.Icao);
        Assert.IsNull(plan.Plan.DestinationIcao); // no silent active-plan replacement
        identity.Invalidate();
        Assert.IsNull(identity.GetObservedIdent(Origin.Airport!.AirportRecordId));
        Assert.IsNull(identity.Get("a", plan));
    }

    [TestMethod]
    public void ManualDeclaredCodeAndObservedOtherEndStillRequireExactSelectedProjectRecords()
    {
        var identity = new HostLivePlanAirportIdentity();
        var plan = Manual(destination: "ZBBB");
        identity.ObserveCurrent(Process, 1, 1, Origin);
        var request = identity.TryBegin(Process, 1, 1, "a", plan, Now)!;
        Assert.IsNotNull(request);
        Assert.AreEqual("ZAAA", request.OriginIdent);
        Assert.IsFalse(identity.Complete(request, Origin, Observed("ZBBB", "CN-APT-0003")));
        Assert.IsNull(identity.Get("a", plan));
        request = identity.TryBegin(Process, 1, 1, "a", plan, Now.AddSeconds(30))!;
        Assert.IsTrue(identity.Complete(request, Origin, Destination));
        Assert.IsNotNull(identity.Get("a", plan));
        identity.ObserveCurrent(Process, 1, 1, Observed("ZCCC", Origin.Airport!.AirportRecordId));
        Assert.IsNull(identity.GetObservedIdent(Origin.Airport.AirportRecordId));
        Assert.IsNull(identity.Get("a", plan));
        Assert.IsNull(identity.TryBegin(Process, 1, 1, "a", plan, Now.AddMinutes(1)));
    }

    [TestMethod]
    public void ManualExplicitCodeCannotOverrideConflictingCurrentFacility()
    {
        var identity = new HostLivePlanAirportIdentity();
        var plan = Manual("ZAAA", "ZBBB");
        var request = identity.TryBegin(Process, 1, 1, "a", plan, Now)!;
        identity.ObserveCurrent(Process, 1, 1, Observed("ZCCC", Origin.Airport!.AirportRecordId));
        Assert.IsFalse(identity.Complete(request, Origin, Destination));
        Assert.IsNull(identity.Get("a", plan));
        Assert.IsNull(identity.TryBegin(Process, 1, 1, "a", plan, Now.AddMinutes(1)));
    }

    [TestMethod]
    public void SameIdentAtFarAwayFacilityCannotSatisfyObservedManualHint()
    {
        var identity = new HostLivePlanAirportIdentity();
        var plan = Manual(destination: "ZBBB");
        identity.ObserveCurrent(Process, 1, 1, Origin);
        var request = identity.TryBegin(Process, 1, 1, "a", plan, Now)!;
        Assert.IsFalse(identity.Complete(request, Origin with
        { Facility = Origin.Facility! with { Longitude = 2 } }, Destination));
        Assert.IsNull(identity.GetObservedIdent(Origin.Airport!.AirportRecordId));
        Assert.IsNull(identity.Get("a", plan));
    }

    [TestMethod]
    public void ObservationsNeverCrossFlightOrConnectionAndOldPendingCannotPublish()
    {
        BridgeTelemetryObservation? latest = new(Process, 1, 1, "{\"flightSequence\":1}");
        var identity = new HostLivePlanAirportIdentity(() => latest);
        var plan = Manual(destination: "ZBBB");
        identity.ObserveCurrent(Process, 1, 1, Origin with { Status = "ambiguous" });
        Assert.IsNull(identity.GetObservedIdent(Origin.Airport!.AirportRecordId));
        identity.ObserveCurrent(Process, 1, 1, Origin);
        var pending = identity.TryBegin(Process, 1, 1, "a", plan, Now)!;
        Assert.IsNotNull(pending);
        latest = new(Process, 2, 2, "{\"flightSequence\":2}");
        Assert.IsNull(identity.GetObservedIdent(Origin.Airport.AirportRecordId));
        identity.ObserveCurrent(Process, 1, 1, Origin); // late result
        Assert.IsNull(identity.TryBegin(Process, 2, 2, "a", plan, Now));
        Assert.IsFalse(identity.Complete(pending, Origin, Destination));
        identity.ObserveCurrent(Process, 2, 2, Origin);
        var fresh = identity.TryBegin(Process, 2, 2, "a", plan, Now)!;
        Assert.IsTrue(identity.Complete(fresh, Origin, Destination));
        latest = null;
        Assert.IsNull(identity.GetObservedIdent(Origin.Airport.AirportRecordId));
        Assert.IsNull(identity.Get("a", plan));
    }

    [TestMethod]
    public void ClearanceUsesSamePairAndNeverFallsBackToLegacyMapping()
    {
        var workspace = new HostSessionWorkspace();
        Assert.IsTrue(workspace.AddAircraftWithInitialState("test", "CCA1234", FlightPhase.Parked, AtcStation.Ground).IsRegistered);
        Assert.IsTrue(workspace.ActivateFlightPlan("test", new FlightPlanActivationRequest
        {
            Plan = Plan().Plan, Callsign = "CCA1234", PreviewVersion = 1, PilotConfirmed = true
        }).IsAccepted);
        var session = workspace.GetSummary("test")!.SessionId;
        var active = workspace.GetActiveFlightPlan("test")!;
        var catalog = AirportCatalogJson.Deserialize(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "airport-catalog.json")));
        var identity = new HostLivePlanAirportIdentity();
        var source = new HostOperationalClearanceHostSource(workspace, catalog, null, null,
            new Dictionary<string,string> { ["ZAAA"] = Destination.Airport!.AirportRecordId,
                ["ZBBB"] = Origin.Airport!.AirportRecordId },
            utcNow: () => Now, liveAirportIdentity: identity);
        Assert.IsNull(source.CaptureBySessionId(session));
        Assert.IsTrue(identity.Complete(identity.TryBegin(Process, 1, 1, session, active, Now)!, Origin, Destination));
        var inputs = source.CaptureBySessionId(session);
        Assert.IsNotNull(inputs);
        Assert.AreEqual(Origin.Airport!.AirportRecordId, inputs!.OriginAirportRecordId);
        Assert.AreEqual(Destination.Airport!.AirportRecordId, inputs.DestinationAirportRecordId);
        identity.Invalidate();
        Assert.IsNull(source.CaptureBySessionId(session));
    }

    [TestMethod]
    public void LiveClearanceCompositionDoesNotRequireLedgerFile()
    {
        var dir = Path.Combine(Path.GetTempPath(), "atc-live-ident-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            foreach (var file in new[] {"airport-catalog.json", "frequency-plan.json", "real-atc-airspace.json"})
                File.Copy(Path.Combine(AppContext.BaseDirectory, "data", file), Path.Combine(dir, file));
            Assert.IsTrue(HostOperationalClearanceComposition.TryAttachFromData(new HostSessionWorkspace(), dir,
                out var message, liveAirportIdentity: new HostLivePlanAirportIdentity(),
                sessionAllowed: _ => true), message);
            StringAssert.Contains(message, "本版尚未收录独立审核的下降通道");
        }
        finally { Directory.Delete(dir, true); }
    }
}
