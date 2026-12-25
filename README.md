<p align="center"><b>English</b> · <a href="README.tr.md">Türkçe</a> · <a href="README.de.md">Deutsch</a> · <a href="README.zh-CN.md">中文</a></p>

<p align="center"><img src="assets/suzul.svg" width="84" alt=""></p>
<h1 align="center">Süzül</h1>
<p align="center"><b>Say it, and it glides.</b><br>A free voice and text assistant for the Windows desktop. It opens programs, clicks, types,<br>and shows you where things are.</p>

<p align="center"><a href="https://github.com/mustafakayaci/suzul/releases/latest"><img src="docs/images/download.png" width="300" alt="Download for Windows"></a></p>

<p align="center">
  <a href="https://github.com/mustafakayaci/suzul/actions/workflows/build.yml"><img src="https://github.com/mustafakayaci/suzul/actions/workflows/build.yml/badge.svg" alt="Build"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-noncommercial-0E5C57" alt="License: free for personal use, PolyForm Noncommercial"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0E5C57" alt="Windows 10 and 11">
  <a href="SECURITY.md"><img src="https://img.shields.io/badge/telemetry-none-0E5C57" alt="No telemetry"></a>
</p>

<p align="center"><picture>
  <source media="(prefers-reduced-motion: reduce) and (prefers-color-scheme: dark)" srcset="docs/images/hero-dark.png">
  <source media="(prefers-reduced-motion: reduce)" srcset="docs/images/hero-light.png">
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/hero-dark.gif">
  <img src="docs/images/hero-light.gif" alt="Somebody says “Show me where display scaling is”. Süzül opens the settings, draws an arrow to the place and answers on a small card. Then: “Click night light”. The pointer glides to the switch, and the screen takes on warm colors.">
</picture><br><sub>Not a recording: drawn by Süzül's own code, with the waiting times we measured.</sub></p>

*Süzül* (say *sue-ZUEL*) is Turkish for “glide”. Everyday commands run at once, right on your PC. For everything else it asks **your own Claude app**, and needs no API key. You can also choose [your ChatGPT plan, your own key or a model on your PC](#choose-a-brain).

## A short tour

<table>
<tr>
<td width="50%" valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/mouse-dark.png"><img src="docs/images/mouse.png" alt="The pointer glides to the button Save"></picture><br><b>It works the mouse.</b> Say or type “click Save”. The real pointer glides there and clicks.</td>
<td width="50%" valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/card-dark.png"><img src="docs/images/card.png" alt="An answer card below the text of an open window"></picture><br><b>It answers where there is room.</b> The card opens where it covers the least of your work, and goes away by itself.</td>
</tr>
<tr>
<td valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/learn-dark.png"><img src="docs/images/learn.png" alt="The card lists four steps that were shown and asks for a name"></picture><br><b>Watch me and learn.</b> Do a job once and give it a name. From then on the name is enough.</td>
<td valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/done-dark.png"><img src="docs/images/done.png" alt="A card says: the render is finished"></picture><br><b>It tells you when it is done.</b> Downloads, renders, copies. It says “finished” only when something proves it.</td>
</tr>
<tr>
<td valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/text-dark.png"><img src="docs/images/text.png" alt="A frame around the text of a poster, and the same text on a card"></picture><br><b>It reads text in pictures.</b> Photo, video or anything on the screen. Windows reads it, on your PC.</td>
<td valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/numbers-dark.png"><img src="docs/images/numbers.png" alt="Numbers on the buttons of a drawing program"></picture><br><b>It finds buttons without a name.</b> Say “show numbers”, then “click 5”.</td>
</tr>
</table>

**It asks first.** Before it presses a button that sends, deletes or pays, Süzül wants your yes. It also asks before it puts the PC to sleep or empties the recycle bin. <kbd>Esc</kbd> stops everything.

<picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/ask-dark.png"><img src="docs/images/ask.png" alt="Before it presses Send in a mail, Süzül asks. Without an answer nothing happens."></picture>

**It has character.** The ball on the bar acts out what Süzül is doing. Pick one of three characters, or just the ball. Around New Year it wears a hat.

<img src="docs/images/characters.gif" alt="Four characters typing, surfing, searching, asking and being glad">

## Install

<p align="center"><img src="docs/images/setup.gif" width="640" alt="The setup window: choose a language, press Install, and the ball carries Süzül in"></p>

1. Download **Suzul-Setup** from [Releases](https://github.com/mustafakayaci/suzul/releases/latest).
2. Open it, choose your language and press **Install**. It needs no administrator rights.
3. Süzül sits at the top of your screen. Press <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>Space</kbd> and type, or <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>S</kbd> and speak.

Everyday commands work at once. For the rest, press **Connect** in the bar; [Choose a brain](#choose-a-brain) has the details.

**On a Mac?** There is a trial version for macOS 14 and newer: [Süzül on a Mac](docs/mac.md).

> [!NOTE]
> The files are not signed, because a certificate costs money every year. Windows will probably say “Windows protected your PC”. If you trust the source, press **More info**, then **Run anyway**. To make sure that nobody changed the file, compare it with `SHA256SUMS` on the same page:
> `Get-FileHash .\Suzul-Setup-*.exe`

Updating, removing and installing without a window: [docs/SETUP.md](docs/SETUP.md).

## Try saying

| Say or type | What happens |
|---|---|
| “Open the calculator”, “turn it down a bit”, “lock the screen” | Done at once, without Claude |
| “What's 45 times 12?”, “what time is it?”, “how much battery do I have?” | The answer appears on the card |
| “Remind me in half an hour to turn off the stove” | Tells you when it is time, also after a restart |
| “Tell me when the download is done”, “when the render is done, close Premiere” | Looks now and then, and tells you or does it when it is over |
| “Every day at 9 open Chrome” | Tells you five seconds before, <kbd>Esc</kbd> stops it |
| “Put Chrome on the left and Word on the right” | Arranges the windows; “undo” puts them back |
| “Open the pdf I downloaded yesterday” | Finds the file, or asks which one |
| “Move the PDFs on my desktop to Invoices”, “tidy up my desktop” | Shows what it would move and asks first. “Put the files back” undoes it |
| “Paste my signature”, “type my address” | Writes a text you saved once |
| “When I say work mode, open Chrome and Spotify” | Later “work mode” is enough |

<details>
<summary><b>More examples</b></summary>

| Say or type | What happens |
|---|---|
| “Write a short thank-you note in Notepad” | Claude plans, Süzül types |
| “Show me where display scaling is” | Opens the setting and draws an arrow to it |
| “Tell me about the speed of light” | Claude answers on a card, beside your work |
| Select text, “translate this into Turkish” | Puts the translation in its place |
| “Copy the text in this picture” | Turns it into real text |
| “Paste what I copied before” | Remembers your last 50 copies until Süzül closes |
| “Share the job weekly report” | Makes a file for a friend, who sees every step before adding it |
| “Skip 10 seconds” on YouTube, “cut here” in Premiere | Uses the shortcuts of the program you are in. “What can you do here” shows the list |
| “Start dictation” | Types what you say at the cursor |
| “That was wrong” | Forgets what it learned wrongly |

</details>

## Choose a brain

The brain handles what Süzül does not know by itself. It is your Claude app until you choose another one in **Settings → Süzül's brain**.

<picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/brains-dark.png"><img src="docs/images/brains.png" alt="The settings page with the four brains: your Claude app, ChatGPT, your own key, the model on your PC"></picture>

| Brain | How to begin | What it costs |
|---|---|---|
| **Your Claude app** (default) | Press **Connect** in the bar | Counts towards your Claude plan |
| **ChatGPT** | With OpenAI's Codex on your PC its sign-in is used. Otherwise press **Continue with ChatGPT** | Counts towards your ChatGPT plan. Credits are only used if you allow it |
| **Your own key**: OpenAI, Anthropic, Gemini, OpenRouter | Paste the key, press **Save** | The price of that service. Süzül stops after 200 requests a day; you can change the number |
| **The model on your PC** | Press **Search** while Ollama or LM Studio is open | Nothing. The speed depends on your PC |

When a service does not answer, Süzül tells you. It never switches to another one by itself. You can also say “switch to ChatGPT”, “switch to Claude” or “which brain do you use?”.

<details>
<summary><b>More about Claude</b></summary>

**Connect** opens Claude with the text already in its box, and you send it. That last press stays yours, because Claude never sends a text from outside by itself.

To connect with one sentence instead, install the plugin in the **Code** tab of the Claude app, or in Claude Code:

```
/plugin marketplace add mustafakayaci/suzul
/plugin install suzul@suzul
```

Then say **“connect to Süzül”**. The dot in the bar fills when it is ready.

After about five minutes without commands Claude sleeps: it stays connected and uses nothing of your plan. Your next command wakes it, which takes a few seconds. Restarting Süzül keeps the connection. Closing Claude or that session ends it.

</details>

<details>
<summary><b>More about ChatGPT</b></summary>

There are two ways, chosen in the row **Way** of the settings.

- **With Codex.** Süzül asks OpenAI's own Codex program, and Codex keeps the sign-in. When Codex is on your PC, Süzül takes this way. If it is not, Süzül does not download it but shows [OpenAI's page to install it](https://learn.chatgpt.com/docs/codex/cli). It only starts a Codex with a valid signature of OpenAI, and all that Codex can do here is answer. A Codex that is signed in with an API key is not used, because that costs extra money. The switch **Faster** uses more of your plan and is off at first. When your plan is used up, Süzül stops and tells you; it spends your credits only if you switch on **Use my credits too**.
- **Directly.** Süzül connects to OpenAI itself. OpenAI still offers this as a preview: it may not be open for every plan, company account and country.

If your account belongs to a company or school, its administrator decides whether the plan may be used here.

</details>

## Privacy in six lines

- **Your voice stays on your PC.** It becomes text there and is not kept.
- **Commands that Süzül knows go nowhere.** Only the others go to the brain you chose: your words, the window title and the names of what is visible, without email addresses.
- **A picture of the window** goes along only when the brain asks for one to finish your command.
- **No server, no account, no telemetry.** Before a new service gets your first word, Süzül names the company and waits for your yes.
- **Once a day it looks for a new version** on its GitHub page. Nothing about you goes along, nothing is installed, and you can switch it off.
- **It looks away** from password boxes, private browser windows while you teach it, and every program you block.

The full table is in [SECURITY.md](SECURITY.md).

## How fast?

Measured on one Windows 11 laptop (i7-13620H), from giving the command to the end of the task.

| Task | Time |
|---|---|
| Things Süzül knows | 0.05-0.7 s |
| A task done before | about 0.2 s |
| A new task, with Claude Sonnet | 2.0-2.6 s |
| About ten new tasks, with ChatGPT through Codex | 1.4-4.6 s |
| Tasks that need a picture of the window | 10 s and more |

These come from a small number of runs. The speed of Claude and ChatGPT varies with the day and your plan. The other brains have not been measured yet.

## Four languages

Süzül speaks and understands English, Turkish, German and Chinese. Choose one while you install it, or later in **Settings → General**. To have answers read aloud, Windows needs a voice for that language.

<picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/languages-dark.png"><img src="docs/images/languages.png" alt="The same reminder said in English, Turkish, German and Chinese"></picture>

## Questions

<details>
<summary><b>Does it work without Claude?</b></summary>

Yes. Everything it knows by itself works without any brain: programs, windows, sound, files, reminders, sums, your own commands.

</details>
<details>
<summary><b>Does it listen all the time?</b></summary>

No. It listens after <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>S</kbd> or a press on the microphone. If you like, it can keep listening, and react only to its name.

</details>
<details>
<summary><b>What if it does something wrong?</b></summary>

<kbd>Esc</kbd> stops it, “undo” takes back what can be taken back, and “that was wrong” makes it forget what it learned.

</details>
<details>
<summary><b>It mishears a name.</b></summary>

Say “when I say ‘premier’, I mean Premiere”. The small speech model that comes with it is fast but misses words. You can choose a better Whisper model in **Settings → Voice**.

</details>
<details>
<summary><b>What does it cost?</b></summary>

Süzül is free for personal use. A brain counts towards a plan or key of your own.

</details>
<details>
<summary><b>Can I move the bar?</b></summary>

Drag it wherever you like, or put it at the bottom in **Settings → General**.

</details>
<details>
<summary><b>How do I uninstall it?</b></summary>

Windows Settings → Apps → Süzül → Uninstall. It asks whether your own settings should stay. They are in `%USERPROFILE%\.suzul`.

</details>

## Known limits

- **Speech has hardly been tested with real people.** Your accent, your room and your microphone may give other results than ours.
- **German and Chinese are new.** An AI translated and proofread them, no native speaker has read them yet, and nobody has used them every day. The commands pass the automatic tests. If something sounds odd, please tell us. A sentence it does not recognize goes to the brain.
- **Commands for Adobe programs** follow the default shortcuts and were not tried in the real programs yet. If you changed your shortcuts, switch them off in **Settings → Mouse and speed**.
- **API keys, a model on your PC and the direct ChatGPT sign-in** pass the automatic tests, but have not run with real accounts yet. ChatGPT through Codex was tried with one Business account.
- **The brains get no live video.** They look step by step, so games, drawing and screens that change fast are slow.
- **Dangerous buttons are recognized by their names.** An unusual name or a bare icon can slip through. Stay close when it matters.
- **Programs that run as administrator** cannot be controlled. Windows does not allow it.
- **A job you showed** stops and says so when it cannot find what it needs. It does not know which page was open in a browser, so begin the job by opening the page.
- **When Süzül closes** it forgets what it was watching. Reminders and commands for later stay. What was missed while the PC slept is not done, only mentioned.
- **It was made and used on Windows 11.** Windows 10 should work, but has not been tried much.

## Build it yourself

You need nothing but Windows. The compiler is part of it, and there are no packages. The first part of the line fetches the speech engine (224 MB).

```powershell
.\scripts\get-voice.ps1 -Download; .\build.ps1 -Tests; .\dist\Suzul.exe
```

## Contribute

A report about what Süzül misunderstood helps most: [tell us](https://github.com/mustafakayaci/suzul/issues/new/choose) what you said and what happened.

**Add your language!** It is three text files and needs no programming. [lang/README.md](lang/README.md) explains it. For everything else start with [CONTRIBUTING.md](CONTRIBUTING.md).

## License and names

[PolyForm Noncommercial 1.0.0](LICENSE): **free for personal use, not for commercial use.** You may use, read, change and share Süzül for yourself, for study and for hobby projects; schools, charities and public institutions may use it too. You may not sell it, build it into something you sell, or use it in the work of a business.

The parts made by others keep their own licenses. The speech detector is adapted from [Opensky](https://github.com/saadkamal/opensky), and speech becomes text with [whisper.cpp](https://github.com/ggml-org/whisper.cpp). See [THIRD-PARTY.md](THIRD-PARTY.md).

Süzül is not a product of Anthropic, OpenAI, Google, OpenRouter, Adobe or Microsoft, and none of them has checked or recommended it. Claude, ChatGPT, Gemini, Premiere, Windows and the other names belong to their owners.
