using System.Globalization;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

/// <summary>PC-14 entry integration: Bridge telemetry -> record/landing/replay.</summary>
[TestClass]
public sealed class HostFlightRecordLinkageTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

    private sealed class Rig : IDisposable
    {
        public string Directory { get; } = Path.Combine(
            Path.GetTempPath(), "atc-pc14-" + Guid.NewGuid().ToString("N"));
        public DateTimeOffset Now = Start;
        public HostCrewEventRecorder Recorder { get; }
        public HostFlightRecordLinkage Linkage { get; }

        public Rig()
        {
            System.IO.Directory.CreateDirectory(Directory);
            Recorder = new HostCrewEventRecorder(Directory, utcClock: () => Now);
            Linkage = new HostFlightRecordLinkage(Recorder);
        }

        public HostFlightRecordLinkageResult Feed(
            double atSeconds, bool onGround, double groundSpeed = 120,
            double verticalFpm = -600, string flightId = "flight-1",
            string callsign = "CCA1234", FlightPhase phase = FlightPhase.Approach,
            bool auto = true, double ageSeconds = 0, string? json = null)
        {
            Now = Start.AddSeconds(atSeconds);
            return Linkage.Observe(flightId, callsign, phase,
                json ?? Telemetry(onGround, groundSpeed, verticalFpm),
                Now, TimeSpan.FromSeconds(ageSeconds), auto);
        }

        public void Dispose()
        {
            if (Recorder.IsRecording)
                Recorder.End();
            System.IO.Directory.Delete(Directory, recursive: true);
        }
    }

    private static string Telemetry(bool onGround, double groundSpeed, double verticalFpm,
        bool paused = false) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{{\"lat\":30,\"lon\":120,\"altitudeFt\":500,\"groundSpeedKt\":{groundSpeed},\"verticalFpm\":{verticalFpm},\"headingDeg\":90,\"aglFt\":200,\"onGround\":{(onGround ? "true" : "false")},\"paused\":{(paused ? "true" : "false")}}}");

    [TestMethod]
    public void FreshTelemetry_AutoStartsRecordsThrottles_TouchdownAnalyzesWithMissingAnnotations()
    {
        using var rig = new Rig();
        var first = rig.Feed(0, onGround: false);
        Assert.AreEqual(HostFlightRecordLinkageStatus.Recorded, first.Status);
        Assert.IsTrue(first.AutoStarted);
        Assert.IsTrue(rig.Recorder.IsRecordingFlight("flight-1"));
        Assert.IsNull(first.RecordedEvent!.IndicatedAirspeedKnots,
            "Bridge has no IAS; it must stay missing, never 0 or ground speed");

        var throttled = rig.Feed(0.5, onGround: false);
        Assert.AreEqual(HostFlightRecordLinkageStatus.Throttled, throttled.Status);

        Assert.AreEqual(HostFlightRecordLinkageStatus.Recorded,
            rig.Feed(2, onGround: false, verticalFpm: -500).Status);
        var touchdown = rig.Feed(3, onGround: true, groundSpeed: 125, verticalFpm: -100,
            phase: FlightPhase.Landing);
        Assert.AreEqual(HostFlightRecordLinkageStatus.TouchdownAnalyzed, touchdown.Status);
        Assert.IsNotNull(touchdown.LandingReport);
        Assert.AreEqual(1, touchdown.LandingReport!.Touchdowns.Count);
        var metrics = touchdown.LandingReport.Touchdowns[0].Metrics;
        Assert.AreEqual(LandingMetricAvailability.Available,
            metrics.Single(m => m.Kind == LandingMetricKind.VerticalSpeedFpm).Availability);
        Assert.AreEqual(LandingMetricAvailability.Missing,
            metrics.Single(m => m.Kind == LandingMetricKind.PitchDegrees).Availability);
        Assert.AreEqual(LandingMetricAvailability.Missing,
            metrics.Single(m => m.Kind == LandingMetricKind.GearDown).Availability);
        Assert.IsTrue(touchdown.MissingAnnotations.Any(a => a.Contains("表速")));
        Assert.IsTrue(touchdown.MissingAnnotations.Any(a => a.Contains("跑道几何")));
        Assert.IsTrue(touchdown.MissingAnnotations.Any(a => a.Contains("评分")));

        // Same ground state does not re-trigger analysis.
        var rollout = rig.Feed(4, onGround: true, groundSpeed: 80, verticalFpm: 0,
            phase: FlightPhase.Landing);
        Assert.AreEqual(HostFlightRecordLinkageStatus.Recorded, rollout.Status);
        Assert.IsNull(rollout.LandingReport);
    }

    [TestMethod]
    public void StalePausedAndMissingTelemetry_FailClosedNoAutoStart()
    {
        using var rig = new Rig();
        Assert.AreEqual(HostFlightRecordLinkageStatus.RejectedTelemetry,
            rig.Feed(0, onGround: false, ageSeconds: 60).Status);
        Assert.AreEqual(HostFlightRecordLinkageStatus.RejectedTelemetry,
            rig.Feed(1, onGround: false, json: Telemetry(false, 120, -600, paused: true)).Status);
        Assert.AreEqual(HostFlightRecordLinkageStatus.RejectedTelemetry,
            rig.Feed(2, onGround: false, json: "{\"lat\":30}").Status);
        Assert.AreEqual(HostFlightRecordLinkageStatus.RejectedTelemetry,
            rig.Feed(3, onGround: false, json: null, callsign: "").Status);
        Assert.IsFalse(rig.Recorder.IsRecording);
        Assert.AreEqual(0, System.IO.Directory.GetFiles(rig.Directory, "*.jsonl").Length);
    }

    [TestMethod]
    public void DisabledManualOtherFlightAndManualStop_AreRespected()
    {
        using var rig = new Rig();
        Assert.AreEqual(HostFlightRecordLinkageStatus.Disabled,
            rig.Feed(0, onGround: true, auto: false).Status);
        Assert.IsFalse(rig.Recorder.IsRecording);

        // Manual recording of another flight is never hijacked.
        rig.Recorder.Begin("manual-1", "CCA9999");
        Assert.AreEqual(HostFlightRecordLinkageStatus.RecorderBusyOtherFlight,
            rig.Feed(1, onGround: true).Status);
        Assert.IsTrue(rig.Recorder.IsRecordingFlight("manual-1"));
        rig.Recorder.End();

        // Auto-start, then operator stops: no silent restart for this flight.
        Assert.IsTrue(rig.Feed(2, onGround: true).AutoStarted);
        rig.Recorder.End();
        Assert.AreEqual(HostFlightRecordLinkageStatus.SuppressedAfterManualStop,
            rig.Feed(3, onGround: true).Status);
        Assert.IsFalse(rig.Recorder.IsRecording);

        // Flight/process change (Finish) clears suppression.
        rig.Linkage.Finish();
        Assert.IsTrue(rig.Feed(4, onGround: true).AutoStarted);
    }

    [TestMethod]
    public void WideEvidenceGap_TouchdownNotInferred_MissingAnnotated()
    {
        using var rig = new Rig();
        Assert.AreEqual(HostFlightRecordLinkageStatus.Recorded,
            rig.Feed(0, onGround: false).Status);
        var gap = rig.Feed(30, onGround: true, phase: FlightPhase.Landing);
        Assert.AreEqual(HostFlightRecordLinkageStatus.TouchdownEvidenceGap, gap.Status);
        Assert.IsNull(gap.LandingReport);
        Assert.IsNotNull(gap.RecordedEvent, "the transition itself is still recorded");
        Assert.IsTrue(gap.MissingAnnotations.Any(a => a.Contains("未推断为接地")));
        Assert.IsNull(rig.Linkage.LastLandingReport);
    }

    [TestMethod]
    public void Finish_EndsAutoRecordingBuildsReplayTimeline_ManualRecordingLeftRunning()
    {
        using var rig = new Rig();
        rig.Feed(0, onGround: false);
        rig.Feed(2, onGround: false, verticalFpm: -500);
        rig.Feed(3, onGround: true, phase: FlightPhase.Landing);
        var finished = rig.Linkage.Finish();
        Assert.IsTrue(finished.EndedAutoRecording);
        Assert.IsFalse(rig.Recorder.IsRecording);
        Assert.IsNotNull(finished.Timeline);
        Assert.AreEqual("flight-1", finished.Timeline!.FlightId);
        Assert.IsTrue(finished.Timeline.Events.Any(
            e => e.Type == FlightRecordEventType.FlightStarted));
        Assert.IsTrue(finished.Timeline.Events.Any(
            e => e.Type == FlightRecordEventType.FlightEnded));
        Assert.AreEqual(0, finished.Timeline.Breakpoints.Count);
        Assert.IsNotNull(finished.LandingReport);
        Assert.IsTrue(finished.MissingAnnotations.Count > 0);

        // Manual recording: linkage records into it but Finish must not end it.
        rig.Recorder.Begin("flight-2", "CCA1234");
        var manual = rig.Feed(10, onGround: true, flightId: "flight-2",
            phase: FlightPhase.Parked);
        Assert.AreEqual(HostFlightRecordLinkageStatus.Recorded, manual.Status);
        Assert.IsFalse(manual.AutoStarted);
        var manualFinish = rig.Linkage.Finish();
        Assert.IsFalse(manualFinish.EndedAutoRecording);
        Assert.IsTrue(rig.Recorder.IsRecordingFlight("flight-2"));
    }

    [TestMethod]
    public void CallsignMismatchNotWritten_GroundOnlyNeverAnalyzesLanding()
    {
        using var rig = new Rig();
        rig.Recorder.Begin("flight-1", "CCA1234");
        var mismatch = rig.Feed(0, onGround: false, callsign: "CCA5678");
        Assert.AreEqual(HostFlightRecordLinkageStatus.CallsignMismatch, mismatch.Status);
        Assert.AreEqual(1, rig.Recorder.Snapshot().Count,
            "only FlightStarted; mismatched telemetry must not be written");
        rig.Recorder.End();
        rig.Linkage.Finish();

        var parked = rig.Feed(5, onGround: true, groundSpeed: 0, verticalFpm: 0,
            flightId: "flight-3", phase: FlightPhase.Parked);
        Assert.AreEqual(HostFlightRecordLinkageStatus.Recorded, parked.Status);
        Assert.IsNull(parked.LandingReport);
        Assert.IsNull(rig.Linkage.LastLandingReport);
    }
}
