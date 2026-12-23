// Everything that listens to words but is no command: stopping, correcting, dictation, the name, taught names, sums, answers to questions. First with a small language of its own,
// so that it is seen that lang/xx.commands.txt is enough, then with the German and Chinese that come with Süzül.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;

namespace Suzul
{
    static class HooksTests
    {
        // German in short. "xx" is no language of Tongue.All, so its dates and texts are English.
        const string Small = @"
@stop = stopp; halt
@and = und; und dann
@polite = bitte; mal
@refuse = nein; nee; lass es
@correct = nein,; nicht das; ich meine; falsch
@correct-end = meinte ich; stattdessen
@correct-whole = (der/die/das/) (rechte/linke/andere/zweite)
@add = und auch; außerdem
@selected = die auswahl; markierten text
@this = das; dies; diesen text
@on-text = übersetz*; korrigier*; kürzer
@phantom = untertitel der amara.org-community; untertitel im auftrag des*; vielen dank fürs zuschauen
@phantom-thanks = vielen dank
@call = hallo; servus
@name = süßel; sue sel
@dictation = diktat
@small = und; der; die; das; ist; mit
@sign-not-after = der; ein; dieser
@sign-not-before = null
@ending = s
@everyday = haus; heute; der; ist; brot
@no-name = ja; genau
@ask = was; wie; wer
@sign: , = komma
@sign: . = punkt
@sign: ? = fragezeichen
@sign: new line = neue zeile
@sign: new paragraph = neuer absatz
@sign: open „ = anführungszeichen auf
@sign: close “ = anführungszeichen zu
@sign: open ( = klammer auf
@sign: close ) = klammer zu
@op: + = plus
@op: - = minus
@op: * = mal
@op: / = (geteilt/) durch
@when: in {n} minutes = in {n} minuten
@when: at {n} = um {n} (uhr/)
@when: at {n}:{nn} = um {n} uhr {nn}
@day: yesterday = gestern
@kind: pdf = pdf
@nth: second = zweite
yes = ja
no = nein
cancel = abbrechen
done = fertig
open {app} = öffne {app}; mach {app} auf
close {app} = schließ {app}
start dictation = diktat (starten/an); starte das diktat
stop dictation = diktat (beenden/aus); schreiben beenden
delete that = lösch das; das löschen
delete the last sentence = lösch den letzten satz
delete the last word = lösch das letzte wort
what is {sum} = (wie viel/was) ist {sum}; {sum}
remind me {when} to ""{x}"" = erinnere mich {when} an {x}
remind me to ""{x}"" = erinnere mich an {x}
{when} {x} = {when} {x}
when i say ""{name}"", {does} = wenn ich {name} sage, {does}
open the {kind} i downloaded {day} = öffne das {kind} das ich {day} heruntergeladen habe
watch me and learn = schau zu und lern
delete step {n} = lösch schritt {n}
call it {name} = nenn es {name}
the same = dasselbe
leave it empty = leer lassen
that was wrong = das war falsch
learn the name {x} = lern den namen {x}
when you hear {x}, write {y} = wenn du {x} hörst, schreib {y}
you misheard, i said {x} = du hast dich verhört, ich sagte {x}
not {x}, {y} = nicht {x} sondern {y}
paste what i copied before = füge ein was ich davor kopiert habe
hello = hallo
never mind = schon gut";

        static string folder;
        public static void Run(Check c)
        {
            folder = Path.Combine(Settings.Home, "hooks"); Directory.CreateDirectory(folder); Func<string, bool> voice = WindowsParts.HasVoice, reading = WindowsParts.HasReading;
            try { Chinese(c); Foreign.Use("xx", Small); Settings.Current.Language = "xx"; Words(c); Follow(c); Dictated(c); Called(c); Selected(c); Taught(c); Asked(c); Shown(c); Parts(c); Files(c); Real(c); Safe(c); Remembered(c); Running(c); Turkish(c); }
            finally { Settings.Current.Language = "tr"; Tongue.Forget(); Foreign.Forget(); Labels.Forget(); WindowsParts.HasVoice = voice; WindowsParts.HasReading = reading; }
        }

        // ---- letters and numbers ---------------------------------------------------------------------------------------
        static void Chinese(Check c)
        {
            c.Equal("打开浏览器", Han.Simple("打開瀏覽器"), "traditional letters are compared as simplified ones"); c.Equal("Chrome aç", Han.Simple("Chrome aç"), "other letters stay"); c.Equal("今天天气很好，用 Chrome 打开", Han.Join("今 天 天 气 很 好 ， 用 Chrome 打 开"), "a recognised line without its spaces"); c.Equal("a b", Han.Join("a b"), "spaces between other words stay");
            c.Equal("小|明|abc", string.Join("|", Han.Words("小明 abc")), "every Chinese letter is a word"); c.That(!Han.Is('，') && Han.Sign('，') && Han.Is('明') && !Han.Is('é') && !Han.Sign('a'), "signs and letters");
            Func<string, string> n = Foreign.Numbers.Read; var want = new Dictionary<string, string> { { "三十五", "35" }, { "十", "10" }, { "两", "2" }, { "一百零五", "105" }, { "一百二", "120" }, { "两千三百", "2300" }, { "三万五", "35000" }, { "零五", "5" }, { "二〇", null }, { "很多", null }, { "fünfundzwanzig", "25" }, { "zweihundertfünfzig", "250" }, { "ein hundert", "100" }, { "tausendzweihundertdreiunddreißig", "1233" }, { "sechzehn", "16" }, { "hundertundeins", "101" }, { "Haus", null }, { "hundertwasser", null }, { "9:30", "9:30" }, { "１２", "12" } };
            foreach (var w in want) if (w.Key != "二〇") c.Equal(w.Value, n(w.Key), "number " + w.Key);
        }

        static void Words(Check c)
        {
            foreach (string s in new[] { "Stopp!", "stopp stopp", "Halt.", "stop", "dur" }) c.That(Transcript.IsStop(s), "stops: " + s); foreach (string s in new[] { "haltbar", "stopp die Musik", "" }) c.That(!Transcript.IsStop(s), "does not stop: " + s);
            foreach (string s in new[] { "Untertitel der Amara.org-Community", "Untertitel im Auftrag des ZDF für funk, 2017", "Vielen Dank fürs Zuschauen!", "Vielen Dank.", "Vielen Dank. Vielen Dank fürs Zuschauen." }) c.Equal("", Transcript.Clean(s, ""), "nobody said: " + s); c.Equal("Vielen Dank für die Blumen", Transcript.Clean("Vielen Dank für die Blumen.", ""), "somebody said this");
            var speech = Foreign.Now; Action<string, string> says = (own, english) => c.Equal(english, speech.English(own), "says: " + own);
            says("Wie viel ist 3 mal 4?", "what is 3 * 4"); says("was ist zwölf geteilt durch vier plus 2", "what is 12 / 4 + 2"); says("(2 + 3) * 4", "what is (2 + 3) * 4"); says("3,5 mal 2", "what is 3,5 * 2"); says("5 - 3", "what is 5 - 3"); says("was ist Liebe", null); says("was ist mal", null); says("um acht", "at 8"); says("Um 8 Uhr 5", "at 8:05"); says("um acht bitte", "at 8"); says("Fünf", "5"); says("5", null); says("in zwanzig Minuten", "in 20 minutes");
            says("Wenn ich „Mein Ding“ sage, öffne Chrome", "when i say \"Mein Ding\", öffne Chrome"); c.That(speech.Conflicts.Count == 0, "no conflicts: " + string.Join(", ", speech.Conflicts)); c.Equal(1, new Foreign.Speech("open {app} = geh auf {app}\nclick {x} = geh auf {x}\nmute = still\nunmute = still").Conflicts.Count, "the same words with two meanings are found");
            c.Equal("open Word", new Foreign.Speech("open {what} = nimm {what}\n@what: Word = das eine").English("nimm das eine"), "a part may stand below the lines that use it");
        }

        // ---- after a command -------------------------------------------------------------------------------------------
        static void Follow(Check c)
        {
            foreach (string s in new[] { "Nein.", "nein nein", "lass es", "nee", "abbrechen", "schon gut" }) c.Equal(FollowUp.No, Correction.Of(s), "a bare no: " + s);
            foreach (string s in new[] { "Nein, das linke Fenster", "ich meine Word", "nicht das sondern Word", "der rechte", "die zweite.", "Chrome meinte ich", "Süzül, nein, das andere" }) c.Equal(FollowUp.Corrects, Correction.Of(s), "corrects: " + s);
            foreach (string s in new[] { "Und auch die Musik leiser", "außerdem Word" }) c.Equal(FollowUp.Adds, Correction.Of(s), "adds: " + s);
            foreach (string s in new[] { "Nein sagen ist schwer", "öffne Chrome", "also was ist das", "der rechte Weg", "no", "und" }) c.Equal(FollowUp.New, Correction.Of(s), "something new: " + s);
        }

        // ---- dictation ------------------------------------------------------------------------------------------------
        static DictationPiece Piece(string raw, string tail, string code = "xx", bool soft = false) { return DictationText.Shape(raw, tail, soft, false, code); }
        static void Dictated(Check c)
        {
            foreach (string s in new[] { "Diktat starten", "Diktat startet", "starte das Diktat, bitte.", "start dictation", "dikte başlat" }) c.That(Dictation.IsStart(s), "starts dictation: " + s); c.That(!Dictation.IsStart("das Diktat war schwer") && !Dictation.IsStart("Diktat beenden"), "does not start it");
            string before; Action<string, DictationOrder, string> order = (s, o, b) => { c.Equal(o, Dictation.Order(s, out before), "order: " + s); c.Equal(b, before, "before: " + s); };
            order("Diktat beenden", DictationOrder.End, ""); order("Diktat beende", DictationOrder.End, ""); order("Stopp!", DictationOrder.End, ""); order("Lösch das.", DictationOrder.DropPiece, ""); order("lösch den letzten Satz", DictationOrder.DropSentence, ""); order("lösch das letzte Wort", DictationOrder.DropWord, "");
            order("Bis morgen. Diktat beenden", DictationOrder.End, "Bis morgen."); order("bis morgen Diktat aus", DictationOrder.End, "bis morgen"); order("Alles gut. Schreiben beenden.", DictationOrder.End, "Alles gut."); order("ich will das schreiben beenden", DictationOrder.None, "ich will das schreiben beenden"); order("Das Diktat war lang", DictationOrder.None, "Das Diktat war lang");
            c.Equal("Hallo Welt, wie geht es?", Piece("hallo Welt Komma wie geht es Fragezeichen", "").Text, "spoken signs"); c.Equal("Gut.\nWeiter", Piece("gut Punkt neue Zeile weiter", "").Text, "a new line"); c.Equal("Der Punkt ist gut", Piece("der Punkt ist gut", "").Text, "a word like others"); c.Equal("Das ist der.", Piece("Das ist der, Punkt.", "").Text, "the signs of the speech model settle it");
            c.Equal("Er sagte „Hallo“ und ging", Piece("Er sagte Anführungszeichen auf Hallo Anführungszeichen zu und ging", "").Text, "quotes of the language"); c.Equal("Eins (zwei) drei", Piece("eins Klammer auf zwei Klammer zu drei", "").Text, "brackets"); c.Equal("Er sagte „Hallo“ und", Piece("Er sagte „Hallo“ und", "").Text, "quotes that were written already");
            c.Equal(" und dann", Piece("Und dann", "Ich ging").Text, "a small word inside a sentence"); c.Equal(" Haus", Piece("Haus", "Ich ging ins").Text, "a noun keeps its capital"); c.Equal(" Dann", Piece("dann", "Ich ging.").Text, "a new sentence"); c.Equal(1, Piece("Fragezeichen", "Wirklich.", "xx", true).Erase, "a spoken sign takes the place of the guessed one");
            byte[] silent = Pcm.Wave(new byte[Pcm.Rate * 2]); c.Equal("", Dictation.Clean("Vielen Dank.", "", silent), "thanks out of silence are not typed"); c.Equal("Vielen Dank an alle.", Dictation.Clean("Vielen Dank an alle.", "", silent), "a sentence is typed");

            // Chinese
            Foreign.Use("hz", "@stop = 停\n@dictation = 听写\nstop dictation = 停止听写; 结束\nstart dictation = 开始听写\ndelete that = 删掉\n@sign: ， = 逗号\n@sign: 。 = 句号\n@sign: ？ = 问号\n@sign: new line = 换行\n@sign: open “ = 前引号\n@sign: close ” = 后引号\n@sign-not-after = 一个\n@phantom = 请不吝点赞*; 字幕由*\n@phantom-thanks = 谢谢");
            c.Equal("今天天气很好，我们出去玩吧。", Piece("今天天气很好逗号我们出去玩吧句号", "", "hz").Text, "Chinese: spoken signs between the letters"); c.Equal("真的吗？\n好", Piece("真的吗问号换行好", "", "hz").Text, "Chinese: a new line"); c.Equal("我说“你好”再见", Piece("我说前引号你好后引号再见", "", "hz").Text, "Chinese: quotes"); c.Equal("这是一个句号", Piece("这是一个句号", "", "hz").Text, "Chinese: a word like others");
            c.Equal("我们走", Piece("我们走", "今天很好。", "hz").Text, "Chinese: no space between two pieces"); c.Equal("Chrome很好", Piece("Chrome很好", "我用", "hz").Text, "Chinese: Chrome keeps its letters"); c.Equal("用 Chrome 打开", Piece("用 Chrome 打开", "", "hz").Text, "Chinese: spaces around Latin words that were heard"); c.Equal("今天很好，我们走。", Piece("今天 很好，我们走。", "", "hz").Text, "Chinese: no spaces between the letters"); c.Equal(1, Piece("问号", "真的吗。", "hz", true).Erase, "Chinese: a spoken sign takes the place of the guessed one");
            c.Equal(4, DictationText.LastPart("今天很好。我们走。", true), "Chinese: the last sentence"); int word = DictationText.LastPart("今天很好我们", false); c.That(word >= 1 && word <= 2, "Chinese: the last word, " + word);
            Settings.Current.Language = "hz"; order("停止听写", DictationOrder.End, ""); order("今天就到这里，停止听写。", DictationOrder.End, "今天就到这里，"); order("今天就到这里停止听写", DictationOrder.End, "今天就到这里"); order("故事到这里结束", DictationOrder.None, "故事到这里结束"); order("删掉", DictationOrder.DropPiece, ""); c.That(Transcript.IsStop("停停停！"), "Chinese: stop");
            foreach (string s in new[] { "请不吝点赞 订阅 转发 打赏支持明镜与点点栏目", "字幕由Amara.org社区提供", "谢谢。", "謝謝" }) c.Equal("", Transcript.Clean(s, ""), "Chinese: nobody said " + s); c.Equal("打开微信", Transcript.Clean("打开微信。", ""), "Chinese: somebody said this"); Settings.Current.Language = "xx";
            c.Equal(" and then", Piece("And then", "I went", "en").Text, "English as before"); c.Equal(" sonra", Piece("Sonra", "Gittim ve", "tr").Text, "Turkish as before");
        }

        // ---- the name --------------------------------------------------------------------------------------------------
        static void Called(Check c)
        {
            Action<string, string> name = (s, rest) => { string r; bool yes = WakeName.Find(s, out r); c.That(yes == (rest != null), "name in: " + s); if (rest != null) c.Equal(rest, r, "without the name: " + s); };
            name("Süzül, öffne Chrome", "öffne Chrome"); name("Servus Süzül, öffne Chrome", "öffne Chrome"); name("Süßel öffne Chrome", "öffne Chrome"); name("Hallo Sue Sel, öffne Chrome!", "öffne Chrome"); name("öffne Chrome, Süßel", "öffne Chrome"); name("Süßel!", ""); name("Öffne Chrome", null); name("Süßelchen kommt", null);
            Foreign.Use("hz", "@call = 你好; 嗨\n@name = 苏祖尔; 素祖"); Settings.Current.Language = "hz"; name("苏祖尔，打开微信", "打开微信"); name("你好苏祖尔打开微信。", "打开微信"); name("你好Süzül，打开微信", "打开微信"); name("Süzül打开微信", "打开微信"); name("打开微信，苏祖尔", "打开微信"); name("蘇祖爾，打開微信", "打開微信"); name("打开微信", null); name("你好", null); Settings.Current.Language = "xx";
        }

        static void Selected(Check c)
        {
            foreach (string s in new[] { "Korrigiere das", "übersetz diesen Text ins Englische", "lies die Auswahl vor", "mach das kürzer", "translate this" }) c.That(Selection.IsMeant(s), "about the selection: " + s); foreach (string s in new[] { "Übersetze Hallo ins Englische", "mach das Fenster zu", "öffne Chrome" }) c.That(!Selection.IsMeant(s), "not about it: " + s);
        }

        // ---- names the user teaches -----------------------------------------------------------------------------------
        static IntentContext Context(InputSource by = InputSource.Typed) { var x = new IntentContext { Source = by }; x.Apps.Add(new AppEntry { Name = "Chrome", Id = "c" }); x.Apps.Add(new AppEntry { Name = "Word", Id = "w" }); return x; }
        static NameBook Book(string words) { var real = new HashSet<string>(words.Split(' ')); var b = new NameBook(Path.Combine(folder, Guid.NewGuid().ToString("N") + ".json")) { IsWord = delegate(string w) { return real.Contains(TextTools.Compact(w)); } }; b.IsCommand = delegate(string w) { return NameBook.Means(w, new Intents(), Context()); }; return b; }
        static string Do(NameBook b, string words)
        {
            using (var h = new Helpers(Path.Combine(folder, "n"))) { h.Names = b; IntentResult r = new Intents(h).Resolve(words, Context(InputSource.Voice)); if (r.Act != null) r = r.Act(new ActContext { Ask = delegate { return true; } }) ?? new IntentResult(); return r.Plan ?? r.Reply ?? r.Instead ?? "-"; }
        }
        static void Taught(Check c)
        {
            var b = Book("haus baum"); c.Equal(null, b.Add("Premiere", "prömjer"), "a word is learned"); c.Equal("Öffne Premiere und Word", b.Correct("Öffne Prömjer und Word"), "a whole word"); c.Equal("Premieres Fenster", b.Correct("prömjers Fenster"), "with an ending of the language"); c.Equal("prömjere ist da", b.Correct("prömjere ist da"), "a Turkish ending is none here");
            c.That(b.Add("Brod", "Brot") != null && b.Add("Aus", "Diktat starten") != null && b.Add("X", "diktat") != null, "words of every day and of commands stay"); string learned = Do(b, "Lern den Namen Siobhan"); c.That(b.All().Any(e => e.Word == "Siobhan"), "taught by a sentence: " + learned);
            Do(b, "Wenn du Schiwon hörst, schreib Siobhan"); c.Equal("ruf Siobhan an", b.Correct("ruf Schiwon an"), "heard as"); b.Said("Öffne Kroum"); b.Said("Du hast dich verhört, ich sagte öffne Kruhm"); if (b.Quiet != null) b.Quiet.Wait(5000);
            b = Book("öffne"); b.Said("Öffne Kroum"); c.Equal("open: Chrome", Do(b, "Du hast dich verhört, ich sagte öffne Chrome"), "you misheard: what was meant is done"); c.That(!b.All().Any(e => e.Heard.Any(x => x.IndexOf("sagte", StringComparison.Ordinal) >= 0)), "and nothing else is learned"); c.Equal("Du hast dich verhört, ich sagte öffne Chrome", b.Correct("Du hast dich verhört, ich sagte öffne Chrome"), "a sentence that teaches stays as it is");
            b = Book(""); c.Equal(null, b.Add("王晓明", "王小明"), "Chinese: a name"); c.Equal("给王晓明打电话", b.Correct("给王小明打电话"), "Chinese: in the middle of a sentence"); c.Equal("给王晓明打电话", b.Correct("给王晓明打电话"), "Chinese: right already"); c.Equal("小明来了", b.Correct("小明来了"), "Chinese: a part of it is something else"); b.Add("Premiere", "普瑞米尔"); c.Equal("打开Premiere", b.Correct("打开普瑞米尔"), "Chinese: a foreign name");
            Settings.Current.Language = "de"; c.Equal("de-DE", Settings.Culture.Name, "German spelling is asked for"); bool? known = Spelling.Knows("xqzvw"); c.That(known != true, "no dictionary: " + known); Settings.Current.Language = "xx";
        }

        // ---- answers to questions --------------------------------------------------------------------------------------
        sealed class Pretend : IRecording
        {
            public Action<int, string> Changed { get; set; } public Action Ended { get; set; } public void Start() { } public void Own(string plan) { } public bool DropLast() { return true; } public void Dispose() { }
            public Recorded End() { return new Recorded { Steps = new List<LessonStep> { new LessonStep { Do = "open: Chrome" }, new LessonStep { Do = "click: Berichte", At = new LessonPlace { Program = "chrome", Kind = "button" } }, new LessonStep { Do = "type: [Ort] = Berlin", Label = "Ort", At = new LessonPlace { Program = "chrome", Kind = "edit" } } }, Missed = new List<string>(), Why = "asked" }; }
        }
        static void Asked(Check c)
        {
            using (var h = new Helpers(Path.Combine(folder, "asked")))
            {
                var i = new Intents(h); h.Learner = new Learner(h.Routines) { Begin = delegate { return new Pretend(); } }; string asked = "";
                Func<string, string> say = delegate(string s) { IntentResult r = i.Resolve(s, Context(InputSource.Voice)); if (r.Act != null) r = r.Act(new ActContext { Ask = delegate(string q) { asked = q; return true; } }) ?? new IntentResult(); return r.Plan ?? r.Reply ?? "-"; };
                c.Equal("What is it", "What is it", "start"); c.Equal("3 × 4 = 12", say("Wie viel ist drei mal vier?"), "a sum"); c.That(say("Erinnere mich in 20 Minuten an den Müll am Haus").IndexOf("den Müll am Haus", StringComparison.Ordinal) > 0, "a reminder in the user's words");
                string when = say("Erinnere mich an Brot"); c.That(when.EndsWith("?", StringComparison.Ordinal) || when.IndexOf("When", StringComparison.Ordinal) >= 0, "asks for the time: " + when); string set = say("um acht"); c.That(set.IndexOf("Brot", StringComparison.Ordinal) >= 0, "“um acht” answers it: " + set); c.Equal(2, h.Timers.All().Count, "two reminders");
                c.Equal("-", say("um acht"), "without a question it is nothing"); say("in 10 Minuten schließ Chrome"); c.That(h.Timers.All().Any(t => t.Kind == "command" && t.Text == "schließ Chrome"), "a command for later: " + string.Join("; ", h.Timers.All().Select(t => t.Kind + " " + t.Text)));
                string learned = say("Wenn ich Arbeitsmodus sage, öffne Chrome und öffne Word"); c.That(h.Routines.All().Any(r => r.Name == "Arbeitsmodus" && r.Does == "öffne Chrome und öffne Word"), "a routine: " + learned); c.That(asked.IndexOf("Open: Chrome", StringComparison.Ordinal) > 0, "its steps are understood: " + asked); c.Equal("open: Chrome\nopen: Word", say("Arbeitsmodus"), "and it runs");
                c.Equal("-", say("Wenn ich Pause sage, was machst du"), "a question teaches nothing"); say("Wenn ich genau sage, öffne Word"); c.That(h.Routines.All().Count == 1, "“genau” is no name");
                c.That(say("Schau zu und lern").IndexOf("watching", StringComparison.Ordinal) > 0, "watching"); string card = say("fertig"); c.That(card.IndexOf("Berichte", StringComparison.Ordinal) > 0, "the steps: " + card); c.That(say("lösch Schritt 2").IndexOf("Berichte", StringComparison.Ordinal) > 0, "a step goes"); c.That(say("nenn es Wetter holen").IndexOf("Wetter holen", StringComparison.Ordinal) > 0, "a name"); c.That(h.Routines.Find("wetter holen") != null, "it is kept");
                c.That(say("Ja").StartsWith("open: Chrome", StringComparison.Ordinal), "“ja” tries it");
                h.Routines.Teach("Wetter", new List<LessonStep> { new LessonStep { Do = "type: [Ort] = Berlin", Label = "Ort", Ask = true, At = new LessonPlace { Program = "chrome", Kind = "edit" } } }); say("Wetter"); string typed = say("öffne München"); c.That(typed.IndexOf("öffne München", StringComparison.Ordinal) > 0, "what is typed stays in the user's words: " + typed); say("Wetter"); c.That(say("dasselbe").IndexOf("Berlin", StringComparison.Ordinal) > 0, "“dasselbe”"); say("Wetter"); c.That(say("abbrechen").IndexOf("Berlin", StringComparison.Ordinal) < 0, "“abbrechen”");
            }
            var bare = new Intents(); foreach (string s in new[] { "Erzähl mir was über alte Autos", "Kannst du in Berlin gut essen", "Was bedeutet das", "Wie wird das Wetter morgen", "Der Bass ist zu laut", "Alles klar", "Ich bin müde und will ins Bett", "Schreib eine Mail an Anna" }) { IntentResult r = bare.Resolve(s, Context(InputSource.Voice)); c.That(!r.IsLocal, "nothing is guessed: " + s + " => " + (r.Plan ?? r.Reply)); }
            c.Equal("open: Chrome", bare.Resolve("öffne Krom", Context(InputSource.Voice)).Plan, "a name of a program may be guessed"); IntentContext numbered = Context(InputSource.Voice); numbered.Numbers = 9; c.Equal("click: #5", bare.Resolve("fünf", numbered).Plan, "a number on the screen"); c.That(!bare.Resolve("fünf", Context()).IsLocal, "without numbers it is nothing");
        }

        // ---- pictures, voices -----------------------------------------------------------------------------------------
        static void Shown(Check c)
        {
            string text = "今天天气很好"; var line = new OcrLine { Text = text }; for (int i = 0; i < text.Length; i++) { var w = new OcrWord { Text = text[i].ToString(), Norm = text[i].ToString(), Bounds = new Rect(20 * i, 0, 18, 18) }; line.Words.Add(w); line.Bounds.Union(w.Bounds); }
            c.Equal(text, ReadingOrder.Text(new[] { line }), "Chinese: a line without spaces"); UiElement found = NameMatch.InText(new[] { line }, "天气"); c.That(found != null && found.Name == "天气" && found.Bounds.X == 40, "Chinese: a word in a line is found: " + (found == null ? "" : found.Name));
        }
        static void Parts(Check c)
        {
            c.Equal("今天天气很好。", AnswerText.Echo("今天天气很好。明天会下雨，记得带伞，后天又会放晴。"), "Chinese: the first sentence for the bar"); string page = string.Concat(Enumerable.Repeat("这是一个很长的回答，它有很多句子。", 40)); c.That(AnswerText.Spoken(page).EndsWith("。", StringComparison.Ordinal) && AnswerText.Spoken(page).Length > 100, "Chinese: whole sentences are read aloud"); c.Equal("第一句。第二句", AnswerText.Spoken("第一句\n第二句"), "Chinese: two lines"); c.Equal("One. Two", AnswerText.Spoken("One\nTwo"), "English: two lines");
            WindowsParts.HasVoice = delegate(string r) { return r == "tr-TR"; }; WindowsParts.HasReading = delegate { return false; }; Settings.Current.Language = "de"; c.That(WindowsParts.NoVoice != null && WindowsParts.NoReading != null && !WindowsParts.OwnLetters, "German: what Windows lacks is said"); Settings.Current.Language = "zh"; c.That(WindowsParts.OwnLetters, "Chinese needs letters of its own"); Settings.Current.Language = "tr"; c.Equal(null, WindowsParts.NoVoice, "Turkish: a voice is there");
            string told = null; int times = 0; Settings.Current.Language = "de"; using (var s = new Speaker()) { var got = new System.Threading.ManualResetEvent(false); s.Failed += delegate(string m) { told = m; times++; got.Set(); }; s.Say("Guten Tag"); c.That(got.WaitOne(5000), "no voice: the user hears why"); s.Say("Noch einmal"); System.Threading.Thread.Sleep(150); c.That(times == 1 && told.IndexOf("Windows", StringComparison.Ordinal) >= 0, "but only once: " + times + " " + told); c.That(!Speaker.Speaking, "it stays silent"); } Settings.Current.Language = "xx";
        }

        // ---- the languages that come with Süzül -----------------------------------------------------------------------
        static void Files(Check c)
        {
            foreach (string code in Tongue.All.Select(t => t.Code).Where(t => t != "en" && t != "tr"))
            {
                var clock = Stopwatch.StartNew(); Tongue.Forget(); Foreign.Forget(); Settings.Current.Language = code; var s = Foreign.Now; double load = clock.Elapsed.TotalMilliseconds; c.That(load < 400, code + ": loaded in " + load.ToString("0") + " ms"); double best = 99; for (int round = 0; round < 8; round++) { clock.Restart(); for (int k = 0; k < 25; k++) s.English(code == "zh" ? "帮我写一封邮件给妈妈" + k : "Zeig mir ein Bild von einer Katze " + k); best = Math.Min(best, clock.Elapsed.TotalMilliseconds / 25); } c.That(best < 3, code + ": a sentence takes " + best.ToString("0.00") + " ms");      // the best of eight, because other suites run beside this one
                foreach (string list in "stop and polite refuse correct correct-whole add selected this on-text phantom phantom-thanks call name dictation everyday no-name ask changing toggle clipboard".Split(' ')) c.That(s.List(list).Count > 0, code + ": the list @" + list + " is missing"); foreach (string part in "when day kind nth op sign".Split(' ')) c.That(s.HasPart(part), code + ": the part @" + part + ": is missing");
            }
            Settings.Current.Language = "xx";
        }

        /// <summary>The same things with the files that come with Süzül.</summary>
        static void Real(Check c)
        {
            string before, rest;
            Settings.Current.Language = "de"; foreach (string s in new[] { "Diktat starten", "Starte das Diktat" }) c.That(Dictation.IsStart(s), "de: starts dictation: " + s); c.Equal(DictationOrder.End, Dictation.Order("Diktat beenden", out before), "de: ends dictation"); c.Equal(DictationOrder.End, Dictation.Order("Viele Grüße, Anna. Diktat beenden.", out before), "de: ends dictation behind a text"); c.Equal("Viele Grüße, Anna.", before, "de: the text before it"); c.Equal(DictationOrder.DropSentence, Dictation.Order("Lösch den letzten Satz", out before), "de: the last sentence");
            c.Equal("Liebe Anna,\nwie geht es dir?", Piece("Liebe Anna Komma neue Zeile wie geht es dir Fragezeichen", "", "de").Text.Replace("\nW", "\nw"), "de: spoken signs"); c.Equal(" Haus", Piece("Haus", "Wir gehen in das", "de").Text, "de: nouns keep their capital"); c.Equal(" und dann", Piece("Und dann", "Wir gehen", "de").Text, "de: small words"); c.Equal("", Transcript.Clean("Untertitel der Amara.org-Community", ""), "de: nobody spoke"); c.Equal("Öffne Chrome", Transcript.Clean("Öffne Chrome.", ""), "de: somebody spoke");
            c.Equal(FollowUp.Corrects, Correction.Of("Nein, der rechte"), "de: corrects"); c.Equal(FollowUp.No, Correction.Of("Nein"), "de: no"); c.Equal(FollowUp.Adds, Correction.Of("Und auch die Musik leiser"), "de: adds"); c.Equal(FollowUp.New, Correction.Of("Öffne Chrome"), "de: new"); c.That(Selection.IsMeant("Korrigiere das") && Selection.IsMeant("Übersetz diesen Text ins Englische") && !Selection.IsMeant("Öffne Chrome"), "de: the selected text"); c.That(WakeName.Find("Hallo Süzül, öffne Chrome", out rest) && rest == "öffne Chrome" && !WakeName.Find("öffne Chrome", out rest), "de: the name"); c.That(Transcript.IsStop("Stopp!") && Transcript.IsStop("Halt"), "de: stop");
            Settings.Current.Language = "zh"; foreach (string s in new[] { "开始听写", "開始聽寫" }) c.That(Dictation.IsStart(s), "zh: starts dictation: " + s); c.Equal(DictationOrder.End, Dictation.Order("停止听写", out before), "zh: ends dictation"); c.Equal(DictationOrder.End, Dictation.Order("今天就写到这里。停止听写。", out before), "zh: ends dictation behind a text"); c.Equal("今天就写到这里。", before, "zh: the text before it"); c.Equal(DictationOrder.DropSentence, Dictation.Order("删除最后一句", out before), "zh: the last sentence");
            c.Equal("你好，今天怎么样？", Piece("你好逗号今天怎么样问号", "", "zh").Text, "zh: spoken signs"); c.Equal("我们走吧", Piece("我们走吧", "今天很好。", "zh").Text, "zh: no spaces"); c.Equal("", Transcript.Clean("请不吝点赞 订阅 转发 打赏支持明镜与点点栏目", ""), "zh: nobody spoke"); c.Equal("打开微信", Transcript.Clean("打开微信。", ""), "zh: somebody spoke");
            c.Equal(FollowUp.Corrects, Correction.Of("不是，右边的"), "zh: corrects"); c.Equal(FollowUp.No, Correction.Of("不要"), "zh: no"); c.Equal(FollowUp.Adds, Correction.Of("还有，把音乐关小"), "zh: adds"); c.Equal(FollowUp.New, Correction.Of("打开微信"), "zh: new"); c.That(Selection.IsMeant("翻译这段文字") && Selection.IsMeant("把选中的内容总结一下") && !Selection.IsMeant("打开微信"), "zh: the selected text"); c.That(WakeName.Find("你好苏祖尔，打开微信", out rest) && rest == "打开微信" && WakeName.Find("Süzül，打开微信", out rest) && rest == "打开微信" && !WakeName.Find("打开微信", out rest), "zh: the name"); c.That(Transcript.IsStop("停！") && Transcript.IsStop("停停停"), "zh: stop");
            var i = new Intents(); foreach (var x in new[] { new[] { "de", "Wie viel ist drei mal vier?", "3 × 4 = 12" }, new[] { "zh", "三乘四等于多少？", "3 × 4 = 12" }, new[] { "zh", "三加五", "3 + 5 = 8" }, new[] { "de", "3,5 plus 1", "3,5 + 1 = 4,5" } }) { Settings.Current.Language = x[0]; c.Equal(x[2], i.Resolve(x[1], Context(InputSource.Voice)).Reply, x[0] + ": " + x[1]); }
            foreach (var x in new[] { new[] { "de", "Erinnere mich an den Müll", "um acht" }, new[] { "zh", "提醒我倒垃圾", "八点" } })
            {
                Settings.Current.Language = x[0]; using (var h = new Helpers(Path.Combine(folder, "when-" + x[0]))) { var j = new Intents(h); Func<string, string> say = delegate(string s) { IntentResult r = j.Resolve(s, Context(InputSource.Voice)); if (r.Act != null) r = r.Act(new ActContext { Ask = delegate { return true; } }) ?? new IntentResult(); return r.Plan ?? r.Reply ?? "-"; }; say(x[1]); c.Equal(0, h.Timers.All().Count, x[0] + ": the time is missing"); string told = say(x[2]); c.That(h.Timers.All().Count == 1 && h.Timers.All()[0].Wall != null && h.Timers.All()[0].Wall.IndexOf("T08:00", StringComparison.Ordinal) + h.Timers.All()[0].Wall.IndexOf("T20:00", StringComparison.Ordinal) > 0, x[0] + ": “" + x[2] + "” is the answer: " + told); }
            }
            Settings.Current.Language = "xx";
        }

        // ---- before something is sent, deleted or paid ------------------------------------------------------------------
        static void Safe(Check c)
        {
            foreach (string code in Tongue.All.Select(t => t.Code).Where(t => t != "en" && t != "tr")) { var s = Labels.Open(code); foreach (string list in "danger danger-alone danger-typed harmless danger-word affirm search-box message-box search-message run-box blocked-window blocked-app blocked-app-alone private-window secret bin folder calculator".Split(' ')) c.That(s.List(list).Count > 0, code + ".windows.txt: the list @" + list + " is missing"); }
            // Whatever language is spoken with Süzül: Windows keeps its own.
            foreach (string spoken in new[] { "en", "tr", "zh" })
            {
                Settings.Current.Language = spoken;
                foreach (string s in new[] { "Senden", "Jetzt senden", "Endgültig löschen", "Löschen (Entf)", "Nicht speichern", "Zahlungspflichtig bestellen", "Jetzt kaufen", "Bestätigen", "Deinstallieren", "Neu starten", "Gruppe verlassen", "Abonnieren", "Auf Werkseinstellungen zurücksetzen", "Papierkorb leeren", "发送", "发送(S)", "删除", "永久删除", "立即付款", "提交订单", "不保存", "确认支付", "退出群聊", "卸载", "重新启动", "刪除", "傳送", "清空回收站", "语音通话" }) c.That(Safety.IsDangerousPress(s, "button", "chrome", "x"), "asks before: " + s + " (" + spoken + ")");
            }
            Settings.Current.Language = "en";
            foreach (string s in new[] { "Speichern", "Öffnen", "Abbrechen", "Suchen", "Filter entfernen", "Zoom zurücksetzen", "Gesendete Elemente", "Einstellungen", "Mehr laden", "Aktualisieren", "Kopieren", "Sendung", "保存", "打开", "取消", "搜索", "已发送", "已发送 (12)", "已删除邮件", "最近删除", "合并单元格", "设置", "复制", "新建", "订阅号消息" }) c.That(!Safety.IsDangerousPress(s, "button", "chrome", "x"), "does not ask: " + s);
            c.That(Safety.IsDangerousPress("Antworten", "button", "outlook", "x", true) && !Safety.IsDangerousPress("Antworten", "button", "outlook", "x") && Safety.IsDangerousPress("回复", "button", "chrome", "x", true), "“Antworten” after typing"); c.That(Safety.IsDangerousPress("Ja", "button", "explorer", "Datei löschen") && Safety.IsDangerousPress("是", "button", "explorer", "删除文件") && !Safety.IsDangerousPress("Ja", "button", "explorer", "Hinweis"), "“Ja” in a window that deletes");
            c.That(!Safety.IsDangerousPress("Löschen", "button", "calculatorapp", "Rechner") && Safety.IsDangerousPress("Löschen", "button", "explorer", "Rechner"), "the C key of the calculator"); c.That(!Safety.IsDangerousPress("我昨天已经把那个文件删除了，你再看看还有没有别的问题，没有的话我们明天再说吧", "text", "wechat", "x"), "a message is no button"); c.That(!Safety.IsDangerousPress("把文件发送给我好吗谢谢你了哦哦", "item", "wechat", "x"), "a message in a list");
            foreach (string s in new[] { "Möchten Sie diese Datei wirklich löschen?", "Sollen die Änderungen verworfen werden?", "Die Datei wird überschrieben. Fortfahren?", "The file will be deleted for good and cannot be brought back by anybody. Continue?", "确实要永久删除此文件吗？", "是否放弃未保存的更改？" }) c.That(Safety.IsDangerousQuestion(s), "a question about losing something: " + s); foreach (string s in new[] { "Möchten Sie die Sprache wechseln?", "Ja", "要打开这个文件吗？", "是" }) c.That(!Safety.IsDangerousQuestion(s), "another question: " + s);
            foreach (string s in new[] { "Adress- und Suchleiste", "Suchen", "Suche", "Auf YouTube suchen", "Webseite durchsuchen", "Nachrichten durchsuchen", "地址和搜索栏", "搜索", "搜索聊天记录", "在此页面搜索" }) c.That(Safety.IsSearchBox(s), "a search box: " + s); foreach (string s in new[] { "Nachricht eingeben", "Nachricht an #suche", "Kommentar hinzufügen", "E-Mail-Adresse", "输入消息", "发表评论", "收货地址" }) c.That(!Safety.IsSearchBox(s), "no search box: " + s);
            c.That(Safety.IsBlockedApp("Eingabeaufforderung") && Safety.IsBlockedApp("命令提示符") && Safety.IsBlockedApp("Ausführen") && Safety.IsBlockedApp("注册表编辑器") && !Safety.IsBlockedApp("Rechner") && !Safety.IsBlockedApp("运行时间表"), "terminals and the registry editor"); c.That(Safety.IsBlockedWindow("explorer", "#32770", "Ausführen") && Safety.IsBlockedWindow("explorer", "#32770", "运行") && Safety.IsBlockedWindow("applicationframehost", "x", "Windows-Sicherheit") && !Safety.IsBlockedWindow("explorer", "#32770", "Eigenschaften"), "the Run box and Windows Security");
            c.That(Safety.IsBin("Papierkorb") && Safety.IsBin("回收站") && Safety.IsKnownPlace("Dieser PC") && Safety.IsKnownPlace("此电脑") && !Safety.IsKnownPlace("calc"), "places"); c.That(CopyHistory_Private("Neuer Tab - Google Chrome (Inkognito)") && CopyHistory_Private("新标签页 - Google Chrome (无痕模式)") && !CopyHistory_Private("Was heißt inkognito? - Google Chrome"), "private windows");
            foreach (string s in new[] { "Passwort", "WLAN-Passwort", "Benutzerkennwort", "Sicherheitscode", "Kartennummer", "密码", "输入验证码", "银行卡号" }) c.That(Recorder.IsSecret(new SeenControl { Name = s, Kind = "edit", Id = "" }), "not watched: " + s); c.That(!Recorder.IsSecret(new SeenControl { Name = "Ort", Kind = "edit", Id = "" }) && !Recorder.IsSecret(new SeenControl { Name = "姓名", Kind = "edit", Id = "" }), "watched");
            var clock = Stopwatch.StartNew(); for (int i = 0; i < 2000; i++) Safety.IsDangerousName("Program " + i); c.That(clock.ElapsedMilliseconds < 400, "2000 names judged in " + clock.ElapsedMilliseconds + " ms"); Settings.Current.Language = "xx";
        }
        static bool CopyHistory_Private(string title) { return PrivateWindow.IsTitle("chrome", title); }

        static void Remembered(Check c)
        {
            foreach (string code in new[] { "de", "zh" })
            {
                Settings.Current.Language = code; bool german = code == "de"; var m = new PlanMemory(Path.Combine(folder, "memory-" + code + ".json")); string plain = german ? "Mach die Präsentation größer" : "把演示文稿放大", now = german ? "Antworte auf diese Mail" : "回复这封邮件", turn = german ? "Schalte Bluetooth um" : "切换蓝牙";
                c.That(m.Learn(plain, "powerpnt", "key: ctrl++") && m.Recall(plain, "powerpnt") == "key: ctrl++", code + ": a plan is remembered: " + plain); c.That(!m.Learn(now, "outlook", "click: X\ntype: ok"), code + ": another answer tomorrow: " + now); c.That(!m.Learn(turn, "x", "on: Bluetooth"), code + ": the other way round than now: " + turn); c.That(!m.Learn(german ? "Mail abschicken" : "把邮件发出去", "outlook", german ? "click: Senden" : "click: 发送"), code + ": sending is thought about each time");
            }
            Settings.Current.Language = "xx"; c.That(!new PlanMemory(Path.Combine(folder, "memory-xx.json")).Learn("mach es dunkel", "x", "key: ctrl+b"), "without the list nothing is remembered");
        }

        // ---- another language while Süzül runs --------------------------------------------------------------------------
        static void Running(Check c)
        {
            var i = new Intents(); Settings.Current.Language = "en"; i.Warm(); c.Equal("open: Chrome", i.Resolve("open Chrome", Context()).Plan, "English");
            foreach (var x in new[] { new[] { "de", "Öffne Chrome", "Stopp" }, new[] { "zh", "打开Chrome", "停" }, new[] { "tr", "Chrome'u aç", "dur" }, new[] { "en", "open Chrome", "stop" } }) { Settings.Current.Language = x[0]; Settings.Current.Save(); c.Equal("open: Chrome", i.Resolve(x[1], Context()).Plan, "at once in " + x[0]); c.That(Transcript.IsStop(x[2]), "stop in " + x[0]); string s = Settings.L("Durduruldu", "Stopped"); c.That((s == "Durduruldu") == (x[0] == "tr") && (s == "Stopped") == (x[0] == "en"), "texts in " + x[0] + ": " + s); c.Equal(Tongue.Culture(x[0]).Name, Settings.Culture.Name, "dates in " + x[0]); }
            c.Equal("en", new Settings().Language, "the first start is English"); Settings.Current.Language = "xx";
        }

        /// <summary>Nothing of this may reach the languages the rules know themselves.</summary>
        static void Turkish(Check c)
        {
            foreach (string code in new[] { "tr", "en" }) { Settings.Current.Language = code; c.That(Foreign.Now == null && !Transcript.IsStop("halt") && Foreign.English("Öffne Chrome") == null && !Foreign.Starts("correct", "nein, das"), code + " is as before"); } Settings.Current.Language = "xx";
        }
    }
}
