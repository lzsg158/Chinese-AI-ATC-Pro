

## R01.10 · GitHub Actions runner did not start

- Run `50071302586` has two failed jobs: `build-and-test` on `ubuntu-latest` and `simulation-pilot-windows` on `windows-latest`.
- Both jobs have `runner_id=0`, an empty `steps` array, and no runner name; they completed roughly one second after starting. Runs `50070388396` and `50064997349` exhibit the same pattern.
- Therefore no build/test command is evidenced as having run in those GitHub Actions jobs. Their failures must not be attributed to source code or compiler output.
- The available job response does not expose the underlying runner-start error. Billing/usage, repository Actions policy, and runner provisioning remain possible but unconfirmed explanations.
- This is independent of CircleCI Windows acceptance, whose authenticated step logs and artifact bundle remain necessary for root-cause analysis.
undefined