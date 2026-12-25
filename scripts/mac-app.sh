#!/bin/bash
# Süzül for the Mac as a program and as an image to download:   scripts/mac-app.sh [arm64|x64] [version]
#   build/app/<kind>/Suzul.app and release/Suzul-<version>-mac-<kind>.dmg
# Signing: with MAC_CERT (a name in the keychain) the program keeps its permissions over updates; without it, it is signed for this build only.
set -euo pipefail
cd "$(dirname "$0")/.."; kind=${1:-arm64}; version=${2:-$(sed -n 's/.*<Version>\(.*\)<\/Version>.*/\1/p' src/Mac/Suzul.Mac.csproj)}; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 AVALONIA_TELEMETRY_OPTOUT=1
[ -f build/native/libsuzulmac.dylib ] || scripts/mac-native.sh; [ -x voice-mac/whisper-server ] || scripts/mac-voice.sh
stage=build/app/$kind; app=$stage/Suzul.app; rm -rf "$stage"; mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources" release; bin=$app/Contents/MacOS
dotnet publish src/Mac/Suzul.Mac.csproj -c Release -r osx-$kind --self-contained -p:PublishReadyToRun=true -p:DebugType=none -v q -nologo -o "$stage/files"
dotnet publish src/Cli/Suzul.Mac.Cli.csproj -c Release -r osx-$kind -p:DebugType=none -v q -nologo -o "$stage/cli"
cp -R "$stage/files/" "$bin/"; cp "$stage/cli/suzul-cli" "$bin/"; cp build/native/libsuzulmac.dylib "$bin/"; mkdir "$bin/voice"; cp voice-mac/* "$bin/voice/"; cp LICENSE THIRD-PARTY.md "$app/Contents/Resources/"; rm -rf "$bin"/*.dSYM "$bin"/*.pdb
notes=$app/Contents/Resources/licenses; mkdir "$notes"; nuget=${NUGET_PACKAGES:-$HOME/.nuget/packages}; for p in skiasharp harfbuzzsharp avalonia "microsoft.netcore.app.runtime.osx-$kind"; do d=$(ls -d "$nuget/$p"/* 2>/dev/null | tail -1); [ -n "$d" ] || continue; find "$d" -maxdepth 1 \( -iname '*license*' -o -iname '*notice*' \) | while read -r f; do cp "$f" "$notes/$p-$(basename "$f")"; done; done
case $kind in arm64) arch=arm64;; *) arch=x86_64;; esac; for f in "$bin/libsuzulmac.dylib" "$bin/voice/whisper-server"; do lipo -thin $arch "$f" -output "$f.one"; mv "$f.one" "$f"; done; chmod +x "$bin/Suzul" "$bin/suzul-cli" "$bin/voice/whisper-server"
icons=$stage/suzul.iconset; mkdir "$icons"; for s in 16 32 128 256 512; do sips -z $s $s assets/suzul-mac.png --out "$icons/icon_${s}x$s.png" > /dev/null; sips -z $((s*2)) $((s*2)) assets/suzul-mac.png --out "$icons/icon_${s}x$s@2x.png" > /dev/null; done; iconutil -c icns "$icons" -o "$app/Contents/Resources/suzul.icns"
cat > "$app/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleIdentifier</key><string>io.github.mustafakayaci.suzul</string>
<key>CFBundleName</key><string>Süzül</string><key>CFBundleDisplayName</key><string>Süzül</string>
<key>CFBundleExecutable</key><string>Suzul</string><key>CFBundlePackageType</key><string>APPL</string><key>CFBundleIconFile</key><string>suzul</string>
<key>CFBundleShortVersionString</key><string>$version</string><key>CFBundleVersion</key><string>$version</string>
<key>CFBundleInfoDictionaryVersion</key><string>6.0</string><key>CFBundleDevelopmentRegion</key><string>en</string><key>CFBundleLocalizations</key><array><string>en</string><string>tr</string><string>de</string><string>zh-Hans</string></array>
<key>LSMinimumSystemVersion</key><string>14.0</string><key>LSUIElement</key><true/><key>NSHighResolutionCapable</key><true/><key>LSApplicationCategoryType</key><string>public.app-category.productivity</string>
<key>NSMicrophoneUsageDescription</key><string>Süzül turns your voice into text on this Mac, so that you can speak your commands.</string>
<key>NSAppleEventsUsageDescription</key><string>Süzül asks Finder about the Trash, and Music or Spotify whether they play.</string>
<key>NSHumanReadableCopyright</key><string>(c) 2026 mustafakayaci, PolyForm Noncommercial License 1.0.0</string>
</dict></plist>
PLIST
plutil -lint "$app/Contents/Info.plist"; who=${MAC_CERT:--}
# From the inside out: first what is in the folder of the program, then the program as a whole. macOS takes every file there for code, also the libraries of .NET and the
# speech model, and a certificate signs the whole only when each of them has its own signature.
# A second try, because codesign now and then trips over the clock of a machine that has just started.
sign() { local i; for i in 1 2 3 4; do codesign --force --timestamp=none -s "$who" "$@" 2> "$stage/sign.txt" && return 0; sleep 3; done; cat "$stage/sign.txt"; return 1; }
native() { find "$bin" -type f \( -name '*.dylib' -o -name suzul-cli -o -name whisper-server -o -name createdump \); }
native | while read -r f; do codesign --remove-signature "$f" 2> /dev/null || true; sign "$f"; done
rest=(); while IFS= read -r -d '' f; do rest+=("$f"); done < <(find "$bin" -type f ! -path "$bin/Suzul" ! -name '*.dylib' ! -name suzul-cli ! -name whisper-server ! -name createdump -print0); echo "${#rest[@]} other files"; sign "${rest[@]}"
sign --identifier io.github.mustafakayaci.suzul "$app"; codesign --verify --deep --strict "$app"; rm -f "$stage/sign.txt"
image=release/Suzul-$version-mac-$([ $kind = arm64 ] && echo apple-silicon || echo intel).dmg; rm -f "$image"; mkdir "$stage/image"; cp -R "$app" "$stage/image/"; ln -s /Applications "$stage/image/Applications"; hdiutil create -quiet -volname "Süzül $version" -srcfolder "$stage/image" -format UDZO "$image"; rm -rf "$stage/image" "$stage/files" "$stage/cli" "$icons"
du -sh "$app" "$image"
