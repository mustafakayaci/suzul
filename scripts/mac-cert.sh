#!/bin/bash
# Puts the certificate of Süzül for the Mac into a keychain of this run, from the two secrets MAC_CERT_P12 (base64) and MAC_CERT_PASSWORD, and says its name in $GITHUB_ENV.
# It is self-made, so macOS still asks before the first start. But it stays the same, and so the permissions the user gave outlive an update. Without the secrets nothing happens.
set -euo pipefail
[ -n "${MAC_CERT_P12:-}" ] || { echo "No certificate: signed for this build only."; exit 0; }
chain="$RUNNER_TEMP/suzul.keychain-db"; key=$(uuidgen); security create-keychain -p "$key" "$chain"; security set-keychain-settings -lut 3600 "$chain"; security unlock-keychain -p "$key" "$chain"
echo "$MAC_CERT_P12" | base64 --decode > "$RUNNER_TEMP/suzul.p12"; security import "$RUNNER_TEMP/suzul.p12" -k "$chain" -P "$MAC_CERT_PASSWORD" -T /usr/bin/codesign > /dev/null; rm "$RUNNER_TEMP/suzul.p12"
security set-key-partition-list -S apple-tool:,apple: -s -k "$key" "$chain" > /dev/null; security list-keychains -d user -s "$chain" $(security list-keychains -d user | tr -d '"')
name=$(security find-certificate -a -c Suzul "$chain" | sed -n 's/.*"labl"<blob>="\(.*\)"/\1/p' | head -1); [ -n "$name" ] || { echo "The certificate has no name with Suzul in it."; exit 1; }; echo "MAC_CERT=$name" >> "$GITHUB_ENV"; echo "Signed as $name."
