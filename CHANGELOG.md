# Changelog

What is new for the people who use Süzül. The newest version stands first.

## 1.3.0

- **Files.** "Move the PDFs on my desktop to Invoices", "tidy up my desktop", "rename the photos on my desktop to Holiday". Süzül shows which files it means and asks. It never writes over a file and never deletes one, and "put the files back" undoes the last job.
- **Texts under a name.** "My signature is: ...", or select a text and say "save this as my signature". Later "paste my signature" writes it, also as a part of a longer command. The texts stay on your PC and never go to the brain. Passwords and card numbers are refused.
- **Share a job.** "Share the job weekly report" turns a command you taught into a small file. The other person says "add the shared job" and sees every step before it is added. Files with steps that do not belong into a shared job are refused.
- **News about new versions.** Once a day Süzül looks at its page on GitHub and tells you once when there is a new version. Nothing about you goes along and nothing is installed by itself. "Is there a new version of Süzül?" asks at once, Settings > About switches it off.
- Long questions can be scrolled instead of being cut off.
- Fixed: a damaged file of Süzül with a word where a number belongs could keep it from starting.

## 1.2.0

- **German and Chinese.** Süzül now speaks English, Turkish, German and Chinese: the bar, the cards, the settings, the setup and the commands it knows by itself. A sentence it does not recognize goes to the brain in your own words. Both are new: an AI translated and proofread them, no native speaker has read them yet. The commands pass the automatic tests; tell us what it misunderstands.
- **English is the language a new Süzül begins with.** Choose another one while you install it, or in Settings → General. A language you had chosen stays.
- **English the way people say it.** "Fire up Word", "would you mind closing this window", "turn it up a notch", "wake me at quarter to seven", "remind me on Tuesdays at 7". Many of these went to the brain before, and a few times were understood wrongly, such as "a minute and a half" and "at 5 p.m.". With English as the language, times and dates follow your Windows region: 2:05 PM or 14:05, March 4 or 4 March.
- **A setup window.** One file to download. It shows what it does, needs no administrator rights, updates an older Süzül, and is listed in the Windows settings, where you can remove it again.
- **Your own language.** Every language is three text files in `lang/`. Adding one needs no programming.
- Fixed: ChatGPT through Codex did not start where Windows is set to use UTF-8 everywhere.
- **Free for personal use.** Süzül has the PolyForm Noncommercial License 1.0.0: use it, read it, change it and share it for yourself, but not commercially.
- The pages about Süzül are in English now, with a Turkish, a German and a Chinese README.

## 1.1.0

- **Tell me when it is done.** "Tell me when the download is done", "when the render is done, lock the computer". Works for downloads, renders and exports, copying, a percentage, a text on the screen or a window that closes. "Finished" is only said when something proves it.
- **Commands at a time.** "Every day at 9 open Chrome", "turn the volume down in 10 minutes". A card says so five seconds before, and `Esc` stops it. What was missed is told, not done.
- **Watch me and learn.** Show a job once and give it a name. It looks away from passwords and private windows, and it can ask for a value every time.
- **Text out of pictures.** Copy or read the text in a picture, a video or a part of the screen. Windows reads it on your computer.
- **What you copied.** Paste an earlier copy, by its place or by its kind ("paste the link I copied"). The list is only in memory and can be switched off.
- **Words it mishears.** Teach the right one once, by saying it or in the settings.
- **Commands of your programs.** Premiere, After Effects, Photoshop, and small sets for Media Encoder, CapCut, YouTube, Explorer, Word, Excel and VS Code.
- **More at once, without Claude.** Brightness, lock, sleep, screen off, recycle bin, save as, full screenshot, battery, disk space, internet and uptime.
- **Claude sleeps instead of leaving.** After about five quiet minutes Claude sleeps: the connection stays, waiting uses nothing of your plan, and the next command wakes it. One press on **Connect** opens Claude with the text filled in.
- **Süzül's brain is your choice.** Claude stays the default and nothing changes by itself. If you like, use your own ChatGPT plan, your own API key for OpenAI, Anthropic, Gemini or OpenRouter with a daily limit, or a model that already runs on your PC. Süzül first says who gets your words. Say "switch to ChatGPT", "switch to Claude" or "which brain do you use?". ChatGPT through OpenAI's Codex program was tried with a real account; the other ways have only passed the automatic tests so far.
- **ChatGPT through Codex.** OpenAI does not open "Sign in with ChatGPT" to every plan and company account. If OpenAI's Codex program is on your PC, Süzül can ask your plan through it. Codex keeps the sign-in and can do nothing here but answer. The settings show the account, the plan, how much of it is used, and a faster way that uses more of it (off at first). When the plan is used up, ChatGPT credits are only spent if you allow it.
- The bar stands at the top of the screen by default. The settings can move it to the bottom.
- A New Year hat from 15 December to 6 January.
- Fixed: "şunu daha kibar yaz" typed the words instead of asking Claude. The note "may not be undone" no longer stands under questions that only set or keep something. A sentence on the card that begins with a number is no longer shown as an entry of a list.

## 1.0.0

First release: voice and text commands in Turkish and English, real mouse, drawing on the screen, reading any window by its controls or its pixels, memory for repeated tasks, and your own Claude as the brain.

- Answers appear on a card in front of the screen, at the place that covers least. Drag it, and it remembers its place in that program.
- Selected text can be translated, corrected or summed up where it stands.
- Timers and reminders that survive a restart, commands of your own, window layouts, and finding files by what you remember of them.
- Dictation at the cursor, numbers on controls without a name, and listening only for the name.
- "No, the one on the right": you can correct a command while it runs.
- Three characters for the bar, or just the ball.
