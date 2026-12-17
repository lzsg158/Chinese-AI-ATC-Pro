

## 2026-12-17 · R01.10 secondary CI runner diagnosis

- GitHub Actions run `50071302586`: both `build-and-test` (ubuntu-latest) and `simulation-pilot-windows` (windows-latest) ended in failure about one second after start. GitHub API reports `runner_id=0`, empty `steps`, and no runner name for both jobs.
- Earlier fallback runs `50070388396` and `50064997349` show the same no-runner/no-steps pattern.
- Conclusion limited to available evidence: GitHub Actions did not reach the first workflow step. The specific cause (for example runner provisioning, Actions policy, or billing/usage restriction) is not confirmed; do not claim one without the detailed check-run failure message.
- This does not diagnose the separate CircleCI Windows job. CircleCI job-level status is failure, but the authenticated failure report and artifacts remain inaccessible through the current GitHub-only connection.
- R01.10 remains 🔄. No source-code change, task checkbox, or formal progress count is made on the basis of these runner-start failures.
undefined