# Süzül on a Mac

**This is a trial version.** It is built and tested on Macs in the cloud, but so far nobody has lived with it on a Mac of their own. If something is wrong, please [tell us](https://github.com/mustafakayaci/suzul/issues).

It needs macOS 14 or newer. There is one download for Macs with Apple silicon and one for Intel.

## Install

1. Download the image for your Mac from [Releases](https://github.com/mustafakayaci/suzul/releases), open it and drag **Suzul** to **Applications**.
2. Open it. macOS says that it does not know the developer, because Süzül is not registered with Apple (that costs $99 a year). Press **Done**, open **System Settings > Privacy & Security**, scroll down and press **Open Anyway**. You do this once.
3. A window asks for three permissions. For each one macOS opens a page where you switch Süzül on:

| Permission | What for |
|---|---|
| Accessibility | Needed. Süzül finds buttons, clicks and types with it. |
| Screen recording | To read text from the picture of a window. It begins when you open Süzül again. Nothing is recorded. |
| Microphone | Only if you want to speak your commands. |

Süzül lives in the menu bar and has no icon in the Dock. Press <kbd>⌃</kbd><kbd>⌥</kbd><kbd>Space</kbd> and type, or <kbd>⌃</kbd><kbd>⌥</kbd><kbd>S</kbd> and speak. When macOS uses one of them already, Süzül takes another and shows it in the bar.

## What is different

- Shortcuts are those of the Mac. “Press control S” and a job from Windows with `ctrl+s` both become <kbd>⌘</kbd><kbd>S</kbd>.
- The menu bar of the program in front is always in reach: “File, Export” works in every program.
- “Open Notepad” opens TextEdit, “open the file explorer” opens Finder, and the names of Windows settings lead to the same page in System Settings.

## What is missing

- “Watch me and learn”. Jobs in words (“when I say work mode, open Chrome and Spotify”) work.
- A window that stays on top of all others; macOS does not let one program do that to another.
- Signing in with ChatGPT through Codex. Your Claude app, your own key and a model on your Mac are the other ways.

## Remove it

Quit Süzül from its icon in the menu bar and put **Suzul** into the Trash. Your settings and saved commands are in the folder `.suzul` in your home folder.
