#!/usr/bin/env bash
# Build the solution and run test projects under Linux, from Windows through WSL, in this checkout itself:
#
#     wsl -d Ubuntu -- bash scripts/wsl-test.sh [--release] [--filter "*Method"] [Zaturnava.X.Test ...]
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
filter=()
if [ "${1:-}" = "--filter" ]; then
    filter=(--filter-method "$2")
    shift 2
fi
# A failed build stops here, rather than testing what an earlier build left.
dotnet build Zaturnava.slnx "${artifacts[@]}" -nologo 2>&1 | grep -E "error|Build succeeded" | sort -u || exit 1
projects=("$@")
if [ ${#projects[@]} -eq 0 ]; then
    # Every project at once, in parallel, as CI runs them: one after another took over an hour beside the overnight run
    # (the user, 2026-12-19). Each module's line says whether it passed; failures and the summary follow.
    python3 scripts/run-tests.py --solution Zaturnava.slnx "${artifacts[@]}" "${filter[@]}" --no-build 2>&1 \
        | sed 's/\x1b\[[0-9;]*[A-Za-z]//g' \
        | grep -E "passed|failed|[Ee]xit code|[Ee]rror|Assert\.|Expected:|Actual:|Exception|summary|total:|[Tt]hreshold|below|\| " \
        | grep -v "^ *at " | head -200
    exit "${PIPESTATUS[0]}"
fi
for project in "${projects[@]}"; do
    echo "== $project"
    path=$(dirname "$(find tests -name "$project.csproj" | head -1)")
    python3 scripts/run-tests.py --project "$path" "${artifacts[@]}" "${filter[@]}" --no-build 2>&1 \
        | grep -E "failed|[Ee]xit code|[Ee]rror|Assert\.|Expected:|Actual:|Exception|summary|total:|[Tt]hreshold|below|\| " | head -30
done
