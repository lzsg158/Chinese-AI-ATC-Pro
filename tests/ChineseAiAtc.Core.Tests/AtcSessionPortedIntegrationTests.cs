using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AtcSessionPortedIntegrationTests
{
    private static AtcSession NewSession()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        Assert.IsTrue(session.TrySetInitialFlightState(FlightPhase.Parked, AtcStation.ClearanceDelivery));
        return session;
    }

    [TestMethod]
    public void EnglishProgressiveTaxiFallsBackToRequestTaxi()
    {
        var session = NewSession();
        var response = session.ProcessPilotMessage("CCA1234 request progressive taxi");
        Assert.AreEqual(AtcIntent.RequestTaxi, response.RecognizedIntent);
    }

    [TestMethod]
    public void ChineseParsingIsNotReplacedByEnglishFallback()
    {
        var session = NewSession();
        var response = session.ProcessPilotMessage("CCA1234 申请推出");
        Assert.AreEqual(AtcIntent.RequestPushback, response.RecognizedIntent);
    }

    [TestMethod]
    public void EvaluateReadbackReportsNoPendingInstruction()
    {
        var session = NewSession();
        var evaluation = session.EvaluateReadback("跑道 36L");
        Assert.AreEqual(ReadbackStatus.NoPendingInstruction, evaluation.Status);
        Assert.IsFalse(evaluation.IsAccepted);
    }

    [TestMethod]
    public void EvaluateReadbackReturnsItemOutcomes()
    {
        var session = NewSession();
        session.SetPendingReadbackInstruction(new ReadbackInstruction
        {
            Id = "RB-1",
            Callsign = "CCA1234",
            Runway = "36L",
            AltitudeFeet = 9000,
        });

        var correct = session.EvaluateReadback("CCA1234 跑道 36L 高度 9000 英尺", ReadbackStrictness.Standard);
        Assert.AreEqual(ReadbackStatus.Correct, correct.Status);
        Assert.IsTrue(correct.IsAccepted);
        Assert.IsTrue(correct.Items.Any(item => item.Kind == ReadbackItemKind.Runway && item.Outcome == ReadbackItemOutcome.Correct));

        var wrong = session.EvaluateReadback("CCA1234 跑道 18R 高度 9000 英尺", ReadbackStrictness.Standard);
        Assert.AreEqual(ReadbackStatus.Incorrect, wrong.Status);
        Assert.IsFalse(wrong.IsAccepted);
    }
}
