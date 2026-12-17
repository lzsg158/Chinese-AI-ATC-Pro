## 2026-12-17 — R01.10 CI runner allocation diagnosis
- Follow-up inspection of GitHub Actions run `50071302586` shows both Ubuntu and Windows jobs completed as failures in about one second, with `runner_id=0`, empty `steps`, and no runner name. Earlier runs `50070388396` and `50064997349` show the same pattern.
- This is evidence that the GitHub Actions jobs did not reach their first workflow step; it is not evidence of a source build/test failure. The precise runner-start cause is not exposed by the available API response.
- CircleCI Windows acceptance still fails at job level; authenticated CircleCI step logs and artifacts are still required. No code fix or acceptance status is inferred from either CI system.

undefined