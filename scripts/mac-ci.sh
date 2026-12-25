#!/bin/bash
# What GitHub's Mac does for the branch "mac": builds, tests, and gathers logs and small pictures in build/report.
set -uo pipefail
cd "$(dirname "$0")/.."; r=build/report; mkdir -p "$r" build/pictures; export SUZUL_PICTURES="$PWD/build/pictures"; bad=0
sw_vers > "$r/system.txt"; swift --version >> "$r/system.txt" 2>&1; dotnet --version >> "$r/system.txt"
scripts/mac-native.sh > "$r/native.txt" 2>&1 || { bad=1; tail -60 "$r/native.txt"; }
if [ $bad = 0 ]; then scripts/mac-test.sh live > "$r/tests.txt" 2>&1 || bad=1; tail -120 "$r/tests.txt"; fi
if [ -d build/mac-logs ]; then mkdir -p "$r/logs"; for f in build/mac-logs/*.txt; do grep -q 'FAILED\|crashed' "$f" && head -c 30000 "$f" > "$r/logs/$(basename "$f")"; done; fi
for p in build/pictures/*; do [ -f "$p" ] && sips -Z 1100 -s format jpeg -s formatOptions 42 "$p" --out "$r/$(basename "${p%.*}").jpg" > /dev/null; done
exit $bad
