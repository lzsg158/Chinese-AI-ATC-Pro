using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class ReadbackDispatchTests
{
    private static ReadbackInstruction CreateInstruction() => new()
    {
        Id = "readback-001",
        Callsign = "CCA1234",
        Runway = "36",
        AltitudeFeet = 3000,
        HeadingDegrees = 270,
        SpeedKnots = 180
    };

    [TestMethod]
    public void SetPendingInstruction_DefaultAutomaticMode_DispatchesReadbackText()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });

        session.SetPendingReadbackInstruction(CreateInstruction());

        Assert.IsNotNull(session.LastReadbackDispatch);
        Assert.AreEqual(ReadbackDispatchStatus.ReadyToSpeak, session.LastReadbackDispatch.Status);
        Assert.AreEqual("CCA1234，跑道36号，保持高度3,000英尺，航向270度，速度180节。", session.LastReadbackDispatch.Text);
        Assert.AreEqual(ReadbackTrigger.Automatic, session.LastReadbackDispatch.Trigger);
        Assert.IsNotNull(session.PendingReadbackInstruction);
    }

    [TestMethod]
    public void ManualClickMode_WaitsForClick_ThenDispatchesOnce()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.ConfigureReadbackMode(ReadbackMode.ManualClick);

        session.SetPendingReadbackInstruction(CreateInstruction());

        Assert.AreEqual(ReadbackDispatchStatus.AwaitingManualAction, session.LastReadbackDispatch!.Status);

        var dispatch = session.TryDispatchPendingReadback(ReadbackTrigger.ManualClick);
        Assert.AreEqual(ReadbackDispatchStatus.ReadyToSpeak, dispatch.Status);
        Assert.AreEqual(ReadbackTrigger.ManualClick, dispatch.Trigger);

        var duplicate = session.TryDispatchPendingReadback(ReadbackTrigger.ManualClick);
        Assert.AreEqual(ReadbackDispatchStatus.AlreadyDispatched, duplicate.Status);
    }

    [TestMethod]
    public void PushToTalkMode_RequiresPushToTalkTrigger()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.ConfigureReadbackMode(ReadbackMode.PushToTalk);
        session.SetPendingReadbackInstruction(CreateInstruction());

        var click = session.TryDispatchPendingReadback(ReadbackTrigger.ManualClick);
        Assert.AreEqual(ReadbackDispatchStatus.WrongTrigger, click.Status);

        var key = session.TryDispatchPendingReadback(ReadbackTrigger.PushToTalk);
        Assert.AreEqual(ReadbackDispatchStatus.ReadyToSpeak, key.Status);
        Assert.AreEqual(ReadbackTrigger.PushToTalk, key.Trigger);
    }

    [TestMethod]
    public void AutomaticMode_RejectsManualTrigger()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.SetPendingReadbackInstruction(CreateInstruction());

        var result = session.TryDispatchPendingReadback(ReadbackTrigger.ManualClick);

        Assert.AreEqual(ReadbackDispatchStatus.AlreadyDispatched, result.Status);
    }

    [TestMethod]
    public void ChangingToAutomaticMode_DispatchesUndispatchedPendingInstruction()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.ConfigureReadbackMode(ReadbackMode.ManualClick);
        session.SetPendingReadbackInstruction(CreateInstruction());

        var result = session.ConfigureReadbackMode(ReadbackMode.Automatic);

        Assert.AreEqual(ReadbackDispatchStatus.ReadyToSpeak, result.Status);
        Assert.AreEqual(ReadbackTrigger.Automatic, result.Trigger);
    }

    [TestMethod]
    public void NoPendingInstruction_CannotDispatch()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });

        var result = session.TryDispatchPendingReadback(ReadbackTrigger.Automatic);

        Assert.AreEqual(ReadbackDispatchStatus.NoPendingInstruction, result.Status);
        Assert.IsFalse(result.IsReadyToSpeak);
    }

    [TestMethod]
    public void IncorrectReadback_KeepsPendingInstructionAndDoesNotClearDispatch()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.ConfigureReadbackMode(ReadbackMode.ManualClick);
        session.SetPendingReadbackInstruction(CreateInstruction());
        session.TryDispatchPendingReadback(ReadbackTrigger.ManualClick);

        var verification = session.VerifyReadback(
            "CCA1234，跑道36号，保持高度4000英尺，航向270度，速度180节。");

        Assert.AreEqual(ReadbackStatus.Incorrect, verification.Status);
        Assert.IsNotNull(session.PendingReadbackInstruction);
        Assert.AreEqual(ReadbackDispatchStatus.AlreadyDispatched,
            session.TryDispatchPendingReadback(ReadbackTrigger.ManualClick).Status);
    }

    [TestMethod]
    public void CorrectReadback_ClearsPendingDispatch()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.ConfigureReadbackMode(ReadbackMode.ManualClick);
        session.SetPendingReadbackInstruction(CreateInstruction());

        var verification = session.VerifyReadback(
            "CCA1234，跑道36号，保持高度3000英尺，航向270度，速度180节。");

        Assert.AreEqual(ReadbackStatus.Correct, verification.Status);
        Assert.IsNull(session.PendingReadbackInstruction);
        Assert.AreEqual(ReadbackDispatchStatus.NoPendingInstruction,
            session.TryDispatchPendingReadback(ReadbackTrigger.ManualClick).Status);
    }

    [TestMethod]
    public void RunwaySuffix_IsRenderedAsChineseLeftRightOrCenter()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.SetPendingReadbackInstruction(CreateInstruction() with { Runway = "18L" });

        Assert.IsTrue(session.LastReadbackDispatch!.Text.Contains("跑道18左"));
    }
}
