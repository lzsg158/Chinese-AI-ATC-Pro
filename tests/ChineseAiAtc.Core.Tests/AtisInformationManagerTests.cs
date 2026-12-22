using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// R14.02/R14.03 offline only: caller-supplied snapshots, fake clock,
// no MSFS, no network, no weather service, no broadcast/TTS.
[TestClass]
public sealed class AtisInformationManagerTests
{
    private static readonly DateTimeOffset T0 =
        new(2026, 12, 23, 0, 0, 0, TimeSpan.Zero);

    private sealed class FakeClock
    {
        public DateTimeOffset Now { get; set; } = T0;
    }

    private static AtisSnapshot Snapshot(
        int windDirection = 270,
        double windKnots = 10,
        string arrival = "36L",
        DateTimeOffset? validFrom = null,
        DateTimeOffset? validUntil = null,
        DateTimeOffset? observedAt = null) => new()
    {
        AirportId = "CN-APT-0001",
        AirportNameZh = "模拟机场",
        AirportNameEn = "Simulated Airport",
        ObservedAt = observedAt ?? T0,
        ValidFrom = validFrom ?? T0,
        ValidUntil = validUntil ?? T0.AddHours(1),
        Weather = new AtisWeatherSnapshot
        {
            WindDirectionDegrees = windDirection,
            WindSpeedKnots = windKnots,
            GustKnots = 18,
            VisibilityMeters = 8000,
            WeatherPhenomenaZh = "晴",
            WeatherPhenomenaEn = "clear",
            CloudDescriptionZh = "少云",
            CloudDescriptionEn = "few clouds",
            TemperatureCelsius = 20,
            DewPointCelsius = 12,
            QnhHectopascals = 1013
        },
        Runways = new AtisRunwayInfo
        {
            ArrivalRunway = arrival,
            DepartureRunway = "36L",
            KnownRunways = ["36L", "18R"]
        },
        OperationalNotesZh = "模拟运行提示",
        OperationalNotesEn = "Simulated operational note"
    };

    [TestMethod]
    public void FirstSample_IssuesEditionAWithSameEditionChineseAndEnglish()
    {
        var clock = new FakeClock();
        var manager = new AtisInformationManager(() => clock.Now);

        var result = manager.Sample(Snapshot());

        Assert.AreEqual(AtisSampleOutcome.IssuedNewEdition, result.Outcome);
        Assert.AreEqual(1, result.Edition!.Sequence);
        Assert.AreEqual('A', result.Edition.Code);
        Assert.AreEqual("Alfa", result.Edition.CodeWord);
        StringAssert.Contains(result.Edition.TextZh, "情报代码A");
        StringAssert.Contains(result.Edition.TextZh, "第1版");
        StringAssert.Contains(result.Edition.TextZh, "进场跑道36L");
        StringAssert.Contains(result.Edition.TextEn, "information Alfa");
        StringAssert.Contains(result.Edition.TextEn, "edition 1");
        StringAssert.Contains(result.Edition.TextEn, "arrival runway 36L");
        Assert.IsTrue(result.IsBroadcastableAt(clock.Now));
        Assert.AreSame(result.Edition, manager.GetBroadcastable());
    }

    [TestMethod]
    public void SameContentResampled_DoesNotChangeCode()
    {
        var clock = new FakeClock();
        var manager = new AtisInformationManager(() => clock.Now);
        var first = manager.Sample(Snapshot());

        clock.Now = T0.AddMinutes(10);
        var again = manager.Sample(Snapshot(observedAt: T0.AddMinutes(10)));
        var repeated = manager.Sample(Snapshot(observedAt: T0.AddMinutes(10)));

        Assert.AreEqual(AtisSampleOutcome.Unchanged, again.Outcome);
        Assert.AreEqual(AtisSampleOutcome.Unchanged, repeated.Outcome);
        Assert.AreEqual('A', again.Edition!.Code);
        Assert.AreSame(first.Edition, again.Edition);
        Assert.AreEqual(1, manager.History.Count);
    }

    [TestMethod]
    public void MinorJitterWithinRounding_DoesNotChangeCode()
    {
        var manager = new AtisInformationManager(() => T0);
        manager.Sample(Snapshot(windKnots: 10.2));

        var result = manager.Sample(Snapshot(windKnots: 10.4));

        Assert.AreEqual(AtisSampleOutcome.Unchanged, result.Outcome);
        Assert.AreEqual(1, manager.History.Count);
    }

    [TestMethod]
    public void ContentWithDelimiterCharacters_StillChangesEdition()
    {
        var manager = new AtisInformationManager(() => T0);
        var first = Snapshot() with
        {
            AirportNameZh = "A|B",
            AirportNameEn = "C"
        };
        var second = Snapshot() with
        {
            AirportNameZh = "A",
            AirportNameEn = "B|C"
        };

        var before = manager.Sample(first);
        var after = manager.Sample(second);

        Assert.AreEqual(1, before.Edition!.Sequence);
        Assert.AreEqual(AtisSampleOutcome.IssuedNewEdition, after.Outcome);
        Assert.AreEqual(2, after.Edition!.Sequence);
        Assert.AreEqual('B', after.Edition.Code);
        Assert.AreNotEqual(before.Edition.ContentHash, after.Edition.ContentHash);
    }

    [TestMethod]
    public void EffectiveContentChange_AdvancesCodeWithoutSkipping()
    {
        var manager = new AtisInformationManager(() => T0);
        manager.Sample(Snapshot());
        var second = manager.Sample(Snapshot(windDirection: 280));
        var third = manager.Sample(Snapshot(arrival: "18R"));

        Assert.AreEqual(2, second.Edition!.Sequence);
        Assert.AreEqual('B', second.Edition.Code);
        Assert.AreEqual(3, third.Edition!.Sequence);
        Assert.AreEqual('C', third.Edition.Code);
        Assert.AreEqual(3, manager.History.Count);
        Assert.AreEqual(AtisEditionStatus.Superseded,
            manager.History[0].StatusAt(T0, isLatest: false));
        StringAssert.Contains(third.Edition.TextZh, "情报代码C");
        StringAssert.Contains(third.Edition.TextEn, "information Charlie");
    }

    [TestMethod]
    public void CodeCyclesAfterZuluWithMonotonicSequence()
    {
        var manager = new AtisInformationManager(() => T0);
        AtisSampleResult last = null!;
        for (var i = 0; i < 27; i++)
            last = manager.Sample(Snapshot(windDirection: i));

        Assert.AreEqual(27, last.Edition!.Sequence);
        Assert.AreEqual('A', last.Edition.Code);
        Assert.AreEqual("Alfa", last.Edition.CodeWord);
        Assert.AreEqual(27, manager.History.Count);
        CollectionAssert.AreEqual(
            Enumerable.Range(1, 27).Select(i => (long)i).ToArray(),
            manager.History.Select(e => e.Sequence).ToArray());
    }

    [TestMethod]
    public void MissingWeather_IsExplicitlyUnavailableInBothLanguages()
    {
        var manager = new AtisInformationManager(() => T0);
        var snapshot = Snapshot() with { Weather = null };

        var result = manager.Sample(snapshot);

        Assert.AreEqual(AtisSampleOutcome.IssuedNewEdition, result.Outcome);
        StringAssert.Contains(result.Edition!.TextZh, "风暂无数据");
        StringAssert.Contains(result.Edition.TextZh, "能见度暂无数据");
        StringAssert.Contains(result.Edition.TextZh, "修正海压暂无数据");
        StringAssert.Contains(result.Edition.TextEn, "wind unavailable");
        StringAssert.Contains(result.Edition.TextEn, "QNH unavailable");
        Assert.IsTrue(result.Issues.Any(i => i.Code == "WEATHER_MISSING"));
    }

    [TestMethod]
    public void UnknownOrUnverifiedRunway_IsNotBroadcastAsKnown()
    {
        var manager = new AtisInformationManager(() => T0);
        var unknown = manager.Sample(Snapshot(arrival: "09"));
        StringAssert.Contains(unknown.Edition!.TextZh, "进场跑道未知（未核实）");
        StringAssert.Contains(unknown.Edition.TextEn, "arrival runway unknown (not verified)");
        Assert.IsTrue(unknown.Issues.Any(i => i.Code == "ARRIVAL_RUNWAY_UNKNOWN"));

        var unverifiedManager = new AtisInformationManager(() => T0);
        var snapshot = Snapshot() with
        {
            Runways = new AtisRunwayInfo { ArrivalRunway = "36L", DepartureRunway = "36L" }
        };
        var unverified = unverifiedManager.Sample(snapshot);
        StringAssert.Contains(unverified.Edition!.TextZh, "进场跑道未知（未核实）");
        Assert.IsTrue(unverified.Issues.Any(i => i.Code == "ARRIVAL_RUNWAY_UNVERIFIED"));
    }

    [TestMethod]
    public void UnitConflict_FieldBecomesUnavailableInsteadOfChoosingOne()
    {
        var manager = new AtisInformationManager(() => T0);
        var snapshot = Snapshot() with
        {
            Weather = Snapshot().Weather! with
            {
                WindSpeedKnots = 10,
                WindSpeedMetersPerSecond = 20, // about 39 knots: conflict
                QnhHectopascals = 1013,
                QnhInchesOfMercury = 29.92 // consistent with 1013 hPa
            }
        };

        var result = manager.Sample(snapshot);

        Assert.IsTrue(result.Issues.Any(i => i.Code == "WIND_SPEED_UNIT_CONFLICT"));
        StringAssert.Contains(result.Edition!.TextZh, "风速暂无数据");
        StringAssert.Contains(result.Edition.TextZh, "修正海压1013百帕");
        Assert.IsFalse(result.Issues.Any(i => i.Code == "QNH_UNIT_CONFLICT"));
    }

    [TestMethod]
    public void ConsistentDualUnits_AreAcceptedOnce()
    {
        var manager = new AtisInformationManager(() => T0);
        var snapshot = Snapshot() with
        {
            Weather = Snapshot().Weather! with
            {
                WindSpeedKnots = null,
                WindSpeedMetersPerSecond = 5, // about 10 knots
                VisibilityMeters = null,
                VisibilityStatuteMiles = 5
            }
        };

        var result = manager.Sample(snapshot);

        StringAssert.Contains(result.Edition!.TextZh, "10节");
        StringAssert.Contains(result.Edition.TextZh, "能见度8047米");
        Assert.AreEqual(0, result.Issues.Count(i => i.Code.Contains("UNIT_CONFLICT")));
    }

    [TestMethod]
    public void ExpiredSnapshot_IsRejectedAndDoesNotAdvanceCode()
    {
        var clock = new FakeClock { Now = T0.AddHours(2) };
        var manager = new AtisInformationManager(() => clock.Now);

        var result = manager.Sample(Snapshot());

        Assert.AreEqual(AtisSampleOutcome.Rejected, result.Outcome);
        Assert.IsNull(result.Edition);
        Assert.IsTrue(result.Issues.Any(i => i.Code == "SNAPSHOT_EXPIRED"));
        Assert.AreEqual(0, manager.History.Count);
        Assert.IsNull(manager.GetBroadcastable());
    }

    [TestMethod]
    public void EditionExpiresWithClock_AndSameContentReissueAdvancesCode()
    {
        var clock = new FakeClock();
        var manager = new AtisInformationManager(() => clock.Now);
        manager.Sample(Snapshot());
        Assert.IsNotNull(manager.GetBroadcastable());

        clock.Now = T0.AddHours(1); // exactly at ValidUntil: expired
        Assert.IsNull(manager.GetBroadcastable());
        Assert.AreEqual(AtisEditionStatus.Expired,
            manager.Current!.StatusAt(clock.Now, isLatest: true));

        var reissued = manager.Sample(Snapshot(
            validFrom: T0.AddHours(1), validUntil: T0.AddHours(2),
            observedAt: T0.AddHours(1)));
        Assert.AreEqual(AtisSampleOutcome.IssuedNewEdition, reissued.Outcome);
        Assert.AreEqual('B', reissued.Edition!.Code);
        Assert.IsTrue(reissued.Issues.Any(i => i.Code == "REISSUED_AFTER_EXPIRY"));
        Assert.IsNotNull(manager.GetBroadcastable());
    }

    [TestMethod]
    public void NotYetValidSnapshot_IsRejected()
    {
        var manager = new AtisInformationManager(() => T0);
        var result = manager.Sample(Snapshot(
            validFrom: T0.AddHours(1), validUntil: T0.AddHours(2)));

        Assert.AreEqual(AtisSampleOutcome.Rejected, result.Outcome);
        Assert.IsTrue(result.Issues.Any(i => i.Code == "SNAPSHOT_NOT_YET_VALID"));
        Assert.AreEqual(0, manager.History.Count);
    }

    [DataTestMethod]
    [DataRow("null")]
    [DataRow("airport")]
    [DataRow("window")]
    [DataRow("future")]
    [DataRow("mismatch")]
    public void InvalidInput_IsRejectedWithoutEdition(string kind)
    {
        var manager = new AtisInformationManager(() => T0);
        AtisSnapshot? snapshot = kind switch
        {
            "null" => null,
            "airport" => Snapshot() with { AirportId = " " },
            "window" => Snapshot(validFrom: T0.AddHours(1), validUntil: T0),
            "future" => Snapshot(observedAt: T0.AddHours(1)),
            _ => Snapshot()
        };
        if (kind == "mismatch")
        {
            manager.Sample(Snapshot());
            snapshot = Snapshot() with { AirportId = "CN-APT-9999" };
        }

        var result = manager.Sample(snapshot);

        Assert.AreEqual(AtisSampleOutcome.Rejected, result.Outcome);
        Assert.IsNull(result.Edition);
        Assert.IsTrue(result.Issues.Count > 0);
    }

    [TestMethod]
    public void OutOfRangeAndContradictoryFields_BecomeUnavailable()
    {
        var manager = new AtisInformationManager(() => T0);
        var snapshot = Snapshot(windDirection: 360) with
        {
            Weather = Snapshot().Weather! with
            {
                WindDirectionDegrees = 360,
                GustKnots = 5, // below 10 knot wind
                TemperatureCelsius = 10,
                DewPointCelsius = 20,
                QnhHectopascals = 500
            }
        };

        var result = manager.Sample(snapshot);

        Assert.IsTrue(result.Issues.Any(i => i.Code == "WIND_DIRECTION_INVALID"));
        Assert.IsTrue(result.Issues.Any(i => i.Code == "GUST_BELOW_WIND_SPEED"));
        Assert.IsTrue(result.Issues.Any(i => i.Code == "DEW_POINT_ABOVE_TEMPERATURE"));
        Assert.IsTrue(result.Issues.Any(i => i.Code == "QNH_INVALID"));
        StringAssert.Contains(result.Edition!.TextZh, "风向暂无数据");
        StringAssert.Contains(result.Edition.TextZh, "修正海压暂无数据");
    }

    [TestMethod]
    public void SameContentWithDifferentValidity_KeepsCodeAndOriginalValidity()
    {
        var manager = new AtisInformationManager(() => T0);
        var first = manager.Sample(Snapshot());

        var result = manager.Sample(Snapshot(validUntil: T0.AddHours(3)));

        Assert.AreEqual(AtisSampleOutcome.Unchanged, result.Outcome);
        Assert.AreEqual(first.Edition!.ValidUntil, result.Edition!.ValidUntil);
        Assert.IsTrue(result.Issues.Any(i => i.Code == "VALIDITY_NOT_EXTENDED"));
    }

    [TestMethod]
    public void ExplicitNowOverridesClock()
    {
        var manager = new AtisInformationManager(() => T0.AddDays(1));

        var result = manager.Sample(Snapshot(), now: T0);

        Assert.AreEqual(AtisSampleOutcome.IssuedNewEdition, result.Outcome);
        Assert.AreEqual(T0, result.Edition!.IssuedAt);
        Assert.IsNotNull(manager.GetBroadcastable(T0.AddMinutes(30)));
        Assert.IsNull(manager.GetBroadcastable(T0.AddHours(2)));
    }
}
