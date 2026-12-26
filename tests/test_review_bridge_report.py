"""Synthetic BridgeMonitorCli records only. No simulator or external services."""
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
from review_bridge_report import review

A = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"
B = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"
T = "2026-12-18T00:00:00.1234567+00:00"


def state(pid=A, restart=0, fresh=True):
    return dict(type="supervisorState", timestampUtc=T, processInstance=pid,
                simConnectConnected=pid is not None, telemetryFresh=fresh, restartCount=restart)


def frame(pid=A, seq=1, gen=1, paused=False, sim_rate=1.0):
    return dict(type="telemetryObserved", timestampUtc=T, processInstance=pid,
                generation=gen, sequence=seq, payload=dict(type="telemetry", seq=seq,
                generation=gen, source="MSFS2024_SIMCONNECT", lat=0, lon=0,
                paused=paused, simRate=sim_rate))


def report():
    return [dict(type="monitorStarted", timestampUtc=T, mode="read-only-no-scene-approval",
                 bridgeExecutable="ChineseAiAtcBridge.exe"), state(), frame(),
            dict(type="monitorSummary", startedAtUtc=T, finishedAtUtc=T,
                 simConnectConnectedObserved=True, freshTelemetryObserved=True,
                 bridgeProcessInstancesSeen=1, processInstancesWithTelemetry=1,
                 bridgeProcessRestarts=0, bridgeProcessRecoveryObserved=False,
                 evidenceStatus="simconnect_telemetry_observed", reportPath="private-path")]


def encode(rows):
    return [json.dumps(row) + "\n" for row in rows]


class Review(unittest.TestCase):
    def test_restart(self):
        rows = report()
        rows[-1].update(bridgeProcessInstancesSeen=2, processInstancesWithTelemetry=2,
                        bridgeProcessRestarts=1, bridgeProcessRecoveryObserved=True)
        rows[-1:-1] = [state(None, 1, False), state(B, 1), frame(B)]
        result = review(encode(rows))
        self.assertTrue(result["telemetryAcrossRestart"])
        self.assertEqual(result["liveAcceptance"], "not_assessed")
        rows[-2] = frame(A, 2)
        with self.assertRaises(ValueError):
            review(encode(rows))

    def test_dropout_and_resumption(self):
        rows = report()
        rows[-1:-1] = [state(fresh=False), state(), frame(seq=3, gen=2)]
        result = review(encode(rows))
        self.assertEqual(result["freshToUnavailable"], 1)
        self.assertFalse(result["telemetryAcrossRestart"])

    def test_order(self):
        for extra in ([frame()], [state(fresh=False), frame(seq=2)],
                      [frame(seq=2, gen=2), frame(seq=3)], [state(B, 1), state(A, 1)]):
            rows = report()
            rows[-1:-1] = extra
            with self.subTest(extra=extra), self.assertRaises(ValueError):
                review(encode(rows))

    def test_auxiliary(self):
        for kind in ("trafficObserved", "weatherObserved", "metarObserved"):
            rows = report()
            rows.insert(-1, dict(type=kind, timestampUtc=T, observation=dict(processInstance=A)))
            self.assertEqual(review(encode(rows))["frames"], 1)
            rows[-2]["observation"]["processInstance"] = B
            with self.assertRaises(ValueError):
                review(encode(rows))

    def test_pause_resume_evidence(self):
        rows = report()
        rows[-1:-1] = [frame(seq=2, paused=True), frame(seq=3, paused=False)]
        result = review(encode(rows))
        self.assertEqual(result["pausedFrames"], 1)
        self.assertEqual(result["runningFrames"], 2)
        self.assertEqual(result["unknownPauseFrames"], 0)
        self.assertEqual(result["pauseTransitions"], 2)
        self.assertTrue(result["pausedThenResumed"])
        self.assertEqual(result["generationTransitions"], 0)
        self.assertEqual(result["liveAcceptance"], "not_assessed")

    def test_pause_and_generation_evidence(self):
        rows = report()
        rows[-1:-1] = [frame(seq=2, gen=2, paused=None, sim_rate=None)]
        result = review(encode(rows))
        self.assertEqual(result["generationTransitions"], 1)
        self.assertEqual(result["unknownPauseFrames"], 1)
        self.assertEqual(result["pauseTransitions"], 0)

    def test_pause_state_is_per_bridge_process(self):
        rows = report()
        rows[2] = frame(seq=1, paused=True)
        rows[-1].update(bridgeProcessInstancesSeen=2, processInstancesWithTelemetry=2,
                        bridgeProcessRestarts=1, bridgeProcessRecoveryObserved=True)
        rows[-1:-1] = [state(None, 1, False), state(B, 1), frame(B, paused=False)]
        result = review(encode(rows))
        self.assertEqual(result["pausedFrames"], 1)
        self.assertEqual(result["runningFrames"], 1)
        self.assertEqual(result["pauseTransitions"], 0)
        self.assertFalse(result["pausedThenResumed"])
        self.assertTrue(result["telemetryAcrossRestart"])

    def test_invalid_payload(self):
        for patch in (dict(lat=True), dict(lon=181), dict(lat=float("nan")),
                      dict(source="other"), dict(seq=2), dict(generation=False),
                      dict(paused="false"), dict(paused=0), dict(simRate="1"),
                      dict(simRate=True), dict(simRate=-1), dict(simRate=float("inf"))):
            rows = report()
            rows[2]["payload"].update(patch)
            with self.subTest(patch=patch), self.assertRaises(ValueError):
                review(encode(rows))
        for field in ("paused", "simRate"):
            rows = report()
            del rows[2]["payload"][field]
            with self.subTest(missing=field), self.assertRaises(ValueError):
                review(encode(rows))

    def test_bad_envelopes(self):
        lines = encode(report())
        for bad in ([], lines[1:], lines[:-1], lines + lines, lines + ["{"],
                    ['{"type":"x","type":"y"}'], [b"\xff"], lines[:1] + lines[-1:]):
            with self.assertRaises(ValueError):
                review(bad)

    def test_summary(self):
        for change in (dict(freshTelemetryObserved=1), dict(bridgeProcessRestarts=1),
                       dict(bridgeProcessRecoveryObserved=True), dict(startedAtUtc="2026-01-01")):
            rows = report()
            rows[-1].update(change)
            with self.assertRaises(ValueError):
                review(encode(rows))

    def test_cli(self):
        rows = report()
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "private-path.jsonl"
            for code in (0, 2, 1):
                if code == 2:
                    rows[1:3] = [state(fresh=False)]
                    rows[-1].update(freshTelemetryObserved=False, processInstancesWithTelemetry=0,
                                    evidenceStatus="not_verified")
                if code == 1:
                    rows.pop()
                path.write_text("".join(encode(rows)), encoding="utf-8")
                run = subprocess.run([sys.executable, str(ROOT / "tools/review_bridge_report.py"),
                                      str(path)], capture_output=True)
                self.assertEqual(run.returncode, code, run.stderr)
                self.assertNotIn(b"private-path", run.stdout + run.stderr)


if __name__ == "__main__":
    unittest.main()
