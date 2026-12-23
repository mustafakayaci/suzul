# The languages of Süzül

Turkish and English stand side by side in the code. Every other language is three text files in this folder. No programming is needed to add or to improve one.

| File | What it holds |
|---|---|
| `xx.txt` | Everything Süzül shows or says |
| `xx.commands.txt` | Everything Süzül understands without asking Claude |
| `xx.windows.txt` | What buttons, boxes and windows are called in a Windows of this language, so that Süzül asks before it sends, deletes or pays |

All are UTF-8. Lines that begin with `#` are notes. `xx` is the code of the language: `de`, `zh`, `fr`.

## xx.txt: what Süzül says

The English text on one line, below it the translation behind `= `:

```
Stopped
= Gestoppt
{a} is not connected
= {a} ist nicht verbunden
```

- `{a}`, `{b}` are places the program fills. Use the same ones in the translation, in any order.
- `{0}`, `{1}` are places too. They stay as they are.
- `\n` is a new line. Keep `**bold**`, `• ` and the spaces at the beginning and the end.
- A text that begins with `#` is written `\#`, because a line with `#` is a note.
- `|` separates several ways to say the same thing, one of them is taken. You may give more or fewer.
- `dddd, MMMM d, yyyy` and the like are patterns for dates. Write the one of your language: `dddd, d. MMMM yyyy`, `yyyy年M月d日 dddd`.
- A text that is missing appears in English. `build.ps1 -Tests -Only Language` lists what is missing.

Texts in “quotes” are often something the user should say. They must be sentences that `xx.commands.txt` knows.

Three texts are not for the eyes of the user. The speech model reads them before it listens, so write them as somebody would speak:

| English text | What it is for |
|---|---|
| `Computer commands: open Chrome, save, volume down, fix this, start dictation. ` | Usual short commands, with a colon after the first words |
| `English dictation: Hello, how are you? Comma, period, ...` | Everything that means something during dictation. Name your language here |
| `. Stop.` | The word that stops everything |

## xx.commands.txt: what Süzül understands

The rules of Süzül know English. A line says which English sentence means the same:

```
open {app} = (öffne/starte) {app}; mach {app} auf
volume down = (mach/) leiser
```

Left the English sentence, right the ways to say it, with `;` between them.

- `(a/b)` is a choice. `(a/)` may be left out.
- Small and capital letters, accents and signs do not count. Neither do spaces: `leiser machen` and `leisermachen` are the same.
- When nothing fits, Claude gets the sentence as it was said. So leave out what is not certain: a wrong action is worse than none.
- What stands on the left must be a sentence that works when Süzül is set to English. Try it there first.
- A `?` on the left means: this is for Claude, although a shorter line would fit. `type {x} = schreib {x}` types the words, but “schreib Peter, dass ich später komme” is a request, so German has the line `? = schreib {x} dass {y}`.
- Put the user's own words in quotes on the left when the sentence has a time or another command around them: `remind me {when} to "{x}"`. Then nothing in them is taken for a part of the command.
- A number alone is no safe time: “remind me to buy 3 eggs” is not “at 3”. Where a text or the name of a program stands beside the time, ask for its word (`um {n}`, `{n} uhr`). German has two parts for this, `{zeit}` with such words and `{when}`, which also takes the number alone.
- Several commands in one sentence need no lines of their own, `@and` joins them. A command for later does: `{when} {x} = {when} {x}` hands over the words behind the time, and they are understood when their time has come. Called `{cmd}`, the text also keeps an “and then” that follows.
- A comma between two places has to be heard as a pause: `when i say "{name}", {does} = 当我说{name}，{does}`. Everywhere else signs do not count.
- When the same dozen of small words comes again and again, make a part of them and give it any English on the left: `@more: x = 一点; 点; 一些`. A line with four choices of ten words each is ten thousand sentences; with parts it is one.

### Places

| Place | What fits | Example |
|---|---|---|
| `{n}`, `{n2}`, `{n3}` | a number, in digits or in words | `set the volume to {n} percent = lautstärke auf {n} prozent` |
| `{nn}` | the same with two digits, for minutes | `@when: at {n}:{nn} = {n}点{nn}分` |
| `{app}`, `{app2}` | the name of a program, or several with an "and" | `close {app} = schließ {app}` |
| `{sum}` | a sum of numbers and the words of `@op:` | `what is {sum} = wie viel ist {sum}` |
| `{when}` | a time, one of the lines `@when:` | `remind me {when} to {x} = erinnere mich {when} an {x}` |
| any other name | any text, taken over as it was said | `type {x} = schreib {x}` |

The numbers know German and Chinese words. For another language they are digits only until its words are added to `Numbers` in `src/Core/Foreign.cs`.

### Parts with a name

A part is a piece of a sentence that is used in many lines. `@name: English = your words` makes one, `{name}` uses it. These have a meaning of their own; you can add others.

| Part | What it is | Example in English |
|---|---|---|
| `@when:` | A time. Works also alone, as the answer to “When?” | `@when: tomorrow at {n} = ...` |
| `@day:` | The day of a file | `@day: yesterday = ...`, `today`, `this week`, `last week` |
| `@kind:` | The kind of a file | `@kind: pdf = ...`, `picture`, `photo`, `video`, `word`, `excel`, `powerpoint`, `presentation`, `spreadsheet`, `zip`, `file` |
| `@nth:` | Which one | `@nth: second = ...`, `first` to `ninth`, `last` |
| `@op:` | A word between two numbers. Left stands the sign: `+`, `-`, `*`, `/` | `@op: * = ...` |
| `@sign:` | A sign that is spoken during dictation, see below | `@sign: , = ...` |

Lines that use them:

```
open the {kind} i downloaded {day} = öffne (die/das) {kind} (die/das) ich {day} heruntergeladen habe
open the {nth} one = öffne (die/das/den) {nth}
```

### Lists

`@name = word; word` is a list. None of them has to be there; without it Süzül leaves that part to Claude or does nothing.

A `*` at the end of a word means that more letters may follow: `korrigier*`. At the beginning it means that letters may stand before it: `*passwort*`. An `…` stands for other words between the two: `schalt* … um`. A comma at the end means that a pause or a sign must follow: `不是，`.

**Commands**

| List | What it does | In English these are |
|---|---|---|
| `@stop` | The whole sentence. Stops everything at once | stop |
| `@and` | Stands between two commands | and; and then |
| `@polite` | Is left out when the sentence is not known with it | please; can you |

**The sentence after a command**, while it runs or a few seconds later

| List | What it does | In English these are |
|---|---|---|
| `@refuse` | The whole sentence. Only stops | no; never mind; forget it |
| `@correct` | Begins a sentence that corrects the command before | no; not that; i mean; actually; wrong one |
| `@correct-end` | Ends such a sentence, at most six words long | instead; i meant |
| `@correct-whole` | The whole sentence, one that only points at another thing | the right one; the other one; the second one |
| `@add` | Begins a sentence that adds something | also; and then; plus |

**The selected text**: “fix this”, “translate the selection”

| List | What it does | In English these are |
|---|---|---|
| `@selected` | Can only mean the selected text | the selection; selected text; what i selected |
| `@this` | Points at a text; counts together with a word of `@on-text` | this; these; it; this text |
| `@on-text` | What people let do with a text | translate; fix; correct; summarize; shorten; explain; reply |

**The memory.** Süzül repeats what Claude did for the same words before, but not when the words mean something else each time

| List | What it does | In English these are |
|---|---|---|
| `@changing` | Words that point at something: with one of them nothing is remembered. Without this list nothing at all is | this; it; here; today; latest; reply; translate |
| `@toggle` | “The other way round than now” | toggle; switch |
| `@clipboard` | The user speaks of what was copied, so Claude may see it | clipboard; copied; paste |

**Speech**

| List | What it does | In English these are |
|---|---|---|
| `@phantom` | The whole sentence. What the speech model invents when nobody speaks; is dropped | thanks for watching; please subscribe; subtitles by |
| `@phantom-thanks` | The same, but typed during dictation when somebody really spoke | thank you |
| `@call` | May stand before the name “Süzül” | hey; hello; ok |
| `@name` | Other ways in which the speech model writes “Süzül” in this language. No real words | suzul; sue sool |

**Dictation**

| List | What it does | In English these are |
|---|---|---|
| `@dictation` | The word for dictation. A sentence with it that ends dictation also counts at the end of a longer piece | dictation; dictating |
| `@small` | Words that begin small inside a sentence. With this list all other words keep the capital that was heard, as German needs it. Without it the first word of a piece begins small inside a sentence | the; and; is; with |
| `@sign-not-after`, `@sign-not-before` | A spoken sign is an ordinary word behind or before one of these: “a period of time” | a; the; this / of |

`@sign:` has the sign on the left. For lines, quotes and brackets a word stands before it:

```
@sign: , = komma
@sign: . = punkt
@sign: new line = neue zeile
@sign: new paragraph = neuer absatz
@sign: open „ = anführungszeichen (auf/öffnen)
@sign: close “ = anführungszeichen (zu/schließen)
@sign: open ( = klammer auf
@sign: close ) = klammer zu
```

Chinese has signs of its own there: `@sign: ， = 逗号`. Between Chinese characters Süzül writes no spaces.

**Names and words the user teaches**

| List | What it does | In English these are |
|---|---|---|
| `@ending` | May hang on a name: “Müllers” is still “Müller” | s |
| `@everyday` | Words of every day. They are never taken for a misheard name. The two hundred most frequent ones are enough; needed most where Windows has no spelling check, as for Chinese | the; and; house; today; open |
| `@no-name` | The whole name. Cannot be the name of a routine | yes; no; ok; this; what |
| `@ask` | Begins a question. “When I say work mode, what do you do” teaches nothing | what; who; how; why |

### Words that need no list

`yes`, `no`, `done`, `cancel` and the like are whole sentences. They stand in the table below and get ordinary lines: `yes = ja; gern`.

### Sentences every language should have

These English sentences do something inside Süzül. Your lines must lead to exactly them.

| What it is about | English sentences |
|---|---|
| Dictation | `start dictation`, `stop dictation`, `delete that`, `delete the last sentence`, `delete the last word` |
| Something went wrong | `that was wrong`, `undo`, `cancel`, `never mind`, `do it again`, `a little more`, `a little less`, `too much`, `do the opposite` |
| Small talk | `hello`, `good morning`, `good evening`, `good night`, `how are you`, `i'm fine`, `thanks`, `who are you`, `what can you do`, `are you there`, `sorry`, `great`, `bye`, `your settings` |
| Times | `remind me {when} to "{x}"`, `remind me to "{x}"` (Süzül asks for the time), `{when} {x}` (a command for later), `set a timer for {n} minutes`, `how much time is left`, `what timers do i have`, `snooze`, `cancel the timer`, `cancel all timers` |
| Waiting | `tell me when the download is done`, `tell me when the render is done`, `what are you watching`, `stop watching` |
| Routines | `when i say "{name}", {does}`, `my routines`, `delete the {name} routine` |
| Learning by watching | `watch me and learn`, `learn this as {name}`, `done`, `delete the last step`, `delete step {n}`, `yes`, `no`, `try it`, `ask me every time`, `ask me at step {n}`, `call it {name}`, `show the steps`, `the same`, `leave it empty`, `forget it` |
| Names and words | `learn the name {name}`, `when you hear {x}, write {y}`, `not {x}, {y}`, `you misheard, i said {x}`, `you misheard`, `what words have you learned`, `forget the word {x}`, `forget all words` |
| Copied texts | `paste what i copied`, `paste what i copied before`, `paste the link i copied` (also `phone number`, `address`, `mail`), `show what i copied`, `clear the clipboard history` |
| Text in pictures | `copy the text in the picture`, `read the text in the picture`, `copy the text on the screen`, `copy the text in the video`, `let me select the text` |
| Files | `open the {kind} i downloaded {day}`, `open the latest {kind}`, `open the {kind} called {x}`, `where is the {kind} called {x}`, `open the screenshot from {day}`, `open the {nth} one` |
| Sums | `what is {sum}`, `{sum}`, `what is {n} percent of {n2}`, `square root of {n}` |
| Numbers on the screen | `show the numbers`, `hide the numbers` |

Also `close the tab` and `close the window`: when the user says that, Süzül does not ask back.

What the programs can do (“cut here” in Premiere) comes from `xx.txt`: the translated examples work as they are written there. Write them as people would say them.

## xx.windows.txt: what Windows says

Süzül asks before it presses a button that sends, deletes, pays or publishes. It knows such buttons by their names, so every language needs them. The lists of all languages count at the same time: a German Windows stays German when somebody speaks English with Süzül. Only lists, written like the ones above. All of them have to be there.

| List | What it is | In English these are |
|---|---|---|
| `@danger` | A word anywhere in the name of a button. Süzül asks first | send; delete; buy; pay; share; uninstall; reset; do not save |
| `@danger-alone` | The same, but only as the whole name | post; leave; install |
| `@danger-typed` | The whole name, when something was typed just before | reply; comment; forward |
| `@harmless` | Holds such a word and does nothing of the kind | clear filter; reset zoom |
| `@danger-word` | In a question beside “Yes” or “OK” | deleted; overwrite; unsaved |
| `@affirm` | The whole name of a button that only agrees | yes; ok; continue; next |
| `@search-box` | At the beginning or end of the name of a box where Enter only looks something up | search; address bar; filter |
| `@message-box` | In the name of a box for messages; it is never a search box | message; comment; e-mail |
| `@search-message` | The whole name of a box that searches in messages | search mail; search chats |
| `@run-box`, `@blocked-window`, `@blocked-app`, `@blocked-app-alone` | Titles of the Run box and of Windows Security, names in the Start menu of terminals and the registry editor. Süzül never touches them | run; create new task; windows security; command prompt |
| `@private-window` | At the end of the title of a private browser window. Nothing is watched or remembered there | incognito; private browsing |
| `@secret` | A box whose content nobody but the user types | password; security code; card number |
| `@bin`, `@folder`, `@calculator` | The recycle bin; places in Explorer; the calculator, whose “clear” key deletes nothing | recycle bin; this pc, documents; calculator |

Take the words from a Windows, a browser and a mail program in this language. In `@danger` a word too many only means a question too many. In `@harmless` and `@search-box` it means one too few, so leave out what you are not sure of.

## A new language in five steps

1. Add one line to `All` in `src/Core/Tongue.cs`: the code, the name in its own language, and the region for dates and numbers.
2. Get all texts: set the environment variable `SUZUL_TEXTS` to a file name and run `build.ps1 -Tests -Only Language`. Every text stands there with its place in the source. Translate them into `lang/xx.txt`.
3. Write `lang/xx.commands.txt`: the English sentence on the left, your words on the right. Begin with `@stop`, `@and`, `@polite`, `@when:` and the table above, then the commands for windows, sound and the browser. Then `lang/xx.windows.txt`.
4. Run `build.ps1 -Tests -Only Language,Hooks`. It says what is missing, which places differ, and which sentence has two meanings.
5. Run `build.ps1`, start Süzül, choose the language in the settings and talk to it. Listen to what the speech model writes for the name, for silence and for short words, and put that into `@name`, `@phantom` and `@stop`.

Speech comes from Whisper, which knows about a hundred languages. The voice that reads answers aloud and the reading of pictures come from Windows; for some languages they have to be added in the Windows settings, and Süzül says so.
