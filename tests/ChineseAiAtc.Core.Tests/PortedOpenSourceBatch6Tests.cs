using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AiTrafficStateTrackerTests
{
    private static readonly DateTimeOffset Start = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static TrafficAircraftUpdate Update(
        string callsign, double lat, double lon, double alt, double spd, bool onGround, double vs = 0) => new()
    {
        Callsign = callsign,
        Latitude = lat,
        Longitude = lon,
        AltitudeFeet = alt,
        AirspeedKnots = spd,
        VerticalSpeedFpm = vs,
        OnGround = onGround,
        HeadingDegrees = 90
    };

    [TestMethod]
    public void HysteresisRequiresTwoSecondsBeforeStateChange()
    {
        var tracker = new AiTrafficStateTracker();
        Assert.IsNull(tracker.Update(Update("CCA1234", 40, 116, 0, 0, true), Start));
        Assert.AreEqual(AiTrafficState.Unknown, tracker.Tracks.Single().State);

        Assert.IsNull(tracker.Update(Update("CCA1234", 40, 116, 0, 15, true), Start.AddSeconds(1)));
        var change = tracker.Update(Update("CCA1234", 40, 116, 0, 15, true), Start.AddSeconds(3));

        Assert.IsNotNull(change);
        Assert.AreEqual("CCA1234", change!.Callsign);
        Assert.AreEqual(AiTrafficState.Unknown, change.From);
        Assert.AreEqual(AiTrafficState.Taxiing, change.To);
        Assert.AreEqual(AiTrafficState.Taxiing, tracker.Tracks.Single().State);
    }

    [TestMethod]
    public void InfersGroundAndAirborneStatesFromTelemetry()
    {
        var tracker = new AiTrafficStateTracker();
        tracker.Update(Update("CES510", 40, 116, 0, 0, true), Start);
        Assert.IsNull(tracker.Update(Update("CES510", 40, 116, 0, 0, true), Start.AddSeconds(1)));
        // 等待 2 秒后状态为 Parked
        var parked = tracker.Update(Update("CES510", 40, 116, 0, 0, true), Start.AddSeconds(3));
        Assert.IsNotNull(parked);
        Assert.AreEqual(AiTrafficState.Parked, parked!.To);

        // 地面 >40kt → TakeoffRoll
        tracker.Update(Update("CES510", 40, 116, 0, 80, true), Start.AddSeconds(6));
        var roll = tracker.Update(Update("CES510", 40, 116, 0, 80, true), Start.AddSeconds(9));
        Assert.IsNotNull(roll);
        Assert.AreEqual(AiTrafficState.TakeoffRoll, roll!.To);

        // 离地 → Airborne
        tracker.Update(Update("CES510", 40, 116, 300, 90, false), Start.AddSeconds(10));
        var air = tracker.Update(Update("CES510", 40, 116, 300, 90, false), Start.AddSeconds(13));
        Assert.AreEqual(AiTrafficState.Airborne, air?.To);
    }

    [TestMethod]
    public void TeleportResetsStateWithoutEmittingChange()
    {
        var tracker = new AiTrafficStateTracker();
        tracker.Update(Update("UAL1", 40, 116, 0, 0, true), Start);
        Assert.IsNull(tracker.Update(Update("UAL1", 41, 117, 0, 0, true), Start.AddSeconds(1)));
        Assert.AreEqual(AiTrafficState.Unknown, tracker.Tracks.Single().State);
        Assert.IsNull(tracker.Update(Update("UAL1", 41, 117, 0, 0, true), Start.AddSeconds(2)));
        var change = tracker.Update(Update("UAL1", 41, 117, 0, 0, true), Start.AddSeconds(4));
        Assert.IsNotNull(change);
        Assert.AreEqual(AiTrafficState.Parked, change!.To);
    }

    [TestMethod]
    public void ApproachStateEntersHysteresisTwiceAndContextFilters()
    {
        var tracker = new AiTrafficStateTracker();
        tracker.Update(Update("ANA7", 40, 116, 2000, 160, false, -600), Start);
        Assert.IsNull(tracker.Update(Update("ANA7", 40, 116, 2000, 160, false, -600), Start.AddSeconds(1)));
        var change = tracker.Update(Update("ANA7", 40, 116, 2000, 160, false, -600), Start.AddSeconds(3));

        Assert.IsNotNull(change);
        Assert.AreEqual(AiTrafficState.Approach, change!.To);
        Assert.AreEqual(1, tracker.GetTrafficInContext("approach").Count);
        Assert.AreEqual(1, tracker.GetTrafficInContext("tower").Count);
        Assert.AreEqual(0, tracker.GetTrafficInContext("center").Count);
        Assert.AreEqual(0, tracker.GetTrafficInContext("ground").Count);
    }

    [TestMethod]
    public void StaleTracksAreRemovedAfterTimeout()
    {
        var tracker = new AiTrafficStateTracker();
        tracker.Update(Update("DAL3", 40, 116, 0, 0, true), Start);
        Assert.AreEqual(0, tracker.RemoveStale(Start.AddSeconds(10)));
        Assert.AreEqual(1, tracker.RemoveStale(Start.AddSeconds(31)));
        Assert.AreEqual(0, tracker.Count);
    }

    [TestMethod]
    public void VoiceAndModeSIdentifiersAreStableAndInRange()
    {
        var first = AiTrafficStateTracker.AssignVoice("CCA1234");
        Assert.AreEqual(first, AiTrafficStateTracker.AssignVoice("cca1234"));
        CollectionAssert.Contains(AiTrafficStateTracker.Voices.ToList(), first);

        var modeS = AiTrafficStateTracker.ModeSIdForCallsign("CCA1234");
        Assert.AreEqual(modeS, AiTrafficStateTracker.ModeSIdForCallsign("cca1234"));
        Assert.IsTrue(modeS >= 1 && modeS <= 16777214);
    }
}

[TestClass]
public sealed class AirportFrequencyDirectoryTests
{
    private const string AirportsCsv =
        "ident,name,latitude_deg,longitude_deg,iso_country,type,scheduled_service\n" +
        "ZBAA,Beijing Capital,40.08,116.58,CN,large_airport,yes\n" +
        "ZBTJ,Tianjin Binhai,39.12,117.35,CN,large_airport,yes\n";

    private const string FrequenciesCsv =
        "id,airport_ident,type,description,frequency_mhz\n" +
        "1,ZBAA,ATIS,ATIS D,128.600\n" +
        "2,ZBAA,DEL,Delivery,121.800\n" +
        "3,ZBAA,GND,Ground,121.700\n" +
        "4,ZBAA,TWR,Tower,118.100\n" +
        "5,ZBAA,APP,Approach,119.000\n" +
        "6,ZBTJ,TWR,Tower,118.200\n";

    private const string RunwaysCsv =
        "airport_ident,le_ident,le_heading_degT,he_ident,he_heading_degT,closed\n" +
        "ZBAA,36L,360,18R,180,0\n" +
        "ZBAA,36R,360,18L,180,0\n";

    private static AirportFrequencyDirectory Loaded()
    {
        var directory = new AirportFrequencyDirectory();
        Assert.AreEqual(2, directory.LoadAirportsCsv(AirportsCsv));
        Assert.AreEqual(6, directory.LoadFrequenciesCsv(FrequenciesCsv));
        Assert.AreEqual(4, directory.LoadRunwaysCsv(RunwaysCsv));
        return directory;
    }

    [TestMethod]
    public void LoadsCsvAndInfersControllerRoles()
    {
        var directory = Loaded();
        Assert.AreEqual(2, directory.AirportCount);
        Assert.AreEqual("Beijing Capital", directory.GetAirportName("zbaa"));
        Assert.AreEqual("Tower", AirportFrequencyDirectory.InferRole("TWR", "Tower"));
        Assert.AreEqual("Ground", AirportFrequencyDirectory.InferRole("GND", "Ground"));
        Assert.AreEqual("Approach", AirportFrequencyDirectory.InferRole("APP", "Approach"));
        Assert.AreEqual("Center", AirportFrequencyDirectory.InferRole("CTR", "Area"));
        Assert.AreEqual("Unicom", AirportFrequencyDirectory.InferRole("", "CTAF"));

        var map = directory.GetFrequencyMap("ZBAA");
        Assert.AreEqual("118.100", map["Tower"]);
        Assert.AreEqual("121.700", map["Ground"]);
        Assert.AreEqual("119.000", map["Approach"]);
    }

    [TestMethod]
    public void AddsSyntheticCenterWhenNoCenterExists()
    {
        var directory = Loaded();
        var entries = directory.GetAirportFrequencies("ZBAA");
        Assert.IsTrue(entries.Any(e => e.Role == "Center" && e.Synthetic &&
                                       Math.Abs(e.FrequencyMHz - 132.450) < 0.0001));
        Assert.AreEqual(118.100, entries[0].FrequencyMHz);

        var configured = directory.GetAirportFrequencies("ZBAA", configuredCenterFrequencyMHz: 124.500);
        Assert.IsTrue(configured.Any(e => e.Role == "Center" && Math.Abs(e.FrequencyMHz - 124.500) < 0.0001));
    }

    [TestMethod]
    public void MergesSimulatorEntriesAndDeduplicatesByRoleAndFrequency()
    {
        var directory = Loaded();
        var simulator = new[]
        {
            new AirportFrequencyEntry { Role = "Tower", FrequencyMHz = 118.100, Label = "Sim Tower 118.100", AirportIdent = "ZBAA" },
            new AirportFrequencyEntry { Role = "Tower", FrequencyMHz = 118.500, Label = "Sim Tower 118.500", AirportIdent = "ZBAA" }
        };
        var merged = directory.GetAirportFrequencies("ZBAA", simulator, useSimulatorSource: true);
        Assert.AreEqual(7, merged.Count); // 模拟器去重后 2 条 + 第三方 4 条 + 合成 Center 1 条
        Assert.AreEqual(1, merged.Count(e => e.Role == "Tower" && Math.Abs(e.FrequencyMHz - 118.100) < 0.0001));
        Assert.IsTrue(merged.Any(e => e.Label == "Sim Tower 118.100"));
    }

    [TestMethod]
    public void FindsNearestAirportAndNearbyList()
    {
        var directory = Loaded();
        Assert.AreEqual("ZBTJ", directory.GetNearestAirportIdent(39.2, 117.4));
        var nearby = directory.GetNearbyAirports(40.0, 116.5, limit: 5);
        Assert.AreEqual("ZBAA", nearby[0].Ident);
        Assert.IsTrue(nearby[0].DistanceNm < 10);
        Assert.AreEqual(2, nearby.Count);
    }

    [TestMethod]
    public void SelectsPreferredRunwaysByWindOrFirstRunway()
    {
        var directory = Loaded();
        CollectionAssert.AreEqual(new[] { "36L", "36R" }, directory.GetPreferredRunways("ZBAA").ToList());
        var withWind = directory.GetPreferredRunways("ZBAA", windDirectionDegrees: 350, limit: 2);
        CollectionAssert.AreEquivalent(new[] { "36L", "36R" }, withWind.ToList());
        var tailwind = directory.GetPreferredRunways("ZBAA", windDirectionDegrees: 185, limit: 2);
        CollectionAssert.AreEquivalent(new[] { "18R", "18L" }, tailwind.ToList());
        Assert.AreEqual(0, directory.GetPreferredRunways("NOPE").Count);
    }
}
