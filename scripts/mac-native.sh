#!/bin/bash
# The part of Süzül that speaks to macOS (src/Mac/Native), for both kinds of Mac: build/native/libsuzulmac.dylib. Needs Xcode or its command line tools.
set -euo pipefail
cd "$(dirname "$0")/.."; out=build/native; mkdir -p "$out"; sdk=$(xcrun --sdk macosx --show-sdk-path)
for arch in arm64 x86_64; do
  xcrun swiftc -emit-library -O -module-name suzulmac -swift-version 5 -target "$arch-apple-macos14.0" -sdk "$sdk" -Xlinker -install_name -Xlinker @rpath/libsuzulmac.dylib -o "$out/$arch.dylib" src/Mac/Native/*.swift
done
lipo -create "$out/arm64.dylib" "$out/x86_64.dylib" -output "$out/libsuzulmac.dylib"; rm "$out/arm64.dylib" "$out/x86_64.dylib"; lipo -info "$out/libsuzulmac.dylib"
