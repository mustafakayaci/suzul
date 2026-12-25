#!/bin/bash
# What GitHub's Macs do for the branch "mac", each half on a Mac of its own:   scripts/mac-ci.sh [test|app]
#   test: builds and runs the suites and the live tests; app: packs, signs, uses the finished program once and lets it hear a sentence. Both gather logs and small pictures in build/report.
set -uo pipefail
cd "$(dirname "$0")/.."; . scripts/mac-limit.sh; r=build/report; mkdir -p "$r" build/pictures; export SUZUL_PICTURES="$PWD/build/pictures"; bad=0; what=${1:-all}; kind=arm64; [ "$(uname -m)" = x86_64 ] && kind=x64
{ sw_vers; uname -m; swift --version; dotnet --version; } > "$r/system.txt" 2>&1
step() { local name=$1; shift; local from=$SECONDS; echo "$(date +%T) $name"; if "$@" > "$r/$name.txt" 2>&1; then echo "$name: good, $((SECONDS-from)) s"; else bad=1; echo "$name: FAILED, $((SECONDS-from)) s"; tail -60 "$r/$name.txt"; return 1; fi; }
# Chrome was put on this Mac by GitHub and has never been opened; the question whether it may would stop the test.
[ -d "/Applications/Google Chrome.app" ] && sudo -n xattr -dr com.apple.quarantine "/Applications/Google Chrome.app" 2> /dev/null
step native scripts/mac-native.sh; if [ "$what" != app ]; then step tests scripts/mac-test.sh live; tail -90 "$r/tests.txt" 2>/dev/null; fi

try_program() {
  local app=build/app/$kind/Suzul.app/Contents/MacOS; export SUZUL_HOME="$PWD/build/home"; rm -rf "$SUZUL_HOME"; mkdir -p "$SUZUL_HOME"; echo '{"Language":"tr","Character":"playful"}' > "$SUZUL_HOME/settings.json"
  # Who asks macOS for the local network? Süzül speaks only to 127.0.0.1 and to the internet.
  sudo -n tcpdump -i pktap,all -k NP -n -l 'not host 127.0.0.1' > build/net.txt 2> /dev/null &
  log stream --style compact --predicate 'eventMessage CONTAINS[c] "local network" OR eventMessage CONTAINS[c] "LocalNetwork" OR (process == "nehelper" AND eventMessage CONTAINS[c] "suzul")' > build/ask.txt 2>&1 & sleep 1
  ( for i in $(seq 1 24); do date +%T; sudo -n /usr/sbin/lsof -nP -i 2>&1 | grep -iE 'suzul|whisper'; sleep 0.5; done > build/report/sockets.txt ) &
  "$app/Suzul" > build/report/program.log 2>&1 & local p=$!; for i in $(seq 1 60); do [ -f "$SUZUL_HOME/bridge.json" ] && break; sleep 0.5; done; sleep 4; shot() { screencapture -x "build/pictures/program-$1.png"; }
  "$app/suzul-cli" say-status || { echo "Süzül did not start"; ls -la "$SUZUL_HOME"; cat "$SUZUL_HOME/errors.log"; kill $p; return 1; }; shot start; time "$app/suzul-cli" say-status
  "$app/suzul-cli" show; sleep 1; shot open; "$app/suzul-cli" show; for c in "hesap makinesini aç" "sesi yüzde 30 yap" "saat kaç" "5 dakikalık zamanlayıcı kur" "ayarları aç" "textedit'i aç" "merhaba"; do "$app/suzul-cli" submit "$c"; sleep 0.7; shot "$(echo "$c" | iconv -f UTF-8 -t ASCII//TRANSLIT 2>/dev/null | tr -cd 'a-z0-9' | cut -c1-14)"; sleep 2.5; "$app/suzul-cli" say-status; done; shot after
  # The brain: this shell plays the part of Claude.
  ( "$app/suzul-cli" wait 20 > build/report/brain.txt; "$app/suzul-cli" plan --wait 5 "answer: Bu bir **deneme**. Süzül Mac'te çalışıyor.\n- Çizgi burada\n- Top da burada" >> build/report/brain.txt ) & local b=$!; sleep 1.5; "$app/suzul-cli" submit "bana kısaca bir şey anlat"; sleep 3; shot answer; wait $b 2>/dev/null; cat build/report/brain.txt; ps -o rss=,%cpu=,command= -p $p | cut -c1-120; cat "$SUZUL_HOME/errors.log" 2>/dev/null | head -80; sudo -n pkill tcpdump; pkill -x log; { echo "== packets"; grep -iE "suzul|whisper" build/net.txt | head -40; echo "== asked"; head -c 12000 build/ask.txt; } > build/report/net.txt; kill $p; sleep 2; ! kill -0 $p 2>/dev/null
}
hear() { say -v Yelda -o build/ses.wav --data-format=LEI16@16000 "hesap makinesini aç" || say -o build/ses.wav --data-format=LEI16@16000 "open the calculator"; local v=build/app/$kind/Suzul.app/Contents/MacOS/voice; (cd "$v" && sleep 60 | ./whisper-server --host 127.0.0.1 --port 18123 --model ggml-base-q5_1.bin > /dev/null 2>&1) & for i in $(seq 1 60); do curl -s http://127.0.0.1:18123/health | grep -q ok && break; sleep 0.5; done; time curl -s -F file=@build/ses.wav -F response_format=json -F language=auto http://127.0.0.1:18123/inference; pkill whisper-server; true; }
# Signed as a release is, with a certificate that only this run knows.
cert() { local t="${RUNNER_TEMP:-/tmp}"; rm -rf "$t/cert"; scripts/mac-make-cert.sh "$t/cert" && MAC_CERT_P12=$(cat "$t/cert/MAC_CERT_P12.txt") MAC_CERT_PASSWORD=$(cat "$t/cert/MAC_CERT_PASSWORD.txt") RUNNER_TEMP="$t" GITHUB_ENV="$t/cert/env" scripts/mac-cert.sh && MAC_CERT=$(sed -n 's/^MAC_CERT=//p' "$t/cert/env") && export MAC_CERT; }
if [ "$what" != test ]; then step cert cert
step voice scripts/mac-voice.sh && step app scripts/mac-app.sh $kind && { step program limit 240 try_program; pkill -x Suzul; step hear limit 120 hear; pkill whisper-server; tail -60 "$r/program.txt" "$r/hear.txt"; }
  # The other kind of Mac is only packed here: one Mac has to be able to make both downloads.
  other=arm64; [ $kind = arm64 ] && other=x64; step other scripts/mac-app.sh $other; fi
if [ -d build/mac-logs ]; then mkdir -p "$r/logs"; for f in build/mac-logs/*.txt; do grep -q 'FAILED\|crashed\|still in\|did not finish' "$f" && head -c 30000 "$f" > "$r/logs/$(basename "$f")"; done; fi
for p in build/pictures/*; do case $p in (*look-de*|*look-zh*|*look-en*) continue;; esac; [ -f "$p" ] && sips -Z 1000 -s format jpeg -s formatOptions 32 "$p" --out "$r/$(basename "${p%.*}" | tr -c 'A-Za-z0-9._\n-' -).jpg" > /dev/null; done; ls -la "$r"
exit $bad
