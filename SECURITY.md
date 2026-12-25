# Security and privacy

Süzül can click and type in your programs with your rights. Please read this before you use it for anything important.

**On this page:** [how to report a problem](#how-to-report-a-problem) · [what leaves your computer](#what-leaves-your-computer) · [when you choose another brain](#when-you-choose-another-brain) · [what Süzül will not do on its own](#what-süzül-will-not-do-on-its-own) · [while you teach a job](#while-you-teach-a-job) · [jobs that you share or get](#jobs-that-you-share-or-get) · [texts that you save](#texts-that-you-save) · [what the setup changes](#what-the-setup-changes) · [what you copy](#what-you-copy) · [how the connection to Claude is protected](#how-the-connection-to-claude-is-protected)

## How to report a problem

Did you find a way to make Süzül press, send or read something it should not? Please tell us in private first:

1. Open the [Security tab](https://github.com/mustafakayaci/suzul/security) of this repository and press **Report a vulnerability**. Only the maintainers can read it.
2. Say which version you use, what you did, and what happened. A web page or a text that causes it helps a lot.
3. Leave out passwords, keys, private screenshots and recordings. `trace.log` contains what was on your screen: read it before you attach it.

You get an answer as soon as somebody has read it. Süzül is made in free time, so this can take some days. Please give us time to repair it before you write about it in public. Only the newest version gets repairs.

Anything that is not a security problem belongs in a [normal issue](https://github.com/mustafakayaci/suzul/issues/new/choose).

## What leaves your computer

| What | Where |
|---|---|
| Commands Süzül understands by itself (open, close, scroll, volume, sums, tabs ...) and remembered ones | Nowhere |
| Your voice | Nowhere. It becomes text on your computer; recordings are not kept. |
| Any other command | Your own Claude app gets the words, the title of the window you are in and the names of its visible buttons and texts. Email addresses are removed. |
| A picture of the window | Only when Claude asks for one to finish your command |
| Text you selected | Only with a command about it, such as "translate this" |
| The very small screen copies that find a free place for the answer card | Nowhere. They stay in memory for a few seconds. |
| Reminders, commands for later, your own commands, words you taught, file names you search for | Nowhere, unless you ask Claude about them or a command needs Claude |
| The last 50 texts you copied | Nowhere. They stay in memory and are gone when Süzül closes. You can switch this off. |
| Texts you saved under a name, such as your signature | Nowhere. Süzül writes them where you ask for them. A plan only holds the name. |
| Names of files that are moved, sorted or renamed | Nowhere |
| Once a day the question whether there is a newer Süzül | github.com. It gets your internet address, as with every page you open, and the word "Suzul". Not your version, no number for you or your PC. You can switch it off in Settings > About. |
| Text read from a picture, video or part of the screen | Nowhere, until you go on with it, such as "translate this" |
| Jobs you showed with "watch me and learn" | Nowhere while they work. When one gets stuck and Claude is connected, Claude gets the steps that are left, with the text you had typed in them. |
| Drafts, while "Start thinking early" is on | Words you may still change can already have reached Claude |

Süzül has no server, no account and no telemetry. Anthropic's terms for your Claude plan apply to what Claude receives. The table is about Claude, the default. If you choose another brain, it gets the same things in Claude's place, and Claude gets nothing.

## When you choose another brain

On the page "Süzül's brain" you can let another service think instead of Claude. Nothing is chosen for you, and Süzül never changes the service by itself, also not when one fails.

| Brain | Who gets your words, the names and texts in the window and, when needed, its picture | What Süzül keeps for it |
|---|---|---|
| Your Claude app (default) | Anthropic, through your own Claude app | Nothing |
| ChatGPT, with Codex | OpenAI, through its Codex program on your PC | Nothing. The sign-in belongs to Codex and stays in its own folder |
| ChatGPT, directly | OpenAI (api.openai.com) | The sign-in tokens and the email address of the account |
| Your own key | The service of that key: OpenAI, Anthropic, Google (Gemini) or OpenRouter. OpenRouter passes it on to the company that runs the model you chose. | The key |
| The model on your PC | The model program at 127.0.0.1. If you type an address outside your PC, the owner of that server; Süzül then asks you again and accepts https only. | A key, if that program wants one |

- **Before your yes nothing is sent.** Süzül first names the company. Only then does it ask that service for its list of models, and later for plans.
- **What goes along.** With each request to these services Süzül also sends its rules and your last commands (12 at most) with the window titles and the steps done for them, so that "one more" has a meaning. What was on the screen for an earlier command is not sent again. The talk is only in memory, is forgotten after ten quiet minutes, and is never told to another service. What a company does with what it receives is decided by its own terms. In the free tier of Gemini, Google may use it to improve its products.
- **Drafts.** While "Start thinking early" is on, unfinished sentences can go to the chosen service as well. With a key they are paid requests and count towards the daily limit.
- **Keys and sign-in** are encrypted by Windows (DPAPI) for your Windows account, one file each in `secrets` in the Süzül folder. They are not shown again, are not written to the settings or logs, and are sent only to the service they belong to. A key for a model server is only sent to the address it was saved for. Programs that already run with your rights could ask Windows to open these files, as Süzül does. "Delete" removes the file; revoke the key on the page of the service as well when you no longer trust it.
- **ChatGPT with Codex.** Süzül starts `codex app-server` without a window, only while ChatGPT is the chosen brain and you said yes, and talks to it over its standard input and output.
  - *Which program.* Only one that is already on your PC. Before every start Windows checks its signature: whole file, valid chain, signed by OpenAI. Otherwise it is not started. The file that was checked is the one that is started. Süzül downloads nothing.
  - *What it may do.* Answer. Süzül starts it with shell, files, web search, apps, plugins, hooks, memories, agents and the like switched off, with a read-only sandbox, without approvals and in an empty folder. Servers with tools (MCP) from your own Codex settings are switched off for these questions. Windows does not let this Codex start any other program. If it asks for permission to do something, the answer is no; if it begins something that is not an answer, Süzül breaks it off and tells you. Your own Codex settings are not changed.
  - *What it gets.* Your words and the screen, as in the table above. No key or token of Süzül, and no keys from your environment variables. Codex itself adds your general `AGENTS.md`, if you have one, to every question and offers no switch for that; Süzül tells the model to ignore it. Reports about its work (OpenTelemetry), which your Codex settings may send to a server of yours or your company, are switched off for these questions.
  - *What stays.* The questions are not stored as Codex chats. The notes Codex keeps about its work can hold parts of them. They go into a folder of Süzül that is deleted when this Codex ends, and at the next start of Süzül if the PC went off before. In its own folder Codex renews its sign-in and a few small files, such as its list of models, as always.
  - *Sign-in.* Süzül never reads the files of Codex. It asks Codex for the kind of account, the email address and the plan to show them to you, and writes none of them down. "Stop using it" ends only the use by Süzül; it never signs you out of Codex. If you sign in from Süzül, that is the sign-in of Codex, for all programs that use it.
  - *Money.* A Codex signed in with an API key is refused. When OpenAI reports that your plan is used up, your ChatGPT credits are not touched unless you switch that on. A question that is under way when the plan runs out can still use some.
  - *Other servers.* If your Codex settings name another server than OpenAI's, or Codex does not tell its settings, nothing is sent.
- **ChatGPT directly** happens at auth.openai.com in your own browser. Süzül never sees your password. It asks for your name, your email address and the use of your plan, not for your conversations, and gives OpenAI a random number for this installation. "Sign out" ends the sign-in at OpenAI and deletes the tokens here; when OpenAI does not confirm it, Süzül tells you.
- **No sign-in to a Claude plan.** Süzül refuses such tokens in the box for keys. A Claude plan works only through your own Claude app.
- **Money.** Requests with a key, and those to a model server outside your PC, stop at your daily limit (200 until you change it). `brain-count.txt` in the Süzül folder holds the number of requests of today for each service and nothing else. The limit counts requests, not money: set a spending limit at the service too.
- **Search** for a model program looks only at usual addresses on your own PC, and only when you press it.

## What Süzül will not do on its own

- It asks before pressing buttons that send, delete, buy, pay, publish or uninstall, and before keys that close or delete. Without an answer nothing happens.
- It does not type into password boxes and does not touch or show terminals, the registry editor, password managers, Windows Security and Claude itself. You can block more programs in the settings.
- A command for later is only set without a question when it is in your own words. Five seconds before it runs a card says so. What would need a yes then, such as deleting, still asks, and without an answer it is not done. Sleep and emptying the recycle bin are asked about once, when you say the sentence.
- It moves, copies and renames files only after it has shown you which ones, never writes over a file, and can put them back. It has no command that deletes files.
- A job you showed runs only in the program where you showed it. When a window looks different it stops instead of pressing something else.
- <kbd>Esc</kbd> or a new command stops it.

**Limits.** Dangerous buttons are recognized by their names, in English, German, Chinese and Turkish. In a program or a Windows in another language these questions do not come. A button with an unusual name, or a picture without a name, can slip through. Text on a web page may try to talk Claude, or any other brain, into something; Süzül's questions are the last line of defense, so read them.

## While you teach a job

"Watch me and learn" is the only time Süzül follows your mouse and keyboard in other programs. (While it works it also listens for <kbd>Esc</kbd>, and for no other key.) It shows a red dot all the while and ends after five minutes at the latest. The steps, the names of what you clicked, window titles and what you typed are written to `routines.json` in the Süzül folder, readable for your Windows user.

It looks away in password boxes, in boxes whose name speaks of a password, PIN, card number or verification code, in terminals and blocked programs, and in private browser windows. Chrome tells only screen readers that a window is Incognito, so Süzül asks it that way. A box that looks like any other, or a browser that does not say it is private, cannot be told apart. If a program moves the cursor into a password box without a sign, the letters of about a quarter of a second are read and then wiped. Look at the steps on the card, and delete the job if there is something in it that should not be kept.

## Jobs that you share or get

A shared job is a small text file (`.suzul`). When you make one, Süzül shows what is in it. Titles of windows, mail addresses beside a click and answers to "ask me every time" are left out; what you typed as a fixed text is in it. Steps that open your files or paste your texts are left out as well.

When you add one, Süzül shows every step in full and waits for your yes. It refuses files with steps that have no place there: opening files, scripts, terminals or addresses without https, reading your screen or your clipboard, pasting what you copied or saved, and starting something later. Buttons that send, delete or pay still ask when the job runs. Even so, a job does in your programs what its steps say: add only jobs from people you trust.

## Texts that you save

Texts under a name stand in `texts.json` in the Süzül folder, readable for your Windows user and not encrypted. Süzül refuses names that speak of a password or PIN, and numbers of payment cards. Use a password manager for those.

## What the setup changes

The setup needs no administrator rights and does not use the internet. It writes only for your own Windows account:

- the program files, in `%LOCALAPPDATA%\Programs\Suzul` or the folder you choose. Every file is compared with its SHA-256 while it is unpacked;
- the entry in the Start menu, and an icon on the desktop if you want one;
- the entry in the list of installed apps (`HKCU\...\Uninstall\Suzul`), and the one that starts Süzül with Windows if you switch it on;
- your language, in `%USERPROFILE%\.suzul`.

When you remove Süzül, all of this goes, and files that do not belong to Süzül stay where they are. It asks whether your settings, learned jobs and saved keys should go too. If something fails, the setup puts back what was there, and writes what happened into a file in your temporary folder. The file stays on your PC, and the name of your Windows account is taken out of it.

## What you copy

Texts that a password manager marked as secret, and copies from blocked programs, terminals and private windows are left out. A password copied from a web page or a browser extension often carries no such mark and is remembered like any other text until Süzül closes. If you copy passwords that way, switch "Remember what I copy" off.

## On a Mac

The same rules hold in the Mac version. Different is only where the system does its part:

- **Permissions.** macOS lets Süzül use other programs only after you switched it on under Accessibility, and see windows only under Screen Recording. You can take both back there at any time.
- **Keys and sign-in** are encrypted with a key that lies in your keychain. Text in pictures is read by macOS on your Mac.
- **Never touched:** terminals, Script Editor and Automator, Disk Utility, Keychain Access and Passwords, password managers, the password questions of macOS and Claude itself. Süzül does not type into password boxes.
- **Not signed by Apple.** Süzül is not registered with Apple, so macOS cannot tell you who made it. Download it only from this page and compare the checksum in `SHA256SUMS`.

## How the connection to Claude is protected

The bridge listens only on 127.0.0.1, on a random port, and needs a random 256-bit key that is kept in a file only your Windows user can read. Requests from web pages are refused. Programs that already run with your rights could read that key, as they could do anything else you can do.

While Claude sleeps, a small program on your computer (`suzul-cli rest`) waits for your next command and wakes Claude. It gets only the news that there is a command, not the words. It ends when Claude ends, or about ten minutes after Süzül was closed.

The **Connect** button opens Claude through its documented links with a text filled in. Süzül cannot send it, does not sign in for you and never sees your Claude account.
