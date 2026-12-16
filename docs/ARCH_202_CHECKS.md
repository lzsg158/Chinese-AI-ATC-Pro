# ARCH-202 · 离线复核记录

基于 [网络设计草案](ARCH_202_NETWORK.md) 的 2026-12-16 快照。两份表格不含频率或设施标识。下方为设计评审用的只读复核片段，在仓库根目录使用普通 Python 3 解释器运行，须开启断言。使用标准库，不依赖 MSFS 或第三方数据。目录或草案版本变更后重新评审预期数字。

| 检查 | 本轮结果 |
|---|---|
| 目录与候选 | 270 个唯一目录键，88 条既有候选关系全部保留。260 个节点，31 个汇接节点 |
| 有向图 | 570 条边。67,340 个不同起终点组合可达，最远最短路径 10 跳 |
| 单对连接失效 | 285 次删除双向连接测试。229 次本地连接断开导致孤立，56 次汇接连接断开后仍连通 |
| 错误样本 | 删除机场、重复机场、改动原候选、无效汇接、重复边、缺反向边、未知端点、自环均被检出 |
| 并席 | 270 × 3 组集合推演，三套方案的机场通信组分别为 1,620、1,350、1,080，样例跨组次数分别为 9、7、6 |

本复核只验证静态数据关系和样例规则。未验证命名的地理准确性、真实通航、频道分配、Core 运行行为或实机兼容性。双向要求仅用于本轮连通性样例。将来的单向运行路线需单独评审方向。以下检查独立于 .NET CI。

```python
import csv, json
from collections import Counter, defaultdict, deque
from pathlib import Path

def read_csv(name):
    with Path('docs/ARCH_202_' + name + '.csv').open(encoding='utf-8', newline='') as f:
        return list(csv.reader(f))[1:]

def read_data(name, key):
    return json.loads(Path('data/' + name + '.json').read_text(encoding='utf-8'))[key]

airports = {r['id']: (r['airportName'], r['provinceOrMunicipality'])
            for r in read_data('airport-catalog', 'airportRecords')}
seeds = {i: (c['id'], c['displayName'])
         for c in read_data('city-node-candidates', 'candidates')
         for i in c['seedAirportRecordIds']}
rows, links = read_csv('AIRPORTS'), read_csv('LINKS')

def reach(graph, start, blocked=()):
    dist, todo = {start: 0}, deque([start])
    while todo:
        u = todo.popleft()
        for v in graph[u]:
            if v not in dist and (u, v) not in blocked:
                dist[v] = dist[u] + 1
                todo.append(v)
    return dist

def inspect(rows, links):
    assert len(rows) == len(airports) == 270 and {r[0] for r in rows} == set(airports)
    assert len(seeds) == 88 and len(set(seeds.values())) == 85
    hubs, nodes, labels = {}, {}, {}
    for i, title, group, node, label, source, hub in rows:
        assert airports[i] == (title, group)
        assert source == ('seed' if i in seeds else 'proposal')
        if source == 'seed':
            assert seeds[i] == (node, label)
        else:
            assert label and label in title
        assert hubs.setdefault(group, hub) == hub
        assert nodes.setdefault(node, (group, label)) == (group, label)
        assert labels.setdefault((group, label), node) == node
    assert len(hubs) == 31 and len(nodes) == 260
    assert Counter(Counter(r[3] for r in rows).values()) == {1: 250, 2: 10}
    assert all(h in nodes and nodes[h][0] == g for g, h in hubs.items())
    pairs = {(u, v): k for u, v, k in links}
    assert len(pairs) == len(links)
    assert Counter(pairs.values()) == {'local': 458, 'backbone': 112}
    graph = defaultdict(set)
    for (u, v), k in pairs.items():
        assert u in nodes and v in nodes and u != v and pairs.get((v, u)) == k
        if k == 'backbone':
            assert u in hubs.values() and v in hubs.values()
        else:
            assert nodes[u][0] == nodes[v][0] and hubs[nodes[u][0]] in (u, v)
        graph[u].add(v)
    distances = [reach(graph, u) for u in nodes]
    assert all(len(d) == len(nodes) for d in distances)
    bridges = Counter(k for (u, v), k in pairs.items()
                      if u < v and len(reach(graph, u, {(u, v), (v, u)})) != len(nodes))
    assert bridges == {'local': 229}
    print(sum(len(d)-1 for d in distances), max(max(d.values()) for d in distances), bridges)

inspect(rows, links)
bad = [
    (rows[:-1], links),
    (rows[:-1] + [rows[0]], links),
    ([r[:3] + ['BAD'] + r[4:] if r[5]=='seed' else r for r in rows], links),
    ([r[:-1] + ['BAD'] if r[2]=='北京' else r for r in rows], links),
    (rows, links + [links[0]]),
    (rows, links[1:]),
    (rows, [['BAD', links[0][1], 'local'], [links[0][1], 'BAD', 'local']] + links[2:]),
    (rows, [[links[0][0], links[0][0], 'local']] + links[1:])
]
for index, (a, b) in enumerate(bad):
    try:
        inspect(a, b)
    except AssertionError:
        continue
    raise RuntimeError(index)
print('rejected', len(bad))

# 仅检验三种分组的集合关系和模拟调谐次数，不调用 Core 或无线电。
roles = 'DEL APRON GND TWR DEP APP'.split()
flow = 'DEL APRON GND TWR DEP ACC APP TWR GND APRON'.split()
for merged, groups, retunes in [([], 6, 9), (['APRON'], 5, 7), (['DEL','APRON'], 4, 6)]:
    all_groups = set()
    for airport, _, _, node, *_ in rows:
        owners = {r: (airport, 'GND' if r in merged else r) for r in roles}
        assert len(set(owners.values())) == groups
        all_groups.update(owners.values())
        owners['ACC'] = (node, 'ACC')
        assert sum(owners[a] != owners[b] for a, b in zip(flow, flow[1:])) == retunes
    assert len(all_groups) == groups * len(rows)
    print(groups, len(all_groups), retunes)
```
