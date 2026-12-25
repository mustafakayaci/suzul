// Connects what has to do with words: learned names, copied texts and the text in pictures.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Threading;

namespace Suzul
{
    static class TextParts
    {
        /// <summary>Call once, before the first command. The returned action ends them.</summary>
        public static Action Start(Helpers helpers, Intents intents, Assistant assistant, Hands hands, VoiceLoop voice, Eyes eyes, ScreenSampler sampler, Dispatcher ui, SettingsOptions options)
        {
            var names = new NameBook { Follow = helpers.Follow, Connected = delegate { return assistant.BrainConnected; } }; names.IsCommand = delegate(string s) { return NameBook.Means(s, intents, new IntentContext { Apps = hands.Apps, WindowNames = eyes.OpenWindowNames }); };
            helpers.Names = names; assistant.OwnWords = names.Hints; voice.Names = names; options.Names = names;
            var copies = new CopyHistory(); helpers.Copies = copies; hands.Copies = copies; copies.Apply(); Settings.Changed += copies.Apply;
            var saved = new SavedTexts(System.IO.Path.Combine(Settings.Home, "texts.json")) { Follow = helpers.Follow }; helpers.Saved = saved; hands.Saved = saved; options.Saved = saved;
            var picker = new RegionPicker(ui); var pictures = new PictureText(eyes) { Pick = picker.Pick };
            pictures.Map = delegate(IntPtr h) { Native.RECT r = Native.VisibleBounds(h); UiMonitor m = UiMonitor.At(UiNative.Monitors(), new Point((r.Left + r.Right) / 2.0, (r.Top + r.Bottom) / 2.0)); return m == null ? null : sampler.Get(m, h, 600); };
            helpers.Pictures = pictures; Func<IntPtr, SelectedText> peek = assistant.Peek; assistant.Peek = delegate(IntPtr h) { return pictures.OrLast(peek(h), h); };
            saved.Copied = copies.Now; saved.Selected = delegate { SelectedText t = peek(eyes.Target); return t != null && t.State == Picked.Text && !t.Cut ? t.Text : null; };
            return delegate { Settings.Changed -= copies.Apply; copies.Dispose(); names.Flush(); };
        }
    }
}
