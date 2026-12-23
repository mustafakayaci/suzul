// "Beni izle, öğren": the talk around a job that is shown once. Starts and ends the watching, shows the steps, takes the name, tries, corrects.
// What was learned is a routine like the others (Routines.cs), only that it has steps instead of a sentence.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Suzul
{
    /// <summary>What the bar shows while a job is watched.</summary>
    public sealed class WatchState { public bool On; public int Steps; public string Paused; }      // Paused: for the user, null while it is watching

    public sealed class Learner : IDisposable
    {
        const int TalkMs = 600000, AnswerMs = 90000;       // so long "3. adımı sil" is about the job shown last; so long "evet" or a bare name answers the question under it
        enum Open { Nothing, Try, Name, Value }

        /// <summary>The job that is talked about.</summary>
        sealed class Job { public string Name; public List<LessonStep> Steps; public List<string> Missed = new List<string>(); }

        readonly object gate = new object(); readonly Routines routines; IRecording live; string wantedName; Job job; long jobAt = -TalkMs, openAt = -AnswerMs; Open open; Job asking; List<string> answers; Job lastRun; long ranAt = -TalkMs; string running;

        internal Func<IRecording> Begin; internal Func<long> Clock = delegate { return System.Diagnostics.Stopwatch.GetTimestamp() * 1000 / System.Diagnostics.Stopwatch.Frequency; };
        /// <summary>Any thread.</summary>
        public Action<WatchState> Shown = delegate { };
        /// <summary>Something to say that belongs to no command: the watching ended by itself.</summary>
        public Action<string> Tell = delegate { };

        public Learner(Routines routines) { this.routines = routines; routines.Play = Play; }
        public bool Watching { get { lock (gate) return live != null; } }
        public void Dispose() { IRecording l; lock (gate) { l = live; live = null; } if (l != null) l.Dispose(); }

        // ---- sentences -------------------------------------------------------------------------------------------------

        static readonly Sentences starts = new Sentences().Add("start", "(şimdi/) beni izle (/ve/de/da) öğren; beni (izle/seyret); izle (/ve/de) öğren; (beni/) izleyerek öğren; beni izleyip öğren; (bunu/bu işi/şunu/şimdi yapacağımı/yapacağımı/yaptığımı) (izle ve/izle/) öğren; (sana/) (bir iş/yeni bir iş/bunu) (öğreteyim/öğreteceğim/göstereyim/göstereceğim); (sana/) bir şey (öğreteyim/öğreteceğim); (yeni iş/yeni bir iş/iş) öğren; öğrenmeye başla; (now/) watch (me/this) (and learn/); watch and learn; learn (this/from me); learn this job; let me show you (something/this/); let me teach you (something/this/); start learning; watch (closely/carefully); watch (how i do this/how i do it/what i do/what i'm doing) (and learn/); learn (how i do this/how to do this/what i do/how it's done/something new/a new job/a new trick/this task/this trick); let me show you (how/how to do this/how it's done/how i do this/a new job/a job/a trick); (i'll/i will/i want to/i'm going to) (show/teach) you (something/how/how to do this/how it's done/a new job/a trick); teach you something new");
        static readonly Sentences ends = new Sentences()
            .Add("end", "bitti; (iş/işim/tamam) bitti; tamam; tamamdır; (öğrendin/öğrendin değil) mi; öğrendin; öğrenmeyi (bitir/durdur/bırak/kapat); izlemeyi (bitir/durdur/bırak/kes); (kaydı/kayıt/kayıdı) (bitir/durdur); (işte/) (bu kadar/hepsi bu/hepsi bu kadar); yeter; dur; durdur; bitir; bitirdim; done; i'm done; i am done; all done; finished; i'm finished; that's it; that's all; that is it; that is all; stop; stop (learning/watching/recording); did you (get/learn/understand) (it/that/this); got it; enough; finish; i have finished; i've finished; that's the end; that was it; that was all; end; the end; stop now; you can stop (now/watching/)")
            .Add("drop", "vazgeç; vazgeçtim; iptal; iptal et; (bunu/) (öğrenme/unut); boş ver; cancel; cancel (it/that/this); never mind; nevermind; forget (it/this/that)")
            .Add("last", "son (adımı/adımımı/yaptığımı) (sil/unut/sayma/alma); (delete/remove/forget/undo) the last step").Add("count", "kaç adım (oldu/var); how many steps");
        static readonly Sentences talk = new Sentences()
            .Add("try", "(bir kez/bir kere/bi/) dene; (bir/bi) dene; deneyelim; denesene; şimdi dene; hadi dene; (şimdi/) yap (bakalım/); çalıştır; try (it/this/) (/once/now); (test/run) it; give it a try").Add("yes", "evet; evet dene; olur; tabii; tabi; yes; yes try it; sure; please do")
            .Add("no", "hayır; yok; şimdi değil; sonra; gerek yok; no; not now; later").Add("last", "son adımı (sil/çıkar/kaldır); (delete/remove) the last step").Add("ask", "her seferinde sor; bunu her seferinde sor; hep sor; ask (me/) (every time/each time)").Add("fixed", "(artık/) sorma; hep aynısını yaz; don't ask; do not ask")
            .Add("list", "adımları (göster/say/söyle/oku/listele); adımlar neler; (show/list) (the/) steps").Add("drop", "bunu (sil/unut); vazgeç; iptal; forget (it/this); delete (it/this); cancel");
        static readonly Sentences again = new Sentences().Add("again", "tekrar; tekrar (yap/et/dene); tekrarla; bir daha; bir (kez/kere) daha; bir daha (yap/dene); yeniden (yap/dene); aynısını yap; again; do it again; once more; one more time; repeat; repeat that");

        /// <summary>The answer to "Ne yazayım?": any words, also ones that mean something elsewhere. Asked before everything else. null: nothing was asked.</summary>
        internal IntentResult Answer(string words, Intents intents, IntentContext context)
        {
            Job j; int n; lock (gate) { if (open != Open.Value || Clock() - openAt > AnswerMs) return null; j = asking; n = answers.Count; } string text = (words ?? "").Trim(); if (text.Length == 0) return null;
            if (context.Source == InputSource.Voice) text = text.TrimEnd('.', '。', ' '); List<Word> l = Word.Read(text); bool quoted = l != null && l.Count == 1 && l[0].Quoted; if (quoted) text = text.Substring(l[0].Start, l[0].End - l[0].Start); string plain = TextTools.Compact(Foreign.EnglishOr(text));
            if (!quoted && (Transcript.IsStop(text) || plain == "vazgec" || plain == "vazgectim" || plain == "iptal" || plain == "iptalet" || plain == "cancel" || plain == "nevermind")) return new IntentResult { Complete = true, Act = delegate { Close(); return Helpers.Say(Settings.L("Tamam, yapmadım.", "All right, I did not do it."), true); } };
            LessonStep s = j.Steps.Where(delegate(LessonStep x) { return x.Ask; }).ElementAt(n); string old = Lesson.TextOf(s); if (old == "?") old = ""; if (!quoted && !string.IsNullOrEmpty(old) && (plain == "aynisi" || plain == "aynisini" || plain == "ayni" || plain == "aynisiniyaz" || plain == "thesame" || plain == "same" || plain == "sameasbefore")) text = old; else if (!quoted && (plain == "bos" || plain == "bosbirak" || plain == "leaveitempty" || plain == "empty")) text = "";
            return new IntentResult { Act = delegate(ActContext c)
            {
                // "Chrome'u aç" is hardly what belongs into the box.
                if (!quoted && intents != null && intents.IsCommand(words, context) && !c.Ask(Settings.L("“" + text + "” yazayım mı?", "Type “" + text + "”?"))) { Close(); return intents.Resolve(words, context); }
                List<string> all; lock (gate) { if (asking != j || answers.Count != n) return new IntentResult(); answers.Add(text); openAt = Clock(); all = answers.ToList(); }
                if (all.Count < j.Steps.Count(delegate(LessonStep x) { return x.Ask; })) return Helpers.Say(Question(j, all.Count), false); Close(); return Ready(j, Lesson.Fill(j.Steps, all), null);
            } };
        }
        void Close() { lock (gate) { open = Open.Nothing; asking = null; answers = null; } }

        /// <summary>null: these words are about something else.</summary>
        internal IntentResult Resolve(List<Word> l, string source, Intents intents, IntentContext context)
        {
            bool watching, talking, asked, named; lock (gate) { long now = Clock(); watching = live != null; talking = !watching && job != null && now - jobAt < TalkMs; asked = talking && open == Open.Try && now - openAt < AnswerMs; named = talking && open == Open.Name && now - openAt < AnswerMs; }
            if (watching)
            {
                string end = ends.Find(l); if (end == "end") return Act(delegate { return Finish(); }); if (end == "drop") return Act(delegate { Cancel(); return Settings.L("Tamam, izlemeyi bıraktım. Hiçbir şey saklamadım.", "All right, I stopped watching. Nothing was kept."); });
                if (end == "last") return Act(delegate { IRecording r; lock (gate) r = live; return r != null && r.DropLast() ? Settings.L("Son adımı sildim. Seni izliyorum.", "I removed the last step. Still watching.") : Settings.L("Henüz adım yok.", "There are no steps yet."); });
                if (starts.Find(l) != null || NameOf(l, source) != null) return Helpers.Say(Settings.L("Zaten izliyorum. Bitince “bitti” de.", "I am watching already. Say “done” when you have finished."), true); if (end == "count") return Act(delegate { return Settings.L(count + " adım oldu.", count + " steps so far."); });
            }
            else { string name = NameOf(l, source); if (name != null || starts.Find(l) != null || context.Source == InputSource.Voice && Misheard(l)) return Teach(name, intents, context); }
            string shown = Steps(l); if (shown != null) return Act(delegate { return Look(shown); });
            if (watching) return null; Job ran; lock (gate) ran = running == null && Clock() - ranAt < FollowUps.LifeMs ? lastRun : null; if (ran != null && again.Find(l) != null) return Start(ran, null);
            return !talking ? null : Talking(l, source, asked, named, intents, context);
        }
        static IntentResult Act(Func<string> say) { return new IntentResult { Complete = true, Act = delegate { return Helpers.Say(say(), true); } }; }

        static string Raw(List<Word> l, int from, int to, string source) { return source.Substring(l[from].Start, l[to - 1].TextEnd - l[from].Start).Trim(' ', '"', '“', '”', '\''); }
        static readonly Regex Told = new Regex(@"^(beni izle( ve)? ogren|(bunu|bu isi|sunu|isi) ogren|beni izle|izle( ve)? ogren|yeni is ogren|watch me( and learn)?|learn this( job)?|watch and learn|learn)$", RegexOptions.CultureInvariant);
        /// <summary>"Bunu öğren: rapor hazırla", "bunu rapor hazırla olarak öğren", "learn this as weekly report". null: no such sentence.</summary>
        static string NameOf(List<Word> l, string source)
        {
            for (int i = 0; i < l.Count - 1 && i < 4; i++) if (!l[i].Quoted && l[i].Colon) return Told.IsMatch(Polite.Join(l, 0, i + 1)) ? Raw(l, i + 1, l.Count, source) : null;
            int n = l.Count; if (n < 4 || n > 9) return null; string v; int k = Verbs.End(l, out v);
            if (k > 0 && v == "ogren" && (l[n - k - 1].Plain == "olarak" || l[n - k - 1].Plain == "diye" || l[n - k - 1].Plain == "adiyla") && (l[0].Plain == "bunu" || l[0].Plain == "sunu") && n - k - 1 > 1) return Raw(l, 1, n - k - 1, source);
            return l[0].Plain == "learn" && l[1].Plain == "this" && l[2].Plain == "as" ? Raw(l, 3, n, source) : null;
        }

        /// <summary>"Beni izle ören": the first two words are certain, and the third sounds like the one that belongs there.</summary>
        static bool Misheard(List<Word> l) { return l.Count > 2 && l.Count < 5 && l[0].Plain == "beni" && l[1].Plain == "izle" && l[l.Count - 1].Plain.Length > 3 && TextTools.Similarity(l[l.Count - 1].Plain, "ogren") >= 0.6; }

        /// <summary>"Rapor hazırla adımlarını göster": the name, or null.</summary>
        string Steps(List<Word> l)
        {
            if (l.Count < 2 || l.Count > 9) return null; string s = Polite.Join(l); Match m = Regex.Match(s, @"^(.+?) (?:(?:isinin |rutininin )?adimlari(?:ni goster|ni say|ni oku|ni soyle| neler| ne)|ne yapiyor)$"); if (!m.Success) m = Regex.Match(s, @"^(?:what does (.+) do|(?:show|list) (?:me )?the steps of (.+))$"); if (!m.Success) return null;
            string name = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value; Routine r = routines.Find(name); return r != null ? r.Name : null;
        }
        string Look(string name)
        {
            Routine r = routines.Find(name); if (r == null) return Settings.L("Böyle bir iş yok.", "There is no such job."); if (r.Steps == null) return Settings.L("“" + r.Name + "” dediğinde şunu yapıyorum: " + r.Does, "When you say “" + r.Name + "” I do this: " + r.Does); lock (gate) { job = new Job { Name = r.Name, Steps = r.Steps }; jobAt = openAt = Clock(); open = Open.Try; }
            return "**" + r.Name + "**\n" + Lesson.List(r.Steps, 1000) + "\n\n" + Settings.L("Yapayım mı? " + (r.Steps.Count < 2 ? "" : "“" + Some(r.Steps) + ". adımı sil” ya da ") + "“adını … yap” da diyebilirsin.", "Shall I do it? You can also say " + (r.Steps.Count < 2 ? "" : "“delete step " + Some(r.Steps) + "” or ") + "“call it …”.");
        }

        // ---- watching --------------------------------------------------------------------------------------------------

        int count;
        IntentResult Teach(string name, Intents intents, IntentContext context)
        {
            if (name != null) { name = name.Trim(); string bad = Routines.ProblemWith(name, delegate(string x) { return intents.IsCommand(x, context); }); if (bad != null) return Helpers.Say(bad, false); }
            return new IntentResult { Complete = name == null, Act = delegate(ActContext c)
            {
                bool there = name != null && routines.Find(name) != null; if (there && !c.Ask(Settings.L("“" + name + "” zaten var. Yerine yenisini öğreneyim mi?", "“" + name + "” already exists. Shall I learn it from scratch?"))) return Helpers.Say(Settings.L("Tamam, eskisi kaldı.", "All right, the old one stays."), true);
                if (Begin == null) return Helpers.Say(Settings.L("İzleme burada kullanılamıyor.", "Watching is not available here."), true);
                IRecording r; lock (gate) { if (live != null) return Helpers.Say(Settings.L("Zaten izliyorum.", "I am watching already."), true); r = live = Begin(); wantedName = name; job = null; open = Open.Nothing; count = 0; }
                r.Changed = delegate(int n, string why) { lock (gate) { if (live != r) return; count = n; } Shown(new WatchState { On = true, Steps = n, Paused = Reason(why) }); bool on; lock (gate) on = live == r; if (!on) Shown(new WatchState()); };      // it may have ended meanwhile, and the last word must not be "I am watching"
                r.Ended = delegate { bool mine; lock (gate) mine = live == r; if (mine) Tell(Finish()); };
                try { r.Start(); } catch (Win32Exception e) { lock (gate) live = null; ErrorLog.Write("watch", e); return Helpers.Say(Settings.L("Windows izlememe izin vermedi: ", "Windows did not let me watch: ") + e.Message, true); }
                Shown(new WatchState { On = true });
                return Helpers.Say(Settings.L("Seni izliyorum. İşi bir kez yap, en iyisi programı açarak başla. Bitince “bitti” de ya da Esc'e iki kez bas.\n\nŞifreleri ve özel pencereleri izlemem. Yazdıkların bu bilgisayarda, dersin içinde durur. İşi sonra yaparken takılırsam kalan adımları " + BrainNames.To + " sorarım.", "I'm watching. Do it once, and start by opening the program if you can. Say “done” or press Esc twice when you finish.\n\nI do not watch passwords or private windows. What you type stays on this PC, as part of the lesson. If I get stuck when I do the job later, I'll ask " + BrainNames.Within + " about the remaining steps."), true);
            } };
        }

        internal static string Reason(string why) { return why == null ? null : why == "password" ? Settings.L("Şifre kutusu, izlemiyorum", "Password box, not watching") : why == "above" ? Settings.L("Yönetici penceresi, göremem", "Admin window, not watching") : Settings.L("Özel pencere, izlemiyorum", "Private window, not watching"); }

        void Cancel() { IRecording r; lock (gate) { r = live; live = null; } if (r != null) { try { r.End(); } catch (TimeoutException e) { ErrorLog.Write("watch", e); } r.Dispose(); } Shown(new WatchState()); }

        /// <summary>The button in the bar.</summary>
        public void Stop() { if (Watching) Tell(Finish()); }
        /// <summary>"Dur" and Esc: an open question is over. all: the user said it, so the watching ends as well.</summary>
        public void Halt(bool all) { Close(); if (all && Watching) System.Threading.ThreadPool.QueueUserWorkItem(delegate { Stop(); }); }

        /// <summary>Ends the watching. The text is the card with the steps.</summary>
        string Finish()
        {
            IRecording r; string name; lock (gate) { r = live; live = null; name = wantedName; } if (r == null) return Settings.L("Şu an izlemiyorum.", "I am not watching now."); Shown(new WatchState());
            Recorded got; try { got = r.End(); } catch (TimeoutException e) { ErrorLog.Write("watch", e); return Settings.L("İzlediğim program yanıt vermedi, işi öğrenemedim. Bir kez daha gösterir misin?", "The program I watched did not answer, so I could not learn it. Can you show it once more?"); } finally { r.Dispose(); }
            var b = new StringBuilder(); if (got.Why == "time") b.Append(Settings.L("Beş dakika doldu, izlemeyi bıraktım.\n", "Five minutes are up, so I stopped watching.\n")); else if (got.Why == "steps") b.Append(Settings.L("Yüz adım oldu, izlemeyi bıraktım.\n", "That was a hundred steps, so I stopped watching.\n"));
            if (got.Steps.Count == 0) return b + Settings.L("Öğrenecek bir adım görmedim.", "I saw nothing to learn.") + Left(got.Missed); if (!Lesson.IsSound(got.Steps)) { ErrorLog.Write("lesson", new InvalidDataException("A step cannot be written as a plan.")); return b + Settings.L("Bu işi adımlara dökemedim. Daha kısa bir parçasını gösterir misin?", "I could not put this job into steps. Can you show me a shorter part of it?"); }
            var j = new Job { Name = name, Steps = got.Steps, Missed = got.Missed }; string kept = null; if (name != null) kept = Keep(j); lock (gate) { job = j; jobAt = openAt = Clock(); open = name == null ? Open.Name : Open.Try; } return b.Append(Card(j, kept)).ToString();
        }
        static string Left(List<string> missed) { return missed.Count == 0 ? "" : Settings.L("\n\nŞunları öğrenemedim: ", "\n\nI could not learn this: ") + string.Join(Settings.Comma, missed.ToArray()) + Settings.Dot; }

        /// <summary>The number of a step that is really there, for the example.</summary>
        static int Some(List<LessonStep> steps) { return Math.Min(3, steps.Count); }
        string Card(Job j, string problem)
        {
            var b = new StringBuilder(j.Name == null ? Settings.L("**Öğrendim.** Şunları yaptın:\n", "**Got it.** This is what you did:\n") : Settings.L("**“" + j.Name + "” işini öğrendim.**\n", "**I learned “" + j.Name + "”.**\n")).Append(Lesson.List(j.Steps, 900)).Append(Left(j.Missed));
            int value = j.Steps.FindIndex(delegate(LessonStep s) { return !s.Ask && Lesson.TextOf(s) != null && Lesson.LooksLikeValue(Lesson.TextOf(s), s.Label ?? Lesson.FieldOf(s)); }); if (value >= 0) b.Append(Settings.L("\n\n" + (value + 1) + ". adımdaki yazı değişiyorsa “her seferinde sor” de.", "\n\nIf the text in step " + (value + 1) + " changes, say “ask me every time”."));
            if (problem != null) b.Append("\n\n").Append(problem);
            string wrong = j.Steps.Count < 2 ? "" : Settings.L(" Yanlış adım varsa “" + Some(j.Steps) + ". adımı sil” de.", " If a step is wrong, say “delete step " + Some(j.Steps) + "”.");
            return b.Append(j.Name == null ? Settings.L("\n\n**Adı ne olsun?** Adını söyleyince saklarım.", "\n\n**What shall I call it?** I'll keep it once it has a name.") : Settings.L("\n\n**Bir kez deneyeyim mi?**", "\n\n**Shall I try it once?**")).Append(wrong).ToString();
        }

        /// <summary>null when it is in the file, else why not.</summary>
        string Keep(Job j) { return routines.Teach(j.Name, j.Steps) ? null : routines.Find(j.Name) == null ? Settings.L("En fazla " + Routines.Most + " iş tutabilirim. Önce birkaçını sil.", "I can keep at most " + Routines.Most + ". Delete some first.") : Settings.L("Dosyaya yazılamadı, Süzül kapanırsa unutulur.", "It could not be saved, so it is lost when Süzül closes."); }

        // ---- afterwards ------------------------------------------------------------------------------------------------

        IntentResult Talking(List<Word> l, string source, bool asked, bool named, Intents intents, IntentContext context)
        {
            Job j; lock (gate) j = job; string what = talk.Find(l);
            if (what == "yes") return asked ? Start(j, null) : null; if (what == "no") return asked ? Act(delegate { Close(); return Settings.L("Tamam. “" + j.Name + "” demen yeter.", "All right. Just say “" + j.Name + "”."); }) : null;
            if (what == "try") return Start(j, null); if (what == "list") return Act(delegate { return Card(j, null); }); if (what == "last") return Change(j, j.Steps.Count, "drop");
            if (what == "ask") return Change(j, 0, "ask"); if (what == "fixed") return Change(j, 0, "fixed");
            if (what == "drop") { if (!asked && !named) return null; return new IntentResult { Complete = true, Act = delegate(ActContext c) { if (j.Name != null && !c.Ask(Settings.L("“" + j.Name + "” işini unutayım mı?", "Forget the job “" + j.Name + "”?"))) return Helpers.Say(Settings.L("Tamam, duruyor.", "All right, it stays."), true); if (j.Name != null) routines.Delete(j.Name); lock (gate) { if (job == j) job = null; open = Open.Nothing; } return Helpers.Say(Settings.L("Unuttum.", "Forgotten."), true); } }; }
            string s = Polite.Join(Verbs.Plain(l)), told; int step = StepOf(s, out told); if (step != 0) return Change(j, step, told);
            string to = NewName(l, source); if (to == null && named && l.Count <= 5 && !Polite.Quotes(l)) { if (intents.IsCommand(source, context)) return null; string bare = Raw(l, 0, l.Count, source); if (Routines.ProblemWith(bare, null) != null) return null; return new IntentResult { Act = delegate(ActContext c) { return c.Ask(Settings.L("Adı “" + bare + "” olsun mu?", "Shall I call it “" + bare + "”?")) ? Helpers.Say(Call(j, bare, intents, context), true) : new IntentResult(); } }; }
            if (to == null && named && l.Count == 1 && l[0].Quoted) to = Raw(l, 0, 1, source); return to == null ? null : new IntentResult { Act = delegate { return Helpers.Say(Call(j, to, intents, context), true); } };
        }

        static readonly Regex Numbered = new Regex(@"^(?:(\d{1,3})(?:inci|uncu|nci|ncu)?|(\p{L}+)) adim(?:i|da|daki yaziyi|daki)? (?:(sil|cikar|kaldir)|(?:her seferinde |hep |bana )?(sor)|(sorma))$|^(?:(delete|remove)|(ask)(?: me)? (?:at|in|for)|(don't ask) (?:at|in)) step (\d{1,3})(?: every time)?$", RegexOptions.CultureInvariant);
        static readonly string[] ordinals = { "ilk", "birinci", "ikinci", "ucuncu", "dorduncu", "besinci", "altinci", "yedinci", "sekizinci", "dokuzuncu", "onuncu" };
        /// <summary>"3. adımı sil", "üçüncü adımda her seferinde sor". 0: no such sentence.</summary>
        internal static int StepOf(string s, out string what)
        {
            what = null; Match m = Numbered.Match(s); if (!m.Success) return 0; int n = 0; if (m.Groups[1].Success) n = int.Parse(m.Groups[1].Value); else if (m.Groups[9].Success) n = int.Parse(m.Groups[9].Value); else { n = Array.IndexOf(ordinals, m.Groups[2].Value); if (n < 0) return 0; if (n == 0) n = 1; }
            what = m.Groups[3].Success || m.Groups[6].Success ? "drop" : m.Groups[4].Success || m.Groups[7].Success ? "ask" : "fixed"; return n;
        }

        /// <summary>"Adını rapor hazırla yap", "adı rapor hazırla olsun", "call it weekly report". null: no such sentence.</summary>
        static string NewName(List<Word> l, string source)
        {
            int n = l.Count; if (n < 3 || n > 9 || l[0].Quoted) return null; string first = l[0].Plain, last = l[n - 1].Quoted ? "" : l[n - 1].Plain;
            if ((first == "adini" || first == "ismini") && (last == "yap" || last == "koy") || (first == "adi" || first == "ismi") && last == "olsun") { int to = l[n - 2].Plain == "olarak" ? n - 2 : n - 1; return to > 1 ? Raw(l, 1, to, source) : null; }
            return (first == "call" || first == "name") && (l[1].Plain == "it" || l[1].Plain == "this") ? Raw(l, 2, n, source) : null;
        }

        string Call(Job j, string to, Intents intents, IntentContext context)
        {
            string bad = Routines.ProblemWith(to, delegate(string x) { return intents.IsCommand(x, context); }); if (bad != null) { lock (gate) openAt = Clock(); return bad; } string was; lock (gate) was = j.Name;
            if (was != null) { bad = routines.Rename(was, to, null); if (bad != null) return bad; lock (gate) { j.Name = to; jobAt = openAt = Clock(); open = Open.Try; } return Settings.L("Adı artık “" + to + "”. Bir kez deneyeyim mi?", "It is called “" + to + "” now. Shall I try it once?"); }
            if (routines.Find(to) != null) { lock (gate) openAt = Clock(); return Settings.L("“" + to + "” zaten var. Başka bir ad söyle.", "“" + to + "” already exists. Choose another name."); }
            lock (gate) j.Name = to; bad = Keep(j); if (bad != null && routines.Find(to) == null) { lock (gate) { j.Name = null; openAt = Clock(); } return bad; } lock (gate) { jobAt = openAt = Clock(); open = Open.Try; }
            return Settings.L("Sakladım. Bundan sonra “" + to + "” demen yeter. Bir kez deneyeyim mi?", "Saved. From now on, just say “" + to + "”. Shall I try it once?") + (bad == null ? "" : "\n" + bad);
        }

        IntentResult Change(Job j, int n, string what)
        {
            return Act(delegate
            {
                List<LessonStep> steps = j.Steps.ConvertAll(delegate(LessonStep s) { return s.Copy(); }); string said; if (n > steps.Count) return Settings.L("O kadar adım yok, " + steps.Count + " adım var.", "There are only " + steps.Count + " steps.");
                if (what == "drop")
                {
                    if (steps.Count == 1) return Settings.L("Tek adım o. İstersen “bunu unut” de.", "That is the only step. Say “forget it” to drop the whole job."); string gone = Lesson.Words(steps[n - 1]); LessonPlace at = steps[n - 1].At; if (at != null && at.Hand != null && n < steps.Count) { if (steps[n].At == null) steps[n].At = new LessonPlace(); if (steps[n].At.Hand == null) steps[n].At.Hand = at.Hand; } steps.RemoveAt(n - 1); said = Settings.L("Sildim: ", "Removed: ") + gone + Settings.Dot;
                }
                else
                {
                    List<LessonStep> texts = n > 0 ? steps.GetRange(n - 1, 1) : steps.Where(delegate(LessonStep s) { return what == "fixed" ? s.Ask : Lesson.TextOf(s) != null && Lesson.LooksLikeValue(Lesson.TextOf(s), s.Label ?? Lesson.FieldOf(s)); }).ToList(); if (n == 0 && texts.Count == 0 && what == "ask") texts = steps.Where(delegate(LessonStep s) { return Lesson.TextOf(s) != null; }).ToList(); texts = texts.Where(delegate(LessonStep s) { return Lesson.TextOf(s) != null; }).ToList();
                    if (texts.Count == 0) return n > 0 ? Settings.L("Bu adımda yazı yok.", "Nothing is typed in this step.") : Settings.L("Bu işte yazı yok.", "Nothing is typed in this job."); if (what == "fixed" && texts.Exists(delegate(LessonStep s) { return s.Ask && (Lesson.TextOf(s) == "?" || Lesson.TextOf(s) == ""); })) return Settings.L("Ne yazdığını tam göremedim, o yüzden sormam gerekiyor.", "I did not see all of what you typed, so I have to ask.");
                    foreach (LessonStep s in texts) s.Ask = what == "ask"; said = what == "ask" ? Settings.L("Tamam, her seferinde sorarım.", "All right, I will ask every time.") : Settings.L("Tamam, hep aynısını yazarım.", "All right, I will always type the same thing.");
                }
                bool open_; lock (gate) { j.Steps = steps; jobAt = openAt = Clock(); open_ = j.Name == null; open = open_ ? Open.Name : Open.Try; } string bad = open_ ? null : Keep(j); return said + "\n" + Card(new Job { Name = j.Name, Steps = steps }, bad);
            });
        }

        // ---- doing it --------------------------------------------------------------------------------------------------

        /// <summary>The name of a learned job was said.</summary>
        internal IntentResult Play(Routine r, string heard) { return Start(new Job { Name = r.Name, Steps = r.Steps }, heard); }

        IntentResult Start(Job j, string heard)
        {
            if (Watching) return Helpers.Say(Settings.L("Önce izlemeyi bitirelim: “bitti” de.", "Let's finish watching first: say “done”."), true);
            if (!j.Steps.Exists(delegate(LessonStep s) { return s.Ask; })) return Ready(j, j.Steps, heard);
            return new IntentResult { Complete = true, Heard = heard, Act = delegate { lock (gate) { asking = j; answers = new List<string>(); open = Open.Value; openAt = Clock(); } return Helpers.Say(Question(j, 0), true); } };
        }
        IntentResult Ready(Job j, List<LessonStep> steps, string heard) { var run = new LessonRun(j.Name, steps); return new IntentResult { Plan = run.Plan, Lesson = run, Complete = true, Heard = heard }; }
        static string Question(Job j, int n)
        {
            LessonStep s = j.Steps.Where(delegate(LessonStep x) { return x.Ask; }).ElementAt(n); string box = Lesson.FieldOf(s) ?? s.Label, old = Lesson.TextOf(s); if (old == "?") old = "";
            return (box == null ? Settings.L("Ne yazayım?", "What shall I type?") : Settings.L("“" + box + "” kutusuna ne yazayım?", "What shall I put into “" + box + "”?")) + (string.IsNullOrEmpty(old) ? "" : Settings.L("\nGeçen sefer “" + old + "” yazmıştın. Aynısı için “aynısı” de.", "\nLast time it was “" + old + "”. Say “the same” to use it again."));
        }

        /// <summary>The assistant is about to run a plan. While watching, what it does is a part of the job.</summary>
        internal void Starting(string plan, LessonRun lesson) { lock (gate) { running = plan; if (lesson != null) { lastRun = new Job { Name = lesson.Name, Steps = lesson.Steps }; } else lastRun = null; if (open == Open.Try && lesson != null) open = Open.Nothing; } }
        /// <summary>Something that Süzül does without a plan, such as a script in Photoshop: while watching, the card must say that this step is missing.</summary>
        internal Func<ActContext, IntentResult> Around(Func<ActContext, IntentResult> act, string words) { return delegate(ActContext c) { IntentResult x = act(c); IRecording r; lock (gate) r = live; if (r != null && x != null && x.Plan == null) r.Own("script: " + words); return x; }; }
        internal void Ended(bool good) { IRecording r; string plan; lock (gate) { r = live; plan = running; running = null; ranAt = Clock(); if (!good) lastRun = null; } if (r != null && good && plan != null) r.Own(plan); }
    }
}
