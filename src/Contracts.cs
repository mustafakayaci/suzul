// Shared types. Every part of Süzül talks to the others only through this file.
// Language level: C# 5 (the compiler that ships with Windows). No string interpolation, no ?. , no expression bodies, no nameof.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;

namespace Suzul
{
    /// <summary>Something on screen that can be named. Bounds are physical screen pixels.</summary>
    public sealed class UiElement
    {
        public string Name = "";
        public string Norm = "";                 // TextTools.Norm(Name)
        public string Kind = "";                 // button, link, item, tab, check, combo, edit, menu, text (text = read from pixels by OCR)
        public Rect Bounds;
        public bool IsPassword;
        public bool? On;                         // state of a switch, check box or radio button; null: it has none, or nobody asked
        public AutomationElement Source;         // null when the name was read from the pixels; a text that the program itself exposes (also Kind "text") has one
    }

    /// <summary>Where a captured picture sits on the screen. "@x,y" in a plan uses picture coordinates.</summary>
    public sealed class CaptureInfo
    {
        public int X, Y, Width, Height;          // physical screen pixels
        public int ImageWidth, ImageHeight;      // pixels of the returned picture
    }

    public interface IEyes
    {
        IntPtr Target { get; set; }              // window being worked on; never Süzül's own
        CaptureInfo LastCapture { get; }
        List<UiElement> List(bool includeText);  // includeText: add OCR lines
        UiElement Find(string name, bool editOnly, int timeoutMs, Func<bool> cancelled);
        string Describe();                       // "WINDOW: title [process]\nELEMENTS: a | [edit] b | ..." ; adds "TEXT: ..." when few elements are exposed
        byte[] Capture(int maxEdge);             // JPEG of the target window; sets LastCapture
        List<IntPtr> Windows(string programName);// visible windows of a program named by the user, exact match first
        List<string> OpenWindowNames();          // short names for matching ("Chrome", "Not Defteri", ...)
        bool IsUsable(IntPtr window);            // visible, titled, not Süzül, not the desktop or taskbar
    }

    /// <summary>Click-through drawing layer over all screens. Every method returns at once and is safe from any thread. Physical pixels.</summary>
    public interface IOverlay
    {
        void Glide(Point from, Point to, int ms);        // Süzül's own glowing pointer flies there
        void Ripple(Point at);
        void Box(Rect area, string label, int ms);
        void Circle(Rect area, string label, int ms);
        void Arrow(Point to, string label, int ms);
        void Note(string text, Rect? near, int ms);      // text card; near == null: lower centre of the target screen
        void HidePointer();
        void Clear();
        bool IsOwnWindow(IntPtr h);
    }

    public enum StatusKind { Idle, Listening, Hearing, Thinking, Working, Asking, Done, Warning, Error }

    /// <summary>The visible app. Safe from any thread.</summary>
    public interface IShell
    {
        void Status(StatusKind kind, string text);
        void Partial(string words);                      // live transcript while the user speaks
        void Level(double level);                        // microphone level 0..1, about 25 times a second
        void Activity(string step);                      // the kind of step that begins now, as in PlanContext.Doing; only for the picture
        void Brain(bool connected);
        bool Confirm(string question, Func<bool> cancelled); // blocks the calling worker thread; false on Esc, No or 60 s
        void Answer(string text, Rect? about);           // something Süzül says: the card in front of the screen. about: what was pointed at, in screen pixels, to keep clear of it
    }

    /// <summary>A shell that keeps what comes by itself (a timer that is due) on the screen for longer than an answer: nobody was looking when it came. The others show it like an answer. Safe from any thread.</summary>
    public interface IAnnouncer { void Announce(string text); }

    /// <summary>A shell that tells two kinds of questions apart: a yes to these only sets or keeps something, so there is no warning that it cannot be undone. The others ask them like every question.</summary>
    public interface IAsker { bool Ask(string question, Func<bool> cancelled); }

    public interface ISpeaker { void Say(string text); void Stop(); }

    public sealed class AppEntry { public string Name; public string Id; }   // Start menu entry

    public sealed class PlanContext
    {
        public Func<bool> Cancelled = delegate { return false; };
        public Action<string> Progress = delegate { };
        public Action<string> Doing = delegate { };          // the kind of step that begins now: open, web, click, type, key, volume, media, scroll, drag, draw, look, ... It must return at once
        public Action<string, Rect?> Said = delegate { };    // a "say" or "answer" of the plan, the moment it is reached; the rectangle is what the plan pointed at last
        public bool FirstRunOfCommand = true;
        public bool Here;                        // the plan was made on this PC from the user's words, not by the brain
        public string Words = "";                // what the user said
        public string Agreed;                    // a plan the user said yes to when it was put off for later; its questions are not asked again
        public string Shown;                     // the selected text that the brain was given with the command; null: none
        public LessonRun Lesson;                 // the plan was learned by watching the user (Lesson.cs); null: an ordinary plan
    }

    public sealed class PlanResult
    {
        public bool Ok;                          // ran to the end
        public bool Verified = true;             // every step could be checked
        public bool WantsLook;                   // the plan ended with "look"
        public string Error;                     // English, for the brain, when !Ok
        public string Say;                       // last "say" text
        public string Read;                      // what a "read" step found, for the brain; WantsLook is set too
        public List<string> Done = new List<string>();
        public long FirstActionMs = -1;          // since Run started
    }

    public interface IHands
    {
        PlanResult Run(string plan, PlanContext context);   // one plan at a time; never throws
        List<AppEntry> Apps { get; }
    }

    public enum InputSource { Typed, Voice, Test }

    public sealed class IntentResult
    {
        public string Plan;                      // null: not a local command
        public string Reply;                     // answer shown without any action (time, sum); may be set with Plan == null
        public bool Complete;                    // these words are a whole command, voice may run it after the short pause
        public string Heard;                     // corrected wording, when fuzzy matching changed it
        public Func<ActContext, IntentResult> Act;   // does something inside Süzül (sets a timer, looks for a file) and says what follows: a plan, a reply, or nothing for "Claude decides". Resolve itself changes nothing
        public string Instead;                   // the user's own stored sentence that these words stand for; Claude gets it
        public LessonRun Lesson;                 // set together with Plan when the user taught it by showing it
        public bool IsLocal { get { return Plan != null || Reply != null || Act != null || Instead != null; } }
    }

    /// <summary>What an IntentResult.Act may use. It runs on the worker thread, once, when the command is really given.</summary>
    public sealed class ActContext
    {
        public Func<string, bool> Ask = delegate { return false; };   // a yes-or-no question to the user
        public Action<string> Tell = delegate { };                    // progress in the bar
        public Func<bool> Cancelled = delegate { return false; };
    }

    public sealed class IntentContext
    {
        public List<AppEntry> Apps = new List<AppEntry>();
        public Func<List<string>> WindowNames = delegate { return new List<string>(); };
        public Func<List<UiElement>> Elements = delegate { return new List<UiElement>(); };   // only call when the words need it
        public InputSource Source = InputSource.Typed;
        public DateTime Now = DateTime.Now;
        public int Numbers;                      // numbered badges on the screen right now (1..Numbers), 0: none. "5" then means "click: #5"
        public string Program = "", Title = "";  // the window worked on: name of its program file and its title, for the commands of that program
        public IntPtr Window;
        public bool Due;                         // nobody says these words now, their time has come or is still to come: they answer no open question, continue nothing, and belong to no program that happens to be in front
    }

    public interface IIntents { IntentResult Resolve(string words, IntentContext context); }

    /// <summary>What the shell and the voice loop call. The implementation owns the life of a command.</summary>
    public interface IAssistant
    {
        void Submit(string words, InputSource source);
        void Draft(string words, InputSource source);    // the user is probably about to submit exactly this
        void Stop(string reason);
        bool Busy { get; }
        bool BrainConnected { get; }
        IntentResult Preview(string words, InputSource source); // no side effects; used by voice to decide "complete"
        string SpeechHint();                             // Whisper prompt: language hint + names on screen
    }

    public interface IVoice : IDisposable
    {
        bool Available { get; }                          // engine and model found
        string Problem { get; }                          // why not, for the user
        bool Listening { get; }
        void Start();
        void Stop();
    }
}
