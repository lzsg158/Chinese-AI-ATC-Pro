using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostReadbackWorkspaceTests
{
    private static (HostReadbackWorkspace Readback, string Key) Create()
    {
        var sessions = new HostSessionWorkspace();
        sessions.AddAircraft("A", "CCA1234", AtcStation.Ground);
        return (new HostReadbackWorkspace(sessions), "A");
    }

    private static ReadbackInstruction Instruction() => new()
    {
        Id = "readback-host-001",
        Callsign = "CCA1234",
        AltitudeFeet = 3000
    };

    [TestMethod]
    public void GetSnapshot_ReturnsNullForUnknownSession()
    {
        var (readback, _) = Create();

        Assert.IsNull(readback.GetSnapshot("missing"));
        Assert.IsNull(readback.GetSnapshot(null));
    }

    [TestMethod]
    public void AutomaticMode_PreviewInstructionDispatchesForSpeech()
    {
        var (readback, key) = Create();

        var result = readback.SetPreviewInstruction(key, Instruction());

        Assert.AreEqual(ReadbackDispatchStatus.ReadyToSpeak, result.Status);
        var snapshot = readback.GetSnapshot(key)!;
        Assert.AreEqual(ReadbackMode.Automatic, snapshot.Mode);
        Assert.AreEqual("CCA1234，保持高度3,000英尺。", snapshot.LastDispatch!.Text);
        Assert.IsNotNull(snapshot.PendingInstruction);
        Assert.AreEqual(0, snapshot.HistoryCount);
    }

    [TestMethod]
    public void PreviewInstructionRejectsForeignIdentityAndPreservesCurrentInstruction()
    {
        var (readback, key) = Create();
        readback.SetPreviewInstruction(key, Instruction());
        Assert.ThrowsException<ArgumentException>(() => readback.SetPreviewInstruction(key,
            Instruction() with { Id = "foreign-preview", Callsign = "CES5678" }));

        var snapshot = readback.GetSnapshot(key)!;
        Assert.AreEqual("readback-host-001", snapshot.PendingInstruction!.Id);
        Assert.AreEqual("CCA1234", snapshot.PendingInstruction.Callsign);
        Assert.AreEqual("readback-host-001", snapshot.LastDispatch!.InstructionId);
    }

    [TestMethod]
    public void ManualClickMode_WaitsForClickAndBlocksDuplicate()
    {
        var (readback, key) = Create();
        readback.ConfigureMode(key, ReadbackMode.ManualClick);

        var waiting = readback.SetPreviewInstruction(key, Instruction());
        Assert.AreEqual(ReadbackDispatchStatus.AwaitingManualAction, waiting.Status);
        Assert.IsTrue(string.IsNullOrEmpty(waiting.Text));

        var dispatched = readback.Dispatch(key, ReadbackTrigger.ManualClick);
        Assert.AreEqual(ReadbackDispatchStatus.ReadyToSpeak, dispatched.Status);
        Assert.AreEqual(ReadbackTrigger.ManualClick, dispatched.Trigger);

        var duplicate = readback.Dispatch(key, ReadbackTrigger.ManualClick);
        Assert.AreEqual(ReadbackDispatchStatus.AlreadyDispatched, duplicate.Status);
    }

    [TestMethod]
    public void PushToTalkMode_RejectsClickAndAcceptsPushToTalk()
    {
        var (readback, key) = Create();
        readback.ConfigureMode(key, ReadbackMode.PushToTalk);
        readback.SetPreviewInstruction(key, Instruction());

        var click = readback.Dispatch(key, ReadbackTrigger.ManualClick);
        Assert.AreEqual(ReadbackDispatchStatus.WrongTrigger, click.Status);
        Assert.IsFalse(click.IsReadyToSpeak);

        var ptt = readback.Dispatch(key, ReadbackTrigger.PushToTalk);
        Assert.AreEqual(ReadbackDispatchStatus.ReadyToSpeak, ptt.Status);
        Assert.AreEqual(ReadbackTrigger.PushToTalk, ptt.Trigger);
    }

    [TestMethod]
    public void SwitchingToAutomaticMode_DispatchesWaitingPreview()
    {
        var (readback, key) = Create();
        readback.ConfigureMode(key, ReadbackMode.ManualClick);
        readback.SetPreviewInstruction(key, Instruction());

        var result = readback.ConfigureMode(key, ReadbackMode.Automatic);

        Assert.AreEqual(ReadbackDispatchStatus.ReadyToSpeak, result.Status);
        Assert.AreEqual(ReadbackTrigger.Automatic, result.Trigger);
    }

    [TestMethod]
    public void VerifyIncorrectReadback_GeneratesCorrectionAndKeepsPending()
    {
        var (readback, key) = Create();
        readback.SetPreviewInstruction(key, Instruction());

        var result = readback.Verify(key, "CCA1234，保持高度4000英尺。");
        var snapshot = readback.GetSnapshot(key)!;

        Assert.AreEqual(ReadbackStatus.Incorrect, result.Status);
        Assert.IsNotNull(snapshot.LastCorrection);
        Assert.IsTrue(snapshot.LastCorrection!.RequiresCorrection);
        StringAssert.Contains(snapshot.LastCorrection.Text, "3000");
        Assert.IsNotNull(snapshot.PendingInstruction);
        Assert.AreEqual(1, snapshot.HistoryCount);
    }

    [TestMethod]
    public void VerifyCorrectReadback_ClearsPendingInstruction()
    {
        var (readback, key) = Create();
        readback.SetPreviewInstruction(key, Instruction());

        var result = readback.Verify(key, "CCA1234，保持高度3000英尺。");
        var snapshot = readback.GetSnapshot(key)!;

        Assert.AreEqual(ReadbackStatus.Correct, result.Status);
        Assert.IsNull(snapshot.PendingInstruction);
        Assert.IsFalse(snapshot.LastCorrection?.RequiresCorrection == true);
    }

    [TestMethod]
    public void PlaybackLifecycle_RequiresExactPlaybackIdAndRejectsSecondStart()
    {
        var (readback, key) = Create();
        readback.SetPreviewInstruction(key, Instruction());

        var started = readback.StartPlayback(key);
        Assert.AreEqual(ReadbackPlaybackOperationStatus.Started, started.Status);
        Assert.IsFalse(string.IsNullOrEmpty(started.PlaybackId));

        var second = readback.StartPlayback(key);
        Assert.AreEqual(ReadbackPlaybackOperationStatus.PlaybackAlreadyActive, second.Status);

        var completed = readback.CompletePlayback(key, started.PlaybackId!);
        Assert.AreEqual(ReadbackPlaybackOperationStatus.Completed, completed.Status);
        Assert.AreEqual(ReadbackPlaybackStatus.Completed, readback.GetSnapshot(key)!.PlaybackStatus);

        var stale = readback.CompletePlayback(key, started.PlaybackId!);
        Assert.AreEqual(ReadbackPlaybackOperationStatus.PlaybackNotFound, stale.Status);
    }

    [TestMethod]
    public void PlaybackFailureAndCancel_AreExplicitStates()
    {
        var (readback, key) = Create();
        readback.SetPreviewInstruction(key, Instruction());

        var first = readback.StartPlayback(key);
        var failed = readback.FailPlayback(key, first.PlaybackId!, "合成器失败");
        Assert.AreEqual(ReadbackPlaybackOperationStatus.Failed, failed.Status);
        Assert.AreEqual(ReadbackPlaybackStatus.Failed, readback.GetSnapshot(key)!.PlaybackStatus);

        readback.SetPreviewInstruction(key, new ReadbackInstruction
        {
            Id = "readback-host-002", Callsign = "CCA1234", SpeedKnots = 180
        });
        var second = readback.StartPlayback(key);
        var cancelled = readback.CancelPlayback(key, second.PlaybackId!, "操作员取消");
        Assert.AreEqual(ReadbackPlaybackOperationStatus.Cancelled, cancelled.Status);
        Assert.AreEqual(ReadbackPlaybackStatus.Cancelled, readback.GetSnapshot(key)!.PlaybackStatus);
    }

    [TestMethod]
    public void TransferMode_IsConfigurableAndReportedInSnapshot()
    {
        var (readback, key) = Create();

        readback.ConfigureTransferMode(key, FrequencyTransferMode.Manual);

        var snapshot = readback.GetSnapshot(key)!;
        Assert.AreEqual(FrequencyTransferMode.Manual, snapshot.FrequencyTransferMode);
        Assert.IsFalse(snapshot.IsHandoffTransferAuthorized);
        Assert.IsNull(snapshot.PendingHandoffStation);
    }

    [TestMethod]
    public void ManualTransferAuthorization_WithoutPendingHandoff_IsRejected()
    {
        var (readback, key) = Create();
        readback.ConfigureTransferMode(key, FrequencyTransferMode.Manual);

        var result = readback.AuthorizeManualTransfer(key, HandoffTransferTrigger.ManualClick);

        Assert.AreEqual(HandoffTransferAuthorizationStatus.NoPendingHandoff, result.Status);
        Assert.IsFalse(result.IsAuthorized);
    }

    [TestMethod]
    public void MissingSession_MethodsFailLoudly()
    {
        var (readback, _) = Create();

        Assert.ThrowsException<InvalidOperationException>(
            () => readback.SetPreviewInstruction("missing", Instruction()));
        Assert.ThrowsException<InvalidOperationException>(
            () => readback.Dispatch("missing", ReadbackTrigger.Automatic));
        Assert.ThrowsException<InvalidOperationException>(
            () => readback.Verify("missing", "CCA1234"));
    }
}
