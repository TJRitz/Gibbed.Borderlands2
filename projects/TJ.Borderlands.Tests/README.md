# TJ.Borderlands.Tests

TJ's test harness: editor behavior checks that run on
every push so regressions fail CI instead of reaching
Terry's test lap. Console runner — exit code 0 means every
check passed.

## Run it

```
dotnet run --project projects/TJ.Borderlands.Tests/TJ.Borderlands.Tests.csproj -c Release
```

Output lines: `PASS:` / `FAIL:` per check, `SKIP:` for
local-only fixtures that are absent, `PENDING:` for checks
whose production fix is staged in another stream (never
fails the run; becomes a plain check when that stream
lands). The final `TOTAL` line summarizes.

## What runs where

- **CI** (`.github/workflows/tests.yml`, every push):
  this project plus the engine Gate-1 synthetic subset
  (`TJ.Borderlands.SaveFormats.Gate1Harness -- --synthetic`).
  Local-only fixtures — Terry's exe copies
  (`terry-exe/`), real saves (`nesmaniac-test/`,
  `bl1-samples/`, `user-files/`) — print
  `SKIP: ... (skipped: local fixture absent)` and never
  fail. Rehearse CI conditions locally with
  `TJ_TESTS_CI=1`.
- **Local full run:** with the fixture folders present
  (found via `TJ_TEST_FIXTURES`, a `borderlands-editor`
  folder beside the checkout, or
  `~/workspace/borderlands-editor`), the real-save and
  real-exe checks run too. The engine's full Gate 1
  (84 corpus saves, byte-identical) stays a local run of
  the Gate1 harness without `--synthetic`; the corpus
  never ships in the repo.

## Design notes

- The project targets net8.0 so CI needs no net40
  reference assemblies; editor sources are pulled in as
  Compile items and remain net40/C# 7.3 code
  (`LangVersion` is pinned to 7.3 here too). The editor
  build (`build.yml`, msbuild) proves the net40 compile;
  this harness proves behavior. The project is
  deliberately **not** in `Borderlands 2.sln` so the
  packaging build never tries to build it with msbuild.
- Paths resolve from the repo root (`RepoPaths`), never
  from one machine's home directory.
- New checks name the manual checklist item they retire
  (`[checklist #N]` in `Phase0Tests.cs`). Terry's
  remaining manual lap lives in
  `~/workspace/borderlands-editor/terry-test-lap.md`
  (workspace-side).
- Test temp folders use `Path.GetTempPath()`; the weapon
  patch tests copy real exes (~27 MB each) when present.
