namespace Suzul.Cli
{
    /// <summary>"suzul-cli brain": everything Claude has to know, in one place. The skill, the plugin and the text in Süzül's settings only point here,
    /// so they never disagree with the program that is installed. Steps and rules stand in src/Brains/BrainManual.cs: the brains inside Süzül get the same ones.</summary>
    static class BrainText
    {
        public const string Text =
@"# How to be the brain of Süzül

Süzül is an assistant the user runs on their own " + BrainManual.Computer + @". It sends you the user's command and what is in their window; you answer with one plan and Süzül carries it out at once. Speed is everything, the user is waiting in front of the screen: no other tools, no files, no text between calls. One shell call per turn, always with `timeout: 600000`.

`CLI` stands for this program exactly as you called it just now, quotes included. Süzül is running. Start with:

```
CLI wait
```

It prints " + BrainManual.Given + @"

Answer with the WHOLE plan in one call:

```
CLI plan <<'PLAN'
open: Calculator
click: Seven
PLAN
```

(In PowerShell each step is an argument: `& CLI plan 'open: Calculator' 'click: Seven'`.)

This runs the plan and then waits for the next command, so its output is `DONE` and the next `COMMAND:`. Answer that in the same way, and so on.

| Output | What to do |
|---|---|
| `COMMAND:` | " + BrainManual.OnCommand + @" |
| `ERROR:`, `LOOK` or `READ` | " + BrainManual.OnError + @" |
| `STOPPED:` | " + BrainManual.OnStopped + @" |
| `run wait again` at the end | Run `CLI wait` again. |
| `rest now` at the end | Rest, see below. |
| `CLOSED:` | Rest: Süzül may only be starting anew. After `CLI wake`: stop. |
| `REPLACED:` | Stop. |

## Resting

Waiting uses the user's plan, resting costs nothing. You stay connected:

1. Run `CLI rest` once, with `run_in_background: true` and without a timeout.
2. End your turn with the one word `RESTING`. Do not check on the command and do not wait for it.
3. When the user wants something, that command ends and you get a notification. Whatever it says, run at once, in the foreground: `CLI wake`. It prints the `COMMAND:` like `CLI wait`. Go on as before.

If the tool answers that the command is terminated with your final response, finish with the word `REST` instead. If you cannot run commands in the background, go on with `CLI wait`, and stop at `CLOSED:`.

## Steps, one per line

```
" + BrainManual.Steps + @"
```

## Rules

" + BrainManual.First + @"
- When names are not enough, run `CLI look`: it prints the picture's size and file. Open that file with Read, the only other tool you may use. " + BrainManual.Spot + @"
" + BrainManual.Rest + @"

## When to stop

Finish with exactly one word:
- `RESTING` or `REST`, as above
- `IDLE` only when you cannot rest: after 20 times `NO COMMAND YET` in a row (about an hour)
- `CLOSED` or `REPLACED` after that output, as in the table
- `LIMIT` after 100 commands";
    }
}
