using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class SpeechTranscriptTurnGateTests
{
    [TestMethod]
    public void MandarinNormalizerRewritesAviationDigitsAndKeepsRaw()
    {
        var result = MandarinAviationTextNormalizer.Normalize("国航幺两拐 洞五 幺两三点五");

        Assert.AreEqual("国航幺两拐 洞五 幺两三点五", result.RawText);
        Assert.AreEqual("国航127 05 123.5", result.NormalizedText);
        Assert.IsFalse(result.RequiresManualReview);
    }

    [TestMethod]
    public void MandarinNormalizerFlagsResidualChineseNumeralsAndEmptyText()
    {
        var withNumeral = MandarinAviationTextNormalizer.Normalize("高度一千二百");
        var empty = MandarinAviationTextNormalizer.Normalize("  ");

        Assert.IsTrue(withNumeral.RequiresManualReview);
        CollectionAssert.Contains(withNumeral.Warnings.ToArray(), "NUMERAL_UNIT_REQUIRES_REVIEW");
        Assert.IsTrue(empty.RequiresManualReview);
        CollectionAssert.Contains(empty.Warnings.ToArray(), "TRANSCRIPT_EMPTY");
    }

    [TestMethod]
    public void PartialSubtitleIsNeverReturnedAsFinalText()
    {
        var gate = new SpeechTranscriptTurnGate();
        var generation = gate.BeginTurn("ptt-1");

        var partial = gate.AcceptPartial("ptt-1", generation, "国航幺两");
        var final = gate.AcceptFinal("ptt-1", generation, "国航幺两拐", 0.95);

        Assert.AreEqual(SpeechTranscriptUpdateStatus.PartialAccepted, partial.Status);
        Assert.AreEqual("国航幺两", partial.PartialText);
        Assert.IsNull(partial.FinalNormalizedText);
        Assert.AreEqual(SpeechTranscriptUpdateStatus.FinalAccepted, final.Status);
        Assert.AreEqual("国航幺两拐", final.FinalRawText);
        Assert.AreEqual("国航127", final.FinalNormalizedText);
        Assert.IsNull(gate.CurrentPartial);
        Assert.IsNull(gate.ActiveTurnId);
    }

    [TestMethod]
    public void CancelRejectsLateFinalAndPartial()
    {
        var gate = new SpeechTranscriptTurnGate();
        var generation = gate.BeginTurn("ptt-2");
        gate.Cancel();

        var lateFinal = gate.AcceptFinal("ptt-2", generation, "国航127", 0.99);
        var latePartial = gate.AcceptPartial("ptt-2", generation, "国航1");

        Assert.AreEqual(SpeechTranscriptUpdateStatus.RejectedNoActiveTurn, lateFinal.Status);
        Assert.AreEqual(SpeechTranscriptUpdateStatus.RejectedNoActiveTurn, latePartial.Status);
    }

    [TestMethod]
    public void DisconnectAndNewTurnRejectStaleGenerations()
    {
        var gate = new SpeechTranscriptTurnGate();
        var first = gate.BeginTurn("ptt-3");
        gate.MarkDisconnected();
        var second = gate.BeginTurn("ptt-4");

        var stale = gate.AcceptPartial("ptt-3", first, "旧文字");
        var current = gate.AcceptFinal("ptt-4", second, "东航拐拐", 0.95);

        Assert.AreEqual(SpeechTranscriptUpdateStatus.RejectedTurnMismatch, stale.Status);
        Assert.AreEqual(SpeechTranscriptUpdateStatus.FinalAccepted, current.Status);
        Assert.AreEqual("东航77", current.FinalNormalizedText);
    }

    [TestMethod]
    public void LowConfidenceFinalRequiresManualReview()
    {
        var gate = new SpeechTranscriptTurnGate();
        var generation = gate.BeginTurn("ptt-5");

        var result = gate.AcceptFinal("ptt-5", generation, "国航幺两拐", 0.4);

        Assert.AreEqual(SpeechTranscriptUpdateStatus.FinalRequiresManualReview, result.Status);
        Assert.IsTrue(result.RequiresManualReview);
        Assert.AreEqual("国航127", result.FinalNormalizedText);
    }

    [TestMethod]
    public void InvalidConfidenceAndMismatchedTurnAreRejected()
    {
        var gate = new SpeechTranscriptTurnGate();
        var generation = gate.BeginTurn("ptt-6");

        var badConfidence = gate.AcceptFinal("ptt-6", generation, "国航1", 1.1);
        var mismatch = gate.AcceptFinal("ptt-x", generation, "国航1", 0.9);
        var stillActive = gate.AcceptFinal("ptt-6", generation, "国航1", 0.9);

        Assert.AreEqual(SpeechTranscriptUpdateStatus.RejectedInvalidConfidence, badConfidence.Status);
        Assert.AreEqual(SpeechTranscriptUpdateStatus.RejectedTurnMismatch, mismatch.Status);
        Assert.AreEqual(SpeechTranscriptUpdateStatus.FinalAccepted, stillActive.Status);
    }
}
