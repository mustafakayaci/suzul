using System;
using System.Collections.Generic;
using System.Threading;

namespace Suzul
{
    /// <summary>One service that can answer: ChatGPT with the plan of the user, a key of the user, or a model on this PC. Chosen in the settings (Settings.Brain);
    /// without a choice the brain stays the user's own Claude app, which connects through the Bridge and needs nothing of this folder.</summary>
    public interface IModel : IDisposable
    {
        /// <summary>chatgpt, openai, anthropic, gemini, openrouter or local.</summary>
        string Service { get; }
        /// <summary>The name of the service for the user, for example "ChatGPT".</summary>
        string Title { get; }
        /// <summary>Signed in, or a key is there. Asks nobody.</summary>
        bool Ready { get; }
        /// <summary>The whole answer. soFar gets the text that has arrived up to now, on any thread. Throws ModelException, or OperationCanceledException when cancelled.</summary>
        string Ask(ModelRequest request, Action<string> soFar, CancellationToken cancel);
        /// <summary>What this account can use, the best choice for a fast assistant first. Throws like Ask.</summary>
        List<ModelChoice> Models(CancellationToken cancel);
    }

    public sealed class ModelChoice { public string Id = "", Title = ""; public bool SeesPictures = true; }

    public sealed class ModelRequest
    {
        /// <summary>The model's id; empty: the first of Models, or a good default.</summary>
        public string Model = "";
        /// <summary>The manual. The same text every time, so that services can keep it ready (prompt caching).</summary>
        public string Rules = "";
        public readonly List<ModelTurn> Turns = new List<ModelTurn>();
        public int MostTokens = 1500;
        /// <summary>Asked before the same question goes out a second time, because that may cost once more. False: it must not.</summary>
        public Func<bool> Again = delegate { return true; };
    }

    public sealed class ModelTurn { public bool FromUser; public string Text = ""; public byte[] Jpeg; }

    /// <summary>What went wrong, in a form the user can act on.</summary>
    public enum ModelTrouble { SignIn, Key, Limit, Money, Busy, Offline, Refused, TooLong, NoModel, Other }

    public sealed class ModelException : Exception
    {
        public readonly ModelTrouble Trouble; public readonly int RetryAfterMs;      // 0: trying again at once makes no sense
        /// <summary>It was about this one request; the service itself answers, so it stays "ready".</summary>
        public bool OnlyThis { get { return onlyThis || Trouble == ModelTrouble.TooLong; } set { onlyThis = value; } } bool onlyThis;
        /// <summary>text: one short sentence for the user in their language, never a key, a token or an answer of the server word for word.</summary>
        public ModelException(ModelTrouble trouble, string text, int retryAfterMs = 0, Exception cause = null) : base(text, cause) { Trouble = trouble; RetryAfterMs = retryAfterMs; }
    }
}
