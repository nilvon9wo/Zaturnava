#!/usr/bin/env bash
# Build the solution and run test projects under Linux, from Windows through WSL, in this checkout itself:
#
#     wsl -d Ubuntu -- bash scripts/wsl-test.sh [--release] [--slow | --filter "*Method"] [Zaturnava.X.Test ...]
#
# With --slow, only the slow tests run (their coverage falls short, as a filter's does).
#
# With no names, every test project runs, all at once as CI runs them. With --filter, only the test methods whose names match run (coverage then
# falls short, so expect its threshold to fail). With --release, the Release build is tested, as CI does too: optimized IL
# branches differently, so full coverage in Debug does not imply it in Release. WSL starts in the current folder, so run it from the repository's
# root. The build goes to artifacts/wsl/ (git-ignored), apart from Windows' own bin/ and obj/, so the two never
# clash. For a machine whose application control blocks the test assemblies a Windows build makes.
set -u -o pipefail
cd "$(dirname "$0")/.." || exit 1
artifacts=(-p:UseArtifactsOutput=true "-p:ArtifactsPath=$PWD/artifacts/wsl")
if [ "${1:-}" = "--release" ]; then
    artifacts+=(-c Release)
    shift
fi
# Without --filter, the tools run through the test runner (ArenaRun, BlunderRun, ForkRun, NeglectRun, PositionsRun,
# LiveEngineRun: every class whose name ends in Run) are left out, as CI, lacking their files, skips them: each plays
# whatever its file under artifacts/ asks, and a request the overnight run left there, an arena of 200 games, kept a
# whole suite going for seven hours (2026-12-20). A filter naming one runs it. Throwaway probes live apart, in
# tests/Zaturnava.Probes.Test, outside the solution, so that no run of the suite builds or runs them (one kept a suite
# going for 56 minutes, the user, 2026-12-26: "It looks like your tests are failing and they have been running for
# nearly an hour"); a probe class left in a suite's project, its name ending in Probe, is still left out.
# The slow tests (the Slow trait: whole bots deciding on replayed games) are left out as CI leaves them out; the nightly
# job runs them (nightly-slow-tests.yml), and so does --slow here.
filter=(--filter-not-class "*Run" --filter-not-class "*Probe" --filter-not-trait "Category=Slow")
if [ "${1:-}" = "--slow" ]; then
    filter=(--filter-trait "Category=Slow")
    shift
fi
if [ "${1:-}" = "--filter" ]; then
    filter=(--filter-method "$2")
    shift 2
fi
# A failed build stops here, rather than testing what an earlier build left.
dotnet build Zaturnava.slnx "${artifacts[@]}" -nologo 2>&1 | grep -E "error|Build succeeded" | sort -u || exit 1
projects=("$@")
# Each module also writes a TRX report, its TestResults/*.trx, timing every test, to find the slow ones.
report=(--report-xunit-trx)
# Every stage passes each line on as it comes (python -u, sed -u, grep --line-buffered, and sed for head, which holds
# its output until the end), so that a module's line shows as it finishes, not all at once when the last does: piped,
# each would otherwise keep its output back until the run ends (the user, 2026-12-20: nothing but "Build succeeded"
# after an hour and a half).
if [ ${#projects[@]} -eq 0 ]; then
    # Every project at once, in parallel, as CI runs them: one after another took over an hour beside the overnight run
    # (the user, 2026-12-19). Each module's line says whether it passed; failures and the summary follow.
    python3 -u scripts/run-tests.py --solution Zaturnava.slnx "${artifacts[@]}" "${filter[@]}" --no-build "${report[@]}" 2>&1 \
        | sed -u 's/\x1b\[[0-9;]*[A-Za-z]//g' \
        | grep --line-buffered -E "passed|failed|[Ee]xit code|[Ee]rror|Assert\.|Expected:|Actual:|Exception|summary|total:|[Tt]hreshold|below|\| " \
        | grep --line-buffered -v "^ *at " | sed -u -n '1,200p'
    exit "${PIPESTATUS[0]}"
fi
for project in "${projects[@]}"; do
    echo "== $project"
    path=$(dirname "$(find tests -name "$project.csproj" | head -1)")
    # a project outside the solution (the probes) is built here, named
    if ! grep -q "$project.csproj" Zaturnava.slnx; then
        dotnet build "$path" "${artifacts[@]}" -nologo 2>&1 | grep -E "error|Build succeeded" | sort -u || exit 1
    fi
    # A probe runs ten minutes at most, whatever it asks, and is stopped there (the user, 2026-12-29, after a probe ran
    # nearly an hour: "would you actually remember to use it" - so the limit is here, not in each probe)
    limit=()
    if [ "$project" = "Zaturnava.Probes.Test" ]; then
        limit=(timeout --kill-after=30 600)
    fi
    "${limit[@]}" python3 -u scripts/run-tests.py --project "$path" "${artifacts[@]}" "${filter[@]}" --no-build "${report[@]}" 2>&1 \
        | grep --line-buffered -E "failed|[Ee]xit code|[Ee]rror|Assert\.|Expected:|Actual:|Exception|summary|total:|[Tt]hreshold|below|\| " \
        | sed -u -n '1,30p'
    if [ "${PIPESTATUS[0]}" = "124" ]; then
        echo "STOPPED: the probe ran past its ten minutes"
    fi
done
