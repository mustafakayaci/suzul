#!/bin/bash
# Makes the certificate that every version of Süzül for the Mac is signed with. Once and for all: with another one macOS would ask every user for the permissions again.
#   bash scripts/mac-make-cert.sh <folder outside of the repository>      (Git Bash on Windows, or a Mac)
# Keep the folder. The two texts go into the secrets of the repository on GitHub, see docs/RELEASE.md.
set -euo pipefail
to=${1:?a folder outside of the repository}; mkdir -p "$to"; to=$(cd "$to" && pwd); [ ! -e "$to/suzul-mac.p12" ] || { echo "There is one already in $to. Keep it."; exit 1; }
root=$(cd "$(dirname "$0")/.." && pwd); case "$to/" in "$root"/*) echo "Not inside of the repository."; exit 1;; esac
pass=$(openssl rand -hex 24); export MSYS_NO_PATHCONV=1
( cd "$to"; umask 077; printf '[req]\ndistinguished_name=n\nx509_extensions=e\nprompt=no\n[n]\nCN=Suzul (mustafakayaci)\n[e]\nbasicConstraints=critical,CA:false\nkeyUsage=critical,digitalSignature\nextendedKeyUsage=critical,codeSigning\n' > c.txt
  openssl req -x509 -newkey rsa:3072 -sha256 -days 7300 -nodes -config c.txt -keyout k.pem -out c.pem 2> /dev/null; openssl pkcs12 -export -legacy -inkey k.pem -in c.pem -name "Suzul (mustafakayaci)" -passout "pass:$pass" -out suzul-mac.p12 2> /dev/null || openssl pkcs12 -export -inkey k.pem -in c.pem -name "Suzul (mustafakayaci)" -passout "pass:$pass" -out suzul-mac.p12
  base64 < suzul-mac.p12 | tr -d '\n' > MAC_CERT_P12.txt; printf '%s' "$pass" > MAC_CERT_PASSWORD.txt; rm k.pem c.pem c.txt )
echo "Done. $to holds MAC_CERT_P12.txt and MAC_CERT_PASSWORD.txt. Show them to nobody."
