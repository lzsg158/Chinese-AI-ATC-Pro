using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class CpdlcSessionManagerTests
{
    [TestMethod]
    public void LogonWrapAndPendingFlow()
    {
        var manager = new CpdlcSessionManager(() => new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero));

        int mrn = manager.Logon("ZBPE");
        Assert.AreEqual(1, mrn);
        Assert.IsTrue(manager.SessionActive);
        Assert.AreEqual("ZBPE", manager.LoggedOnTo);
        Assert.AreEqual(1, manager.GetPending().Count);

        CpdlcMessage uplink = manager.ReceiveUplink("CLIMB TO FL350 [MRN/1]");
        Assert.AreEqual(CpdlcStatus.Roger, uplink.Status);
        Assert.AreEqual(1, uplink.ResponseMrn);
        Assert.AreEqual(0, manager.GetPending().Count);
        Assert.AreEqual(CpdlcStatus.Roger, manager.GetHistory().First(m => m.Mrn == 1).Status);
    }

    [TestMethod]
    public void PilotRespondCreatesDownlinkAndClosesUplink()
    {
        var manager = new CpdlcSessionManager();
        manager.Logon("ZBPE");
        CpdlcMessage uplink = manager.ReceiveUplink("WILCO [MRN/1]");

        int? newMrn = manager.PilotRespond(uplink.Mrn, "wILCO");
        Assert.IsTrue(newMrn.HasValue);
        Assert.AreEqual(CpdlcStatus.Closed, manager.GetHistory().First(m => m.Mrn == uplink.Mrn).Status);
        Assert.AreEqual(CpdlcStatus.Pending, manager.GetHistory().First(m => m.Mrn == newMrn!.Value).Status);
        Assert.IsNull(manager.PilotRespond(999, "WILCO"));
        Assert.IsNull(manager.PilotRespond(uplink.Mrn, "MAYBE"));
    }

    [TestMethod]
    public void MrnWrapsAt63AndLogoffClearsSession()
    {
        var manager = new CpdlcSessionManager();
        int last = 0;
        for (int i = 0; i < 64; i++)
            last = manager.SendFreeText("PING " + i);
        Assert.AreEqual(1, last);

        int logoff = manager.Logoff();
        Assert.AreEqual(2, logoff);
        Assert.IsFalse(manager.SessionActive);
        Assert.IsNull(manager.LoggedOnTo);
    }

    [TestMethod]
    public void PromptBlockListsPendingAndRules()
    {
        var manager = new CpdlcSessionManager();
        manager.Logon("ZBPE");
        manager.SendDownlink("REQUEST_CLIMB", new Dictionary<string, string> { ["level"] = "FL350" });

        string block = manager.BuildPromptBlock();
        StringAssert.Contains(block, "CPDLC LOGGED ON TO: ZBPE");
        StringAssert.Contains(block, "REQUEST CLIMB TO FL350");
        StringAssert.Contains(block, "RESPONSE RULES");
    }
}

[TestClass]
public sealed class EmergencyDirectorTests
{
    private sealed class ZeroRandom : Random
    {
        public override double NextDouble() => 0.0;
        public override int Next(int minValue, int maxValue) => minValue;
    }

    private static EmergencySnapshot Airborne => new()
    {
        OnGround = false,
        AltitudeFeet = 30000,
        AirspeedKnots = 450
    };

    [TestMethod]
    public void LevelNoneNeverTriggers()
    {
        var director = new EmergencyDirector(EmergencyLevel.None, random: new ZeroRandom());
        Assert.IsNull(director.Evaluate(Airborne));
    }

    [TestMethod]
    public void SafetyWindowExcludesGroundLowAndSlow()
    {
        Assert.IsFalse(EmergencyDirector.IsSafeToTrigger(new EmergencySnapshot { OnGround = true, AltitudeFeet = 10000, AirspeedKnots = 250 }));
        Assert.IsFalse(EmergencyDirector.IsSafeToTrigger(new EmergencySnapshot { OnGround = false, AltitudeFeet = 2000, AirspeedKnots = 250 }));
        Assert.IsFalse(EmergencyDirector.IsSafeToTrigger(new EmergencySnapshot { OnGround = false, AltitudeFeet = 4000, VerticalSpeedFpm = -600, AirspeedKnots = 250 }));
        Assert.IsFalse(EmergencyDirector.IsSafeToTrigger(new EmergencySnapshot { OnGround = false, AltitudeFeet = 10000, AirspeedKnots = 100 }));
        Assert.IsTrue(EmergencyDirector.IsSafeToTrigger(Airborne));
    }

    [TestMethod]
    public void HighLevelWithZeroRollTriggersEngineFire()
    {
        var director = new EmergencyDirector(EmergencyLevel.High, random: new ZeroRandom());
        EmergencyTrigger? trigger = director.Evaluate(Airborne);

        Assert.IsNotNull(trigger);
        Assert.AreEqual(EmergencyType.EngineFire, trigger!.Type);
        Assert.AreEqual("TOGGLE_ENGINE1_FAILURE", trigger.SimulatorEvent);
        StringAssert.Contains(trigger.AlertMessage, "ENGINE");
        StringAssert.Contains(trigger.AtcPrompt, "MAYDAY");
        Assert.IsNotNull(director.Active);
        Assert.IsNull(director.Evaluate(Airborne));
    }

    [TestMethod]
    public void ManualTriggerAndAutoClearAfterFiveMinutes()
    {
        DateTimeOffset now = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var director = new EmergencyDirector(EmergencyLevel.Low, clock: () => now);

        EmergencyTrigger? trigger = director.ManualTrigger(EmergencyType.GearStuck);
        Assert.IsNotNull(trigger);
        Assert.AreEqual("TOGGLE_GEAR_STUCK", trigger!.SimulatorEvent);
        Assert.AreEqual("gear_warning.mp3", trigger.WarningSound);

        now = now.AddMinutes(5);
        director.Level = EmergencyLevel.None;
        Assert.IsNull(director.Evaluate(Airborne));
        Assert.IsNull(director.Active);
    }

    [TestMethod]
    public void ClearReportsWhetherAnEmergencyWasActive()
    {
        var director = new EmergencyDirector(EmergencyLevel.Low);
        Assert.IsFalse(director.Clear());
        director.ManualTrigger(EmergencyType.HydraulicFailure);
        Assert.IsTrue(director.Clear());
        Assert.IsNull(director.Active);
    }
}
