// What all services with a key have in common: one question, one answer, at most one quick second try, and the words for everything that can go wrong.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;

namespace Suzul
{
    /// <summary>A service that is asked with a key of the user, or a model server on this PC.</summary>
    public interface IKeyModel : IModel
    {
        /// <summary>Does this key work? Asks only what is free, and returns what the key can use. A key that belongs elsewhere is not sent. key null: the saved one. Throws like Ask.</summary>
        List<ModelChoice> Check(string key, CancellationToken cancel);
        /// <summary>Call when the user begins to speak or write: the connection is open when the words are there. Sends no key and no words, costs nothing, never waits, never throws.
        /// model: the chosen one, or empty. A server on this PC loads it into memory now instead of at the first question.</summary>
        void Warm(string model);
    }

    internal abstract class KeyModel : IKeyModel
    {
        /// <summary>Thinking counts towards the longest answer in all services, so it gets this on top.</summary>
        protected const int ThinkRoom = 2000;
        const int LongestWaitMs = 2000; internal static int ShortWaitMs = 400;
        static readonly HashSet<string> plain = new HashSet<string>();      // service and model: refused the wish to think little, so it is asked without

        readonly string service, title, usual; string best = ""; readonly CancellationTokenSource closed = new CancellationTokenSource();
        /// <summary>The address of the service without a slash at the end. The tests put a pretend server here.</summary>
        internal string Root;
        protected CancellationToken Closed { get { return closed.Token; } }

        protected KeyModel(string service, string title, string root, string usual) { this.service = service; this.title = title; Root = root; this.usual = usual; }
        public string Service { get { return service; } }
        public string Title { get { return title; } }
        public virtual bool Ready { get { return Secrets.Has(ModelServices.SecretName(service)); } }
        public void Dispose() { closed.Cancel(); }
        public virtual void Warm(string model) { if (Ready && !closed.IsCancellationRequested) Http.Warm(Root + Quiet); }
        /// <summary>A small page without a use, asked only to open the connection.</summary>
        protected virtual string Quiet { get { return "/"; } }

        /// <summary>brief: with the wish to think as little as is sensible.</summary>
        protected abstract HttpCall Question(string key, ModelRequest request, string model, bool brief, CancellationToken cancel);
        protected abstract ModelAnswer Answer(Action<string> soFar);
        /// <summary>Best first, never empty.</summary>
        protected abstract List<ModelChoice> List(string key, CancellationToken cancel);
        /// <summary>The documented codes of this service; null: the HTTP status says it.</summary>
        protected virtual ModelException Known(HttpFault f) { return null; }
        protected virtual bool DislikesBrief(HttpFault f) { return f.Status == 400; }
        protected virtual string Key()
        {
            string k = Secrets.Get(ModelServices.SecretName(service)); if (string.IsNullOrEmpty(k)) throw new ModelException(ModelTrouble.Key, Tell("{0} anahtarı yok. Ayarlardan ekler misin?", "There is no key for {0}. Please add it in the settings."));
            string wrong = ModelServices.Wrong(service, k); if (wrong != null) throw new ModelException(ModelTrouble.Key, wrong); return k;
        }

        public string Ask(ModelRequest request, Action<string> soFar, CancellationToken cancel)
        {
            if (request.Turns.Count == 0 || !request.Turns[request.Turns.Count - 1].FromUser) throw new ArgumentException("The last turn must be of the user.", "request");
            using (var all = CancellationTokenSource.CreateLinkedTokenSource(cancel, closed.Token))
            {
                CancellationToken stop = all.Token; string key = Key(), model = request.Model ?? ""; bool chosen = model.Length > 0, dropped = false; ModelException before = null;
                if (!chosen) { if (best.Length == 0) best = usual.Length > 0 ? usual : Listed(key, stop)[0].Id; model = best; }
                bool brief; lock (plain) brief = !plain.Contains(service + " " + model);
                while (true)
                {
                    if (before != null && !request.Again()) throw before; ModelAnswer answer = Answer(soFar);
                    try
                    {
                        Http.Stream(Question(key, request, model, brief, stop), answer.Take, stop); if (dropped) Plain(model);
                        if (answer.Text.Trim().Length == 0) throw new ModelException(ModelTrouble.Other, Tell("{0} boş bir yanıt gönderdi. Bir daha dener misin?", "{0} sent an empty answer. Please try again.")); return answer.Text;
                    }
                    catch (HttpFault f)
                    {
                        ModelException e = Explain(f); if (before != null || answer.Text.Length > 0) throw e; before = e;
                        if (brief && DislikesBrief(f) && (e.Trouble == ModelTrouble.Other || e.Trouble == ModelTrouble.Refused)) { brief = false; dropped = true; continue; }
                        if (!chosen && e.Trouble == ModelTrouble.NoModel) { string other = Listed(key, stop)[0].Id; if (other != model) { model = best = other; continue; } }      // the usual one was retired; a model the user chose is never replaced
                        int wait = f.RetryAfterMs; bool soon = f.MayRetry && wait <= LongestWaitMs && (e.Trouble == ModelTrouble.Busy || e.Trouble == ModelTrouble.Offline || e.Trouble == ModelTrouble.Limit && wait > 0);
                        if (!soon) throw e; if (stop.WaitHandle.WaitOne(wait > 0 ? wait : ShortWaitMs)) stop.ThrowIfCancellationRequested();
                    }
                }
            }
        }

        public List<ModelChoice> Models(CancellationToken cancel) { using (var all = CancellationTokenSource.CreateLinkedTokenSource(cancel, closed.Token)) return Listed(Key(), all.Token); }
        public virtual List<ModelChoice> Check(string key, CancellationToken cancel)
        {
            string wrong = key == null ? null : ModelServices.Wrong(service, key); if (wrong != null) throw new ModelException(ModelTrouble.Key, wrong);
            using (var all = CancellationTokenSource.CreateLinkedTokenSource(cancel, closed.Token)) return Listed(key == null ? Key() : key.Trim(), all.Token);
        }
        List<ModelChoice> Listed(string key, CancellationToken stop)
        {
            List<ModelChoice> l; try { l = List(key, stop); } catch (HttpFault f) { throw Explain(f); }
            if (l.Count == 0) throw new ModelException(ModelTrouble.NoModel, NoModelAtAll()); return l;
        }
        /// <summary>For a question beside the model itself.</summary>
        protected string Read(HttpCall c, CancellationToken cancel) { try { return Http.Read(c, cancel); } catch (HttpFault f) { throw Explain(f); } }
        protected virtual string NoModelAtAll() { return Tell("{0} hesabında kullanılabilecek bir model görünmüyor.", "There is no model your {0} account can use."); }
        protected void Plain(string model) { lock (plain) plain.Add(service + " " + model); }

        // ---------------------------------------------------------------- what went wrong, in words

        protected string Tell(string tr, string en) { return string.Format(CultureInfo.InvariantCulture, Settings.L(tr, en), title); }
        protected ModelException Trouble(ModelTrouble what, HttpFault f, string tr, string en, int laterMs = 0) { return new ModelException(what, Tell(tr, en), laterMs, f); }

        ModelException Explain(HttpFault f)
        {
            switch (f.Kind)
            {
                case FaultKind.Offline: return Unreachable(f);
                case FaultKind.Proxy: return Trouble(ModelTrouble.Offline, f, "Ağındaki vekil sunucu (proxy) bağlantıya izin vermedi. Windows'un proxy ayarına bakar mısın?", "The proxy of your network did not allow the connection. Please check the proxy setting of Windows.");
                case FaultKind.Clock: return Trouble(ModelTrouble.Offline, f, "Bilgisayarın tarihi ya da saati yanlış görünüyor, bu yüzden güvenli bağlantı kurulamadı. Hiçbir şey gönderilmedi.", "The date or time of your PC looks wrong, so no secure connection was possible. Nothing was sent.");
                case FaultKind.Certificate: return Trouble(ModelTrouble.Offline, f, "{0} ile güvenli bağlantı kurulamadı, bu yüzden hiçbir şey gönderilmedi. Araya giren bir güvenlik programı olabilir.", "No secure connection to {0} was possible, so nothing was sent. A security program may be in the way.");
                case FaultKind.Timeout: return Trouble(ModelTrouble.Busy, f, "{0} zamanında yanıt vermedi. Birazdan yeniden dene.", "{0} did not answer in time. Try again in a moment.", 2000);
                case FaultKind.Cut: return Trouble(ModelTrouble.Offline, f, "{0} ile bağlantı yarıda koptu. Bir daha dener misin?", "The connection to {0} broke off. Please try again.", 1000);
                case FaultKind.Odd: return f.Code == "web_page"
                    ? Trouble(ModelTrouble.Offline, f, "{0} yerine bir web sayfası yanıt verdi. Ağın önce giriş yapmanı istiyor olabilir.", "A web page answered instead of {0}. Your network may want you to sign in first.")
                    : Trouble(ModelTrouble.Other, f, "{0} beklenmedik bir yanıt gönderdi. Bir daha dener misin?", "{0} sent an unexpected answer. Please try again.");
            }
            ModelException known = Known(f); if (known != null) return known;
            switch (f.Status)
            {
                case 401: return BadKey(f);
                case 402: return NoMoney(f);
                case 403: return Trouble(ModelTrouble.Refused, f, "{0} buna izin vermedi. Anahtarının izinleri ya da ülken buna kapalı olabilir.", "{0} did not allow this. The permissions of your key or your country may not include it.");
                case 404: return Gone(f);
                case 413: return TooMuch(f);
                case 429: return Slower(f);
                default: return f.Status >= 500 || f.Status == 408 ? Trouble(ModelTrouble.Busy, f, "{0} şu an çok meşgul. Birazdan yeniden dene.", "{0} is very busy right now. Try again in a moment.", f.RetryAfterMs > 0 ? f.RetryAfterMs : 2000) : Trouble(ModelTrouble.Other, f, "{0} bu isteği kabul etmedi. Ayrıntı hata kaydında.", "{0} did not accept this request. The details are in the error log.");
            }
        }
        protected virtual ModelException Unreachable(HttpFault f) { return Trouble(ModelTrouble.Offline, f, "{0} hizmetine ulaşılamıyor. İnternet bağlantına bakar mısın?", "{0} cannot be reached. Please check your internet connection."); }
        protected virtual ModelException BadKey(HttpFault f) { return Trouble(ModelTrouble.Key, f, "{0} anahtarı kabul edilmedi. Silinmiş ya da eksik kopyalanmış olabilir, ayarlardan yeniden ekle.", "The {0} key was not accepted. It may have been deleted or copied in part, add it again in the settings."); }
        protected ModelException NoMoney(HttpFault f) { return Trouble(ModelTrouble.Money, f, "{0} hesabında bakiye kalmamış ya da harcama sınırına gelinmiş.", "Your {0} account has no credit left or has reached its spending limit."); }
        protected virtual ModelException Gone(HttpFault f) { return Trouble(ModelTrouble.NoModel, f, "Seçili model {0} hesabında yok ya da kaldırılmış. Ayarlardan başka bir model seç.", "The chosen model is not in your {0} account or was retired. Choose another one in the settings."); }
        protected virtual ModelException TooMuch(HttpFault f) { return Trouble(ModelTrouble.TooLong, f, "Bu istek seçili model için çok uzun oldu.", "This request is too long for the chosen model."); }
        protected ModelException Slower(HttpFault f)
        {
            if (f.RetryAfterMs <= 0) return Trouble(ModelTrouble.Limit, f, "{0} sınırına gelindi. Biraz sonra yeniden dene.", "You have reached the limit of {0}. Try again a little later.");
            return new ModelException(ModelTrouble.Limit, Tell("{0} sınırına gelindi. ", "You have reached the limit of {0}. ") + string.Format(CultureInfo.InvariantCulture, Settings.L("{0} sonra yeniden dene.", "Try again in {0}."), Time(f.RetryAfterMs)), f.RetryAfterMs, f);
        }
        static string Time(int ms)
        {
            int s = (ms + 999) / 1000; if (s < 90) return s + Settings.L(" saniye", s == 1 ? " second" : " seconds"); int m = (s + 59) / 60;
            return m < 90 ? m + Settings.L(" dakika", " minutes") : (m + 30) / 60 + Settings.L(" saat", " hours");
        }
        internal static ModelException Declined(string title) { return new ModelException(ModelTrouble.Refused, string.Format(CultureInfo.InvariantCulture, Settings.L("{0} bu isteği yanıtlamak istemedi.", "{0} did not want to answer this."), title)) { OnlyThis = true }; }
        internal static ModelException CutShort() { return new ModelException(ModelTrouble.TooLong, Settings.L("Yanıt çok uzadı ve yarıda kaldı. Daha kısa bir şey ister misin?", "The answer became too long and stopped in the middle. Can you ask for something shorter?")); }

        /// <summary>The turns a service can take: with words or a picture, and the first one of the user.</summary>
        protected static List<ModelTurn> Turns(ModelRequest r) { return r.Turns.Where(t => HasPicture(t) || !string.IsNullOrWhiteSpace(t.Text)).SkipWhile(t => !t.FromUser).ToList(); }
        protected static bool HasPicture(ModelTurn t) { return t.FromUser && t.Jpeg != null && t.Jpeg.Length > 0; }
        /// <summary>The newest of each family first, in the order of the families, then the others as they came. all: newest first.</summary>
        protected static List<T> Ranked<T>(IEnumerable<T> all, Func<T, int> family, int families)
        {
            List<T> rest = all.ToList(), first = new List<T>();
            for (int f = 0; f < families; f++) { int i = rest.FindIndex(x => family(x) == f); if (i >= 0) { first.Add(rest[i]); rest.RemoveAt(i); } }
            return first.Concat(rest).ToList();
        }
    }

    /// <summary>Puts the pieces of one answer together. Used by one thread at a time.</summary>
    internal abstract class ModelAnswer
    {
        const int Most = 200000;      // letters; no plan and no answer card is that long
        readonly Action<string> soFar; readonly StringBuilder text = new StringBuilder(); protected readonly string Title;
        protected ModelAnswer(string title, Action<string> soFar) { Title = title; this.soFar = soFar; }
        public virtual string Text { get { return text.ToString(); } }

        /// <summary>One event of the stream. true: the answer is whole.</summary>
        public bool Take(string name, string data)
        {
            if (data.Trim() == "[DONE]") return Over(); if (data.Trim().Length == 0) return false;
            object o = Json.Try(data); if (o == null) throw new HttpFault(FaultKind.Cut, mayRetry: true, code: "not_json"); return Event(name, o);
        }
        protected abstract bool Event(string name, object o);
        /// <summary>The stream says it is over without having said how the answer ended.</summary>
        protected virtual bool Over() { throw new HttpFault(FaultKind.Cut, mayRetry: true); }
        protected void Add(string piece)
        {
            if (piece.Length == 0) return; text.Append(piece); if (text.Length > Most) throw KeyModel.CutShort();
            string now = soFar == null ? "" : Text; if (now.Length > 0) soFar(now);
        }
    }
}
