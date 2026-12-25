# Third-party software

Süzül itself has the [PolyForm Noncommercial License 1.0.0](LICENSE). The parts below are the work of others and keep their own licenses.

On Windows, Süzül itself uses only what is part of Windows. Its speech recognition is built on the work below, and the Mac version also on what stands under [The Mac version](#the-mac-version).

## Opensky
`src/Voice` is a C# port of the speech detector and speech server control of [Opensky](https://github.com/saadkamal/opensky) 0.9.9 (`app/speech.js`, `app/whisper.js`, `app/local-services.js`). The packaged `whisper-server.exe` and `whisper-server-compat.exe` are Opensky's unmodified, signed builds. MIT License; the copyright line is in the license text at the end of this file.

`src/Brains/Codex*.cs` is written anew, but the way it works follows Opensky (`app/codex.js`, `app/connector.js`): asking a ChatGPT plan through `codex app-server --stdio`, the places where Codex is looked for, and the first of the switches it is started with.

## whisper.cpp and ggml
The speech server is built from [whisper.cpp](https://github.com/ggml-org/whisper.cpp) v1.9.6. MIT License, see `voice/whisper-LICENSE.txt`.

Built into it, as whisper.cpp ships them:

- [cpp-httplib](https://github.com/yhirose/cpp-httplib), MIT License
- [JSON for Modern C++](https://github.com/nlohmann/json) 3.11.2, MIT License
- [miniaudio](https://github.com/mackron/miniaudio) and [stb_vorbis](https://github.com/nothings/stb), both free to use without a notice (public domain or MIT No Attribution)

## Whisper model
`ggml-base-q5_1.bin` is OpenAI's multilingual [Whisper](https://github.com/openai/whisper) "base" model, converted by the whisper.cpp project ([source](https://huggingface.co/ggerganov/whisper.cpp)). SHA-256 `422f1ae452ade6f30a004d7e5c6a43195e4433bc370bf23fac9cc591f01a8898`. MIT License.

## Codex
[Codex](https://github.com/openai/codex) is a program of OpenAI. It is not part of Süzül and Süzül does not download it; Süzül only starts the one that is already on your PC when you choose it. OpenAI's terms apply to it.

## The Mac version
The program for the Mac brings these along:

- [.NET](https://github.com/dotnet/runtime) 10, MIT License, Copyright (c) .NET Foundation and Contributors
- [Avalonia](https://github.com/AvaloniaUI/Avalonia) 12.2.2, MIT License, Copyright 2013-2026 The AvaloniaUI Project
- [SkiaSharp and HarfBuzzSharp](https://github.com/mono/SkiaSharp), MIT License, Copyright (c) Microsoft Corporation, with [Skia](https://skia.org) (BSD 3-Clause) and [HarfBuzz](https://github.com/harfbuzz/harfbuzz) (MIT) in them
- [MicroCom](https://github.com/kekekeks/MicroCom), MIT License, Copyright 2021 Nikita Tsukanov; [Tmds.DBus.Protocol](https://github.com/tmds/Tmds.DBus), MIT License, Copyright Tom Deseyn

Their full notices lie in the program, in `Suzul.app/Contents/Resources/licenses`. Its speech server is built from the same whisper.cpp v1.9.6 with one addition: it ends when Süzül does (`scripts/mac-voice.sh`).

---

## License texts

### Opensky
```
MIT License

Copyright (c) 2026 Saad Kamal and Opensky contributors

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

### OpenAI Whisper, cpp-httplib, JSON for Modern C++
```
MIT License

Copyright (c) 2022 OpenAI
Copyright (c) 2017 yhirose
Copyright (c) 2013-2022 Niels Lohmann

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```
