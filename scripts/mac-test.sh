#!/bin/bash
# The tests of the Mac version. The suites run side by side; with "live" the ones that take over the mouse run alone afterwards.
set -uo pipefail
cd "$(dirname "$0")/.."; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 AVALONIA_TELEMETRY_OPTOUT=1
[ -f build/native/libsuzulmac.dylib ] || scripts/mac-native.sh || exit 1
kind=arm64; [ "$(uname -m)" = x86_64 ] && kind=x64; dotnet publish src/Cli/Suzul.Mac.Cli.csproj -c Release -r osx-$kind -v q -nologo -o build/cli || exit 1; dotnet build tests/Mac/Suzul.Mac.Tests.csproj -v q -nologo || exit 1
bin=build/Suzul.Mac.Tests/bin/Debug/net10.0; cp build/native/libsuzulmac.dylib "$bin/"; cp build/cli/suzul-cli "$bin/"; logs=build/mac-logs; rm -rf "$logs"; mkdir -p "$logs"; bad=0; most=$(( $(sysctl -n hw.ncpu) + 1 ))
suites=$(for f in tests/*Tests.cs tests/Mac/*Tests.cs; do n=$(basename "$f" .cs); case $n in (MacLive*|Setup*|Ui*|Hooks*|Recorder*|Answer*|Character*|Season*|Placer*|Text*) ;; (*) echo "$n";; esac; done)
one() { local n=$1; "$bin/suzul-tests" "$n" > "$logs/$n.txt" 2>&1 & local p=$!; ( sleep 170; kill -9 $p 2>/dev/null ) & local w=$!; wait $p; local r=$?; kill $w 2>/dev/null; [ $r -eq 0 ] || echo "$n" >> "$logs/failed"; }
for n in $suites; do while [ "$(jobs -r | wc -l)" -ge "$most" ]; do sleep 0.2; done; one "$n" & done; wait
for n in $suites; do grep -hE 'passed +[0-9]+ failed' "$logs/$n.txt" || echo "$n did not finish"; done
# Many suites look at the clock; on a small machine one can miss a limit only because others run at the same time. Alone its result counts.
if [ -f "$logs/failed" ]; then for n in $(cat "$logs/failed"); do echo "Once more, alone: $n"; "$bin/suzul-tests" "$n" > "$logs/$n.txt" 2>&1 || { bad=1; grep -E 'FAILED|^ +at |passed|did not' "$logs/$n.txt" | head -40; }; done; fi
if [ "${1:-}" = live ]; then echo "Live:"; "$bin/suzul-tests" MacLive || bad=1; fi
exit $bad
