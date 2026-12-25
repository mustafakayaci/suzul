#!/bin/bash
# The speech engine for the Mac, in voice-mac/: whisper-server from whisper.cpp for both kinds of Mac, and the model that the Windows version has as well.
# Needs cmake and Xcode. The source is taken at one fixed commit and the model is checked by its SHA-256.
set -euo pipefail
cd "$(dirname "$0")/.."; out=voice-mac; tag=v1.9.6; commit=96ec4d9823e9d0211944172da35f9f29134af990; model=ggml-base-q5_1.bin; sum=422f1ae452ade6f30a004d7e5c6a43195e4433bc370bf23fac9cc591f01a8898
mkdir -p "$out" build; if [ -x "$out/whisper-server" ] && echo "$sum  $out/$model" | shasum -a 256 -c - > /dev/null 2>&1; then echo "Voice is there already."; exit 0; fi
src=build/whisper.cpp; if [ ! -d "$src" ]; then git clone -q --depth 1 --branch "$tag" https://github.com/ggml-org/whisper.cpp "$src"; fi
[ "$(git -C "$src" rev-parse HEAD)" = "$commit" ] || { echo "whisper.cpp $tag is not the commit that was expected."; exit 1; }
# One addition: the server ends by itself when the pipe to Süzül closes, so that nothing stays behind after a crash.
server="$src/examples/server/server.cpp"; grep -q 'the pipe to Süzül' "$server" || perl -0pi -e 's/int main\(int argc, char \*\* argv\) \{/#include <unistd.h>\nint main(int argc, char ** argv) {\n    std::thread([] { char c; while (read(0, &c, 1) > 0) {} _exit(0); }).detach();      \/\/ the pipe to Süzül is gone/' "$server"; grep -q 'the pipe to Süzül' "$server" || { echo "The server could not be prepared."; exit 1; }
for arch in arm64 x86_64; do
  metal=ON; [ $arch = x86_64 ] && metal=OFF
  cmake -S "$src" -B "build/whisper-$arch" -DCMAKE_BUILD_TYPE=Release -DCMAKE_OSX_ARCHITECTURES=$arch -DCMAKE_SYSTEM_PROCESSOR=$arch -DCMAKE_OSX_DEPLOYMENT_TARGET=14.0 -DBUILD_SHARED_LIBS=OFF -DGGML_NATIVE=OFF -DGGML_METAL=$metal -DGGML_METAL_EMBED_LIBRARY=$metal -DGGML_OPENMP=OFF -DWHISPER_BUILD_TESTS=OFF -DWHISPER_SDL2=OFF > "build/whisper-$arch.txt" 2>&1 || { tail -30 "build/whisper-$arch.txt"; exit 1; }
  cmake --build "build/whisper-$arch" --config Release --target whisper-server -j "$(sysctl -n hw.ncpu)" >> "build/whisper-$arch.txt" 2>&1 || { tail -40 "build/whisper-$arch.txt"; exit 1; }
done
lipo -create build/whisper-arm64/bin/whisper-server build/whisper-x86_64/bin/whisper-server -output "$out/whisper-server"; strip -x "$out/whisper-server"; cp "$src/LICENSE" "$out/whisper-LICENSE.txt"
if ! echo "$sum  $out/$model" | shasum -a 256 -c - > /dev/null 2>&1; then curl -fsSL -o "$out/$model" "https://huggingface.co/ggerganov/whisper.cpp/resolve/5359861c739e955e79d9a303bcbc70fb988958b1/$model"; echo "$sum  $out/$model" | shasum -a 256 -c -; fi
lipo -info "$out/whisper-server"; otool -L "$out/whisper-server" | tail -n +2
