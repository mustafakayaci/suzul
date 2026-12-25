# Contributing

Thank you for looking in here. You can help without writing a line of code:

- **Tell us what it misunderstood.** What you said, what happened, in which language. The [form for bugs](https://github.com/mustafakayaci/suzul/issues/new/choose) asks for exactly that.
- **Add or improve a language.** Three text files, no programming: [lang/README.md](lang/README.md).
- **Try it where nobody has tried it:** your voice, your microphone, Premiere and Photoshop, an API key, a model on your PC. The [known limits](README.md#known-limits) say what is still open.

You may write in English, Turkish, German or Chinese. Please be kind: [code of conduct](CODE_OF_CONDUCT.md).

## Build and test

You need Windows 10 or 11 and nothing else: `build.ps1` uses the C# compiler that is part of Windows.

```powershell
.\scripts\get-voice.ps1            # speech files, copied from an installed Opensky (add -Download to fetch them, 224 MB)
.\build.ps1 -Tests                 # builds dist\ and runs all tests, about a minute
.\build.ps1 -Tests -Only DirectBrain,Model    # only these: the names of the files in tests\ without "Tests"
.\build.ps1 -Tests -Again          # a suite that fails gets a second try, alone: many tests look at the clock
.\scripts\check-docs.ps1           # links and pictures of the documents
```

**The Mac version** needs a Mac with Xcode, cmake and the [.NET SDK](https://dotnet.microsoft.com/download) 10:

```bash
scripts/mac-app.sh arm64           # build/app/arm64/Suzul.app and an image in release/ (x64 for Intel)
scripts/mac-test.sh                # all tests that need no Windows; "live" at the end adds those that take over the mouse
```

On the branch `mac` GitHub does both on every push.

Without the speech files everything works but the microphone. If Süzül is already running from `dist\`, the build moves the old files aside.

## Where things are

| Folder | What is in it |
|---|---|
| `src/Contracts.cs` | The words the parts speak with each other. Parts talk only through this file |
| `src/Core` | Eyes, hands, understanding, memory, reminders, languages, the link to Claude. The same on every system |
| `src/Windows` | What the core asks Windows: windows, controls, mouse, clipboard, sound, text in pictures |
| `src/Mac` | The same for the Mac. `Native` is Swift, the rest C#; `Compat` has the few types of .NET Framework that the shared code speaks in, `UI` the windows |
| `src/Voice` | Microphone, speech detector, Whisper, dictation |
| `src/UI` | Bar, answer card, drawing on the screen, characters, settings. The Mac takes the drawings, the logic and the pages of the settings from here |
| `src/Brains` | Everything that can think and is not Claude, see below |
| `src/Cli` | `suzul-cli.exe`, through which Claude connects |
| `src/Setup` | The setup window |
| `lang` | Every language but Turkish and English |
| `plugin`, `.claude-plugin` | The plugin for Claude Code |
| `tests` | One file for each suite. `Runner.cs` starts them |
| `scripts` | Fetching speech, packaging, setup, icon, pictures, checks |
| `docs` | [The language of the plans](docs/PLAN-LANGUAGE.md), [the setup](docs/SETUP.md), [how to publish](docs/RELEASE.md), pictures |

## Rules of the house

- **Language level is C# 5** outside of `src/Mac`, because that is what Windows brings along. No `$""`, `?.`, `=>` members or `nameof`. The Mac compiles the same files, with `MAC` defined for the few lines that differ.
- **No packages.** Only what is part of Windows. On the Mac: .NET and Avalonia, for the windows.
- **A wrong action is worse than none.** A new command needs sentences that must *not* trigger it. When in doubt, let Claude decide.
- **Tests never touch the desktop.** They may not take the focus, move the mouse, record, or open visible windows.
- **Nothing fails in silence.** The user hears in plain words what did not work.
- **Visible text** goes through `Settings.L("Türkçe", "English")`. The other languages find theirs by the English one. The suite `Language` lists what is missing; if you cannot translate a new text, leave it and say so in the pull request.

With `SUZUL_TRACE=1` everything exchanged with the brain is written to `%USERPROFILE%\.suzul\trace.log`. It contains what was on your screen: read it before you attach it to an issue.

## Languages

Turkish and English stand in the code. Every other language is `lang/xx.txt`, what Süzül says, `lang/xx.commands.txt`, what it understands without a brain, and `lang/xx.windows.txt`, the names of buttons it asks about first. [lang/README.md](lang/README.md) explains them and ends with the steps for a new language.

## Pictures

`.\scripts\make-pictures.ps1` draws `docs\images` anew with the drawing code of Süzül. No window opens and nothing is photographed, so no picture shows anything of a real person. Please keep it that way: no screenshots of your own desktop in the documents.

## src/Brains

Claude connects from outside, through `suzul-cli` and `src/Core/Bridge.cs`. Everything else that can think lives in `src/Brains` and only runs when the user chose it.

| File | What it does |
|---|---|
| `BrainManual.cs` | The steps and rules, once, for Claude and for the others |
| `BrainRules.cs` | The text a direct model gets, and how its answer becomes a plan |
| `DirectBrain.cs` | One command from question to plan: consent, limit, retries, stopping |
| `ChatGpt*.cs`, `KeyModel.cs` and one file per service, `LocalServer.cs` | The services |
| `CodexProgram.cs`, `CodexServer.cs`, `CodexModel.cs`, `CodexPage.cs` | ChatGPT through OpenAI's Codex: finding it and checking its signature, the program and its messages, the questions, its part of the settings |
| `BrainPage.cs`, `BrainWords.cs` | The page in the settings, and what one can say about the brain |
| `Secrets.cs` | Keys and tokens, encrypted by Windows |

To add a service that uses a key:

1. Write a class that derives from `KeyModel`. `OpenRouter.cs` is a good example. Name the pages of the documentation you used at the top.
2. Add its name to `BrainNames` (`Direct`, `Keys`, `Title`, `To`), to `ModelServices` (`Make`, `Wrong`, `KeyPage`, `Cost`), to `BrainServices` (`Company`, `SpendPage`) and to `BrainWords`.
3. Test it against a pretend server on 127.0.0.1, as `ModelTests.cs` does. No test may reach a real service or need a key.
4. Add it to the table in every README and in [SECURITY.md](SECURITY.md).

`CodexTests.cs` uses a pretend Codex, in the same process and once as a program. To see what a real one speaks, let it write its schema: `codex app-server generate-json-schema --experimental --out <folder>`. A new version may bring new things it can do; look at `codex features list` and add them to `off` in `CodexServer.cs`.

Rules that must hold: nothing is sent before the user's yes, no way to a paid service without the user's choice, no key or token in a log or an error message, no Codex without a valid signature of OpenAI, and no sign-in to a Claude plan.

## License of what you send

Süzül is free for personal use and may not be used commercially ([PolyForm Noncommercial 1.0.0](LICENSE)). What you send in is published under the same license, and the owner of the project may also publish it under other terms later. Send only what you wrote yourself, or say where it comes from.

## The address of this repository

It is `mustafakayaci/suzul` and stands in many files: links, badges, the plugin, the forms. `.\scripts\set-repo.ps1 -User <name>` changes it in all of them at once and checks that no old one is left. Only somebody who moves the repository needs it. If you work in a fork, leave the address as it is.
