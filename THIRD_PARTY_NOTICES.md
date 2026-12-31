# 开源许可与源码来源 / Open source notices

Chinese AI ATC Pro 的项目程序采用 **GNU Affero General Public License v3.0 or later (AGPL-3.0-or-later)**，详见 `LICENSE`。本项目为飞行模拟娱乐用途，按许可证提供，不作担保。适用范围是项目有权授权的程序及其派生作品；第三方商标、独立数据、SDK 与依赖仍由各自权利人及其许可证约束，不据此获得额外授权。

项目对应源码、修改及构建脚本：https://github.com/lzsg158/Chinese-AI-ATC-Pro 。发行包的 `SOURCE.txt` 标注其精确发布提交与对应源码地址。接收者享有 AGPL 所规定的使用、修改和再分发权利。云服务账号及收费本身不改变这些程序许可权利。

## LocalTC — imported and adapted portions

- Upstream: https://github.com/duckiest428/LocalTC
- Copyright: LocalTC authors and contributors (`duckiest428`).
- Upstream revision: `217479b62e18241f15a4b31107f39654c029a858`.
- Upstream license: AGPL-3.0-or-later, as declared in `pyproject.toml`; complete [license text](https://github.com/duckiest428/LocalTC/blob/217479b62e18241f15a4b31107f39654c029a858/LICENSE) included in `LICENSE`.
- 2026-12-31 modifications/port: `src/localtc/sim_bridge/facilities.py` (`plausible_ident`), `src/localtc/sim_bridge/simconnect_source.py` (nearby ranking and on-demand duplicate request handling), `src/localtc/airports/__init__.py` (`AirportCache`), `src/localtc/app.py` (cache publication). Adapted to `LocalTcAirportCandidates.cs` and `LocalTcAirportFacilityCache.cs`; the cache is bounded, session-only and validated against the existing C# native Bridge protocol, not a disk import or prebuilt airport list. The project retains original frequency plans and UI. No upstream map images, scenery, real frequency lists, audio assets, or model weights are incorporated.

Other investigated projects (StormATC, OpenFrequency, WilcoATC, BlueSky) are not incorporated in this batch.

### LocalTC terminal procedures (2026-12-31)
- Same pinned LocalTC revision as above, `src/localtc/atc_core/procedures.py`: adapted `_same_sid`, `_revision` and runway matching to C# in `LocalTcProcedureCompatibility.cs`.
- Candidate matching is intentionally stricter: no ambiguous automatic selection or silent substitution of the OFP; coordinate/order comparison and SDK tree validation are new project code. All data are queried from the installed simulator at runtime.

## WilcoATC — final approach geometry adaptation
- Upstream: https://github.com/GGTNT/WilcoATC (source reference: `wilcoatc/atc/final.py` at `b793f1359b7b87a244b876ecd538b1bb382b57e3`).
- Copyright: WilcoATC authors and contributors. AGPL-3.0, see LICENSE.
- Adapted in `WilcoFinalApproach.cs`: reciprocal-bearing approach cone, course alignment, distance; simulator runway start/center and fresh ownship heading are the inputs. The existing independent operational clearance gate, not upstream geometry, decides authorization.
