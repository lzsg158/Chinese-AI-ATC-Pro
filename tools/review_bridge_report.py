"""Read-only consistency check for BridgeMonitorCli JSONL. Never grants acceptance."""
import argparse
import json
import sys
from datetime import datetime, timedelta
from uuid import UUID


def require(ok, reason):
    if not ok:
        raise ValueError(reason)


def unique(pairs):
    result = dict(pairs)
    require(len(result) == len(pairs), "重复字段")
    return result


def invalid_number(_):
    raise ValueError("非法数值")


def integer(n, minimum=0):
    require(type(n) is int and minimum <= n < 2**64, "计数或序号非法")
    return n


def timestamp(s):
    require(isinstance(s, str), "时间格式错误")
    dt = datetime.fromisoformat(s[:-1] + "+00:00" if s.endswith("Z") else s)
    require(dt.utcoffset() == timedelta(0), "缺少 UTC 时间")
    return dt


def process_id(value):
    require(isinstance(value, str) and len(value) == 36 and UUID(value).int and str(UUID(value)) == value,
            "无效进程标识")
    return value


def review(stream):
    active = summary = started = previous = None
    seen, samples = set(), {}
    connected = fresh = ever_connected = False
    restarts = frames = losses = 0
    line = 0
    try:
        for line, raw in enumerate(stream, 1):
            require(summary is None, "摘要后仍有记录")
            row = json.loads(raw, object_pairs_hook=unique, parse_constant=invalid_number)
            require(isinstance(row, dict), "应为对象")
            kind = row["type"]
            now = timestamp(row["finishedAtUtc" if kind == "monitorSummary" else "timestampUtc"])
            require(previous is None or now >= previous, "时间倒退，需复核")
            previous = now
            if line == 1:
                require(kind == "monitorStarted" and row["mode"] == "read-only-no-scene-approval"
                        and row["bridgeExecutable"] == "YunjiSimConnect.exe", "启动记录不匹配")
                started = now
            elif kind == "supervisorState":
                pid = row["processInstance"]
                count = integer(row["restartCount"])
                require(count >= restarts, "重启计数倒退")
                if pid is not None:
                    process_id(pid)
                    require(pid == active or pid not in seen, "已退出进程再次出现")
                    seen.add(pid)
                connected, current = row["simConnectConnected"], row["telemetryFresh"]
                require(type(connected) is bool and type(current) is bool, "状态类型错误")
                require(not connected or pid is not None, "缺少已连接进程")
                require(not current or connected, "未连接却标记遥测新鲜")
                ever_connected |= connected
                losses += int(fresh and not current and active == pid)
                active, fresh, restarts = pid, current, count
            elif kind == "telemetryObserved":
                require(active and active == row["processInstance"] and connected and fresh,
                        "遥测与当前进程或连接状态不符")
                gen, seq = integer(row["generation"], 1), integer(row["sequence"], 1)
                old_gen, old_seq, _ = samples.get(active, (0, 0, 0))
                require(gen >= old_gen and seq > old_seq, "代次倒退或序号未递增")
                p = row["payload"]
                require(p["type"] == "telemetry" and p["source"] == "MSFS2024_SIMCONNECT"
                        and integer(p["seq"]) == seq and integer(p["generation"]) == gen,
                        "遥测来源或内外序号不符")
                for key, limit in (("lat", 90), ("lon", 180)):
                    require(type(p[key]) in (int, float) and abs(p[key]) <= limit, "坐标越界")
                samples[active] = (gen, seq, restarts)
                frames += 1
            elif kind in ("weatherObserved", "trafficObserved", "metarObserved"):
                require(active and row["observation"]["processInstance"] == active,
                        "附属观测进程不匹配")
            elif kind == "monitorSummary":
                summary = row
                require(timestamp(row["startedAtUtc"]) == started, "摘要起点不符")
                expected = dict(simConnectConnectedObserved=ever_connected,
                                freshTelemetryObserved=bool(frames),
                                bridgeProcessInstancesSeen=len(seen),
                                processInstancesWithTelemetry=len(samples),
                                bridgeProcessRecoveryObserved=restarts > 0 and len(samples) > 1,
                                evidenceStatus="simconnect_telemetry_observed" if frames else "not_verified")
                require(integer(row["bridgeProcessRestarts"]) == restarts, "重启计数需复核")
                for key, value in expected.items():
                    require(type(row[key]) is type(value) and row[key] == value, "摘要不符 " + key)
            else:
                raise ValueError("未知或重复事件")
        require(summary is not None, "报告为空或缺少结束摘要")
    except (KeyError, TypeError, ValueError, OverflowError, RecursionError) as exc:
        reason = str(exc) if type(exc) is ValueError else "记录结构或编码错误"
        raise ValueError(f"第 {line} 行附近：{reason}") from None

    counts = [item[2] for item in samples.values()]
    return dict(frames=frames, connectedObserved=ever_connected, restarts=restarts,
                freshToUnavailable=losses,
                telemetryAcrossRestart=len(counts) > 1 and counts[-1] > counts[0],
                liveAcceptance="not_assessed")


def main():
    parser = argparse.ArgumentParser(description="只读核对 Bridge JSONL，不判定实机验收")
    parser.add_argument("report")
    args = parser.parse_args()
    try:
        with open(args.report, "rb") as stream:
            result = review(stream)
    except (OSError, ValueError) as exc:
        print("报告无法读取" if isinstance(exc, OSError) else str(exc), file=sys.stderr)
        return 1
    print(json.dumps(result))
    return 0 if result["frames"] else 2


if __name__ == "__main__":
    sys.exit(main())
