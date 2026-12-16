# ARCH-203 · 连续交接的离线推演

使用 [ARCH-202 连接表](ARCH_202_LINKS.csv) 和 [48 组事件](ARCH_203_CASES.csv) 复核[拟议时序](ARCH_203_HANDOFF.md)。在仓库根目录以 Python 3 常规模式运行下方只读片段，保留断言。无需联网或安装模拟器。

| 项目 | 2026-12-16 复核结果 |
|---|---|
| 直接连接 | 260 个节点、570 条有向边。66,770 个无直接边的异节点组合均拒绝直交 |
| 连续交接 | 枚举 A → B → C 且 A 与 C 不同的 4,364 条路径。每条使用三种复诵选择与两种转频选择，26,184 次推演均按顺序只提交两次 |
| 指定事件 | H01 至 H48 的最终状态、写备用次数、交换次数、提交次数及最后确认席位均符合表中预期 |
| 取消再试 | 同源同目的重新发起后，旧任务的确认与取消都未影响新任务 |
| 时间 | 六个合成时间样本覆盖新鲜度上下界和早于本次请求的情况 |

“无直接边”仍可能经其他节点到达。图测试只检验身份、方向和顺序。假设图上测试边满足其他条件，并额外用 allowed=False 检查拒绝路径。没有用测试图替代覆盖证据。

### 事件约定

- 表内 readback 表示当前方式的有效复诵已结束。voice 代表自动复诵完成，button 与 ptt 代表点击和按键复诵完成。模型仅处理完成事件，不执行语音识别、播放或硬件按键。
- source 表示活动在源且备用尚未就绪。preset 表示活动在源且备用已就绪。ready 表示写入后新读数已确认主备符合预期。guard 代表交换前独立复核通过。target 表示本次目标已通过最新活动读数核验。active_source 表示交换后终态仍为源。active_only 进入只读降级，click 和 key 是单次转频授权。
- old_target 用前一个请求编号送入回读。reordered 表示乱序样本。其余故障由表中场景描述，均作为已识别事件注入。故障判定、硬件在途写入、采样顺序检测和语音队列没有在模型中实现。
- blocked、reading、manual、standby、guarding、verifying 分别表示等待复诵、初读、人工操作、备用回读、交换前复核、活动确认。done 与 aborted 均为本次尝试的终态。aborted 只表示停止自动处理，用户可重新发起。次数统计命令发出，不能据此推断设备已执行。
- 片段不加载生产代码，也不属于 .NET 测试集。未测机模、真实 COM、SimConnect、频道冲突、导航覆盖或音频。语音模式和电台结果均为合成输入。

```python
import csv
from collections import defaultdict
from itertools import product
from pathlib import Path

def table(name):
    with (Path("docs") / name).open(encoding="utf-8", newline="") as f:
        return list(csv.DictReader(f))

links = table("ARCH_202_LINKS.csv")
edges = {(r["fromNodeId"], r["toNodeId"]) for r in links}
out = defaultdict(set)
for a, b in edges:
    out[a].add(b)
assert len(edges) == len(links) == 570 and len(out) == 260
assert all(a != b and b in out for a, b in edges)

# 每个节点代表一个不同的 Center 席位。合成事件不含频率数值。
class Trial:
    faults = set(("takeover other standby_changed active_source cancel replan phase "
                  "new_instruction disconnect stale wrong_com tune_fail swap_fail "
                  "timeout unavailable unsupported bad_time no_route").split())

    def __init__(self, start):
        self.active, self.token = start, 0
        self.state, self.done = "idle", []
        self.tunes = self.swaps = 0

    def begin(self, src, dst, mode, rb="voice", allowed=True):
        if self.state not in ("idle", "done", "aborted"):
            return False
        if self.active != src or src == dst or (src, dst) not in edges or not allowed:
            return False
        self.token += 1
        self.src, self.dst, self.rb = src, dst, rb
        self.state, self.authorized, self.capable = "blocked", mode == "auto", True
        return True

    def step(self, event, token):
        if token != self.token or self.state in ("idle", "done", "aborted"):
            return
        assert event in self.faults or event in ("reordered", "active_only", "target",
            "click", "key", "source", "preset", "ready", "guard", "voice", "button", "ptt")
        if event == "reordered":
            return
        if event in self.faults:
            self.state = "aborted"
            return
        if self.state == "blocked":
            if event == self.rb:
                self.state = "reading"
            return
        if event == "active_only":
            self.capable = False
            self.state = "manual"
        elif event == "target":
            self.active = self.dst
            self.done.append((self.token, self.src, self.dst))
            self.state = "done"
        elif event in ("click", "key") and self.state == "manual" and self.capable:
            self.state, self.authorized = "reading", True
        elif event in ("source", "preset") and self.state == "reading":
            if not (self.authorized and self.capable):
                self.state = "manual"
            elif event == "preset":
                self.state = "guarding"
            else:
                self.tunes += 1
                self.state = "standby"
        elif event == "ready" and self.state == "standby":
            self.state = "guarding"
        elif event == "guard" and self.state == "guarding":
            assert self.authorized and self.capable
            self.swaps += 1
            self.state = "verifying"

    def play(self, events):
        for e in events.split():
            if e == "old_target":
                self.step("target", self.token - 1)
            else:
                self.step("voice" if e == "readback" else e, self.token)

cases = table("ARCH_203_CASES.csv")
assert len(cases) == len({r["caseId"] for r in cases}) == 48
a, b, c = "CN-CITY-0005", "CN-CITY-0065", "CN-CITY-0035"
for row in cases:
    t = Trial(a)
    assert row["mode"] in ("auto", "manual")
    assert t.begin(a, b, row["mode"])
    t.play(row["events"])
    assert t.state == row["expectedState"], row
    assert (t.tunes, t.swaps, len(t.done)) == tuple(
        int(row[k]) for k in ("tunes", "swaps", "commits")), row
    assert t.active == (b if t.done else a), row

# 取消后重开相同目标。旧号即便同一目标也不能完成或终止新请求。
t = Trial(a)
assert t.begin(a, b, "auto")
t.play("readback preset guard cancel")
assert t.begin(a, b, "auto")
t.play("readback preset guard")
t.step("target", 1)
t.step("cancel", 1)
assert t.state == "verifying" and t.active == a and not t.done
t.step("target", 2)
assert t.done == [(2, a, b)]

def valid_time(start, sample, now):
    return start <= sample <= now + 1 and now - sample <= 10

# 合成秒数。取请求时间和新鲜度区间的交集。
for sample, ok in [(89.99, False), (90, True), (101, True), (101.01, False)]:
    assert valid_time(80, sample, 100) == ok
assert not valid_time(99, 98, 100)
assert valid_time(99, 99, 100)

# 不同起终点的连续两次交接。第二次插入上一次的迟到结果。
chains = [(x, y, z) for x, y in edges for z in out[y] if x != z]
assert len(chains) == 4364
missing = 0
for src, dst in product(out, repeat=2):
    if src != dst and (src, dst) not in edges:
        assert not Trial(src).begin(src, dst, "auto")
        missing += 1
assert missing == 66770
runs = 0
for x, y, z in chains:
    for rb, mode in product(("voice", "button", "ptt"), ("auto", "manual")):
        t = Trial(x)
        assert not t.begin(x, x, mode)
        assert not t.begin(y, z, mode)
        assert not t.begin(x, y, mode, allowed=False)
        for src, dst in [(x, y), (y, z)]:
            assert t.begin(src, dst, mode, rb)
            assert not t.begin(src, dst, mode, rb)
            t.play("source target")
            assert t.state == "blocked" and t.active == src
            t.step({"voice":"button", "button":"ptt", "ptt":"voice"}[rb], t.token)
            assert t.state == "blocked"
            t.step(rb, t.token)
            t.play("source")
            if mode == "manual":
                assert t.state == "manual" and t.tunes == len(t.done)
                t.play("click source")
            t.play("ready guard old_target")
            assert t.active == src and t.state == "verifying"
            t.play("target target")
        assert t.active == z and t.done == [(1, x, y), (2, y, z)]
        assert t.tunes == t.swaps == 2
        runs += 1
print("cases", len(cases), "missing edges", missing, "chains", len(chains), "mode runs", runs)
```
