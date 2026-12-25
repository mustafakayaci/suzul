// The bar, the answer card and the drawing layer of the Mac as windows, on a pretended screen: what they do when something happens. Nothing of it is visible.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Suzul
{
    static class MacBarTests
    {
        sealed class App : Application { public override void Initialize() { Styles.Add(new Avalonia.Themes.Simple.SimpleTheme()); foreach (var s in Look.Styles()) Styles.Add(s); Look.Apply(this); } }
        sealed class Fake : IAssistant
        {
            public readonly List<string> Got = new List<string>(); public int Stops; public volatile bool Works;
            public void Submit(string words, InputSource source) { lock (Got) Got.Add(words); } public void Draft(string words, InputSource source) { } public void Stop(string why) { Stops++; } public bool Busy { get { return Works; } } public bool BrainConnected { get { return true; } } public IntentResult Preview(string words, InputSource source) { return null; } public string SpeechHint() { return ""; }
        }
        /// <summary>The real loop of the main thread for a while, with its timers.</summary>
        static void Pump(int ms) { var f = new DispatcherFrame(); var draw = new DispatcherTimer(TimeSpan.FromMilliseconds(12), DispatcherPriority.Render, delegate { AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }); draw.Start(); DispatcherTimer.RunOnce(delegate { f.Continue = false; }, TimeSpan.FromMilliseconds(ms)); Dispatcher.UIThread.PushFrame(f); draw.Stop(); }
        static bool Until(Func<bool> yes, int ms = 2500) { var w = Stopwatch.StartNew(); while (w.ElapsedMilliseconds < ms) { if (yes()) return true; Pump(12); } return yes(); }
        static void Press(Button b) { b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }

        public static void Run(Check c)
        {
            UiNative.PretendMonitors = delegate { return new List<UiMonitor> { new UiMonitor { Device = "screen 0", Bounds = new System.Windows.Rect(0, 0, 1440, 900), Work = new System.Windows.Rect(0, 25, 1440, 800), Primary = true } }; }; Theme.Force(ThemeKind.Light, true); Bar.TakeKeys = false; Settings.Current.PrepareEarly = false;
            AppBuilder.Configure<App>().UseSkia().UseHarfBuzz().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting(); try { Bars(c); Cards(c); Drawings(c); } finally { UiNative.PretendMonitors = null; Bar.TakeKeys = true; Settings.Current.PrepareEarly = true; }
        }

        static void Bars(Check c)
        {
            var a = new Fake(); var pages = new List<string>(); using (var bar = new Bar(delegate { return a; }, delegate { return null; }) { OpenSettings = pages.Add })
            {
                bar.Show(); Pump(300); System.Windows.Rect r = bar.ScreenRect; c.That(r.Y >= 25 && r.Y < 60 && Math.Abs(r.X + r.Width / 2 - 720) < 2, "it stands at the top in the middle: " + r); c.That(Until(delegate { return bar.View.Model.Brain; }), "it asks whether a brain is there");
                bar.Status(StatusKind.Working, "Hesap Makinesi açılıyor"); c.That(Until(delegate { return bar.View.Stop.IsEffectivelyVisible && bar.View.Words.Text == "Hesap Makinesi açılıyor"; }), "it says what it does, with a button to stop"); r = bar.ScreenRect; c.That(r.Width >= 400 && r.Height > 50, "and is larger then: " + r); a.Works = true; Press(bar.View.Stop); c.That(Until(delegate { return a.Stops > 0; }), "the button stops"); a.Works = false;

                // A question: nothing counts in the first moment, "no" is the way out, and nobody waits for ever.
                foreach (bool yes in new[] { true, false }) { Task<bool> asked = Task.Run(delegate { return bar.Confirm("“Rapor.docx” gönderilsin mi?", null); }); c.That(Until(delegate { return bar.IsAsking && bar.View.Yes.IsEffectivelyVisible; }), "a question is on the bar"); Press(bar.View.Yes); Pump(60); c.That(!asked.IsCompleted, "a press that was not meant for it does not count"); Pump(420); Press(yes ? bar.View.Yes : bar.View.No); c.That(Until(delegate { return asked.IsCompleted; }) && asked.Result == yes, "the answer is " + (yes ? "yes" : "no")); }
                bool over = false; Task<bool> gone = Task.Run(delegate { return bar.Confirm("Olsun mu?", delegate { return over; }); }); Until(delegate { return bar.IsAsking; }); over = true; c.That(Until(delegate { return gone.IsCompleted; }) && !gone.Result, "cancelled is no"); c.That(Until(delegate { return !bar.IsAsking; }), "and the question goes");
                Task<bool> one = Task.Run(delegate { return bar.Confirm("Bir", null); }); Until(delegate { return bar.IsAsking; }); Task<bool> two = Task.Run(delegate { return bar.Confirm("İki", null); }); Pump(480); Press(bar.View.No); Until(delegate { return one.IsCompleted; }); c.That(Until(delegate { return bar.View.Model.Asked != null && bar.View.Model.Asked.Text == "İki"; }), "two questions come one after the other"); Pump(450); Press(bar.View.No); Until(delegate { return two.IsCompleted; });

                // Typing.
                bar.Status(StatusKind.Idle, ""); bar.Open(); Pump(200); c.That(bar.View.Model.Focused && bar.View.Input.IsEffectivelyVisible, "opened, it has the keyboard"); var w = (Window)TopLevel.GetTopLevel(bar.View.Root); bar.View.Input.Focus(); Pump(60); w.KeyTextInput("saat kaç"); Pump(80); c.Equal("saat kaç", bar.View.Written, "what is typed stands there"); w.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r"); c.That(Until(delegate { lock (a.Got) return a.Got.Count == 1 && a.Got[0] == "saat kaç"; }), "Enter sends it"); c.Equal("", bar.View.Written, "and the box is empty again");
                w.KeyPress(Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null); Pump(40); c.Equal("saat kaç", bar.View.Written, "the arrow up brings it back"); w.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null); Pump(40); c.Equal("", bar.View.Written, "Esc clears it"); w.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null); Pump(80); c.That(!bar.View.Model.Focused, "the next Esc gives the keyboard back"); Press(bar.View.Gear); c.That(pages.SequenceEqual(new[] { "general" }), "the settings open"); Press(bar.View.Brain); c.Equal("claude", pages.Last(), "and the page of the brain");
                bar.Status(StatusKind.Done, "Ses %40 yapıldı · 0,2 sn · burada"); Pump(120); c.That(bar.View.Words.Inlines != null && bar.View.Words.Inlines.Count == 2, "time and way stand small beside the result"); bar.PutAway(); c.That(Until(delegate { return bar.ScreenRect.IsEmpty; }), "put away it covers nothing"); bar.Status(StatusKind.Error, "Olmadı"); c.That(Until(delegate { return !bar.ScreenRect.IsEmpty; }), "a problem brings it back");
                bar.Partial("masaüstündeki"); c.That(Until(delegate { return bar.View.Model.Kind == StatusKind.Hearing; }), "words that are heard are shown"); bar.Partial(""); Pump(60);
            }
        }

        static void Cards(Check c)
        {
            var bar = new System.Windows.Rect(642, 31, 156, 34); var talked = new List<bool>(); using (var card = new AnswerCard { Bar = delegate { return bar; }, Talking = talked.Add })
            {
                card.Answer("Bu bir **cevap**.\n\n- Bir\n- İki", null); c.That(Until(delegate { return !card.ScreenRect.IsEmpty; }), "an answer comes"); System.Windows.Rect r = card.ScreenRect; c.That(r.X >= 0 && r.Right <= 1440 && r.Y >= 25 && r.Bottom <= 825 && !LabelPlacer.Cuts(r, bar), "on the screen, and not over the bar: " + r); c.That(Until(delegate { return talked.Count == 2; }), "it talks, and stops when the text stands there"); c.That(card.View.Root.Opacity > 0.9, "it can be seen");
                card.Answer("Bir başkası, biraz daha uzun olan bir cevap.", null); Pump(400); c.That(card.View.Page.Plain.StartsWith("Bir başkası"), "the next answer takes its place"); bar = new System.Windows.Rect(card.ScreenRect.X, card.ScreenRect.Y, 440, 60); card.Status(StatusKind.Idle); c.That(Until(delegate { return !LabelPlacer.Cuts(card.ScreenRect, bar); }), "it makes room for the bar");
                r = card.ScreenRect; card.MakeWay(new System.Windows.Point(r.X + 20, r.Y + 20)); Pump(250); c.That(card.View.Root.Opacity < 0.6 && !card.ScreenRect.IsEmpty, "it fades while something under it is clicked"); c.That(Until(delegate { return card.View.Root.Opacity > 0.9; }, 3000), "and comes back"); Press(card.View.Close); c.That(Until(delegate { return card.ScreenRect.IsEmpty; }), "the cross closes it"); c.That(Until(delegate { return card.View.Root.Opacity < 0.02; }), "softly");
                Theme.Force(ThemeKind.Light, false); card.Answer("Kısa.", null); c.That(Until(delegate { return !card.ScreenRect.IsEmpty && card.View.Root.Opacity > 0.99; }, 500), "without animations it is there at once"); card.Close(); c.That(Until(delegate { return card.ScreenRect.IsEmpty; }), "and gone at once"); Theme.Force(ThemeKind.Light, true);
            }
        }

        static void Drawings(Check c)
        {
            using (var o = new Overlay()) { o.Glide(new System.Windows.Point(100, 100), new System.Windows.Point(500, 400), 120); o.Box(new System.Windows.Rect(300, 300, 120, 40), "Burası", 400); o.Note("Bir not", null, 400); Pump(700); o.HidePointer(); o.ScreensChanged(); o.Ripple(new System.Windows.Point(50, 50)); Pump(400); o.Clear(); Pump(300); c.That(true, "drawings come and go"); }
        }
    }
}
