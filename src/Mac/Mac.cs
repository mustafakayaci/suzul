// The door to the native part, libsuzulmac.dylib (src/Mac/Native). Everything here is safe from any thread.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using Rect = System.Windows.Rect;

namespace Suzul
{
    public static unsafe class Mac
    {
        const string Lib = "suzulmac";
        [DllImport(Lib)] static extern void sz_free(IntPtr p);
        [DllImport(Lib)] static extern void sz_drop(long id);
        [DllImport(Lib)] internal static extern int sz_held();
        [DllImport(Lib)] static extern byte sz_trusted(byte ask);
        [DllImport(Lib)] static extern byte sz_may_see(byte ask);
        [DllImport(Lib)] internal static extern int sz_may_hear();
        [DllImport(Lib)] static extern byte sz_ask_hear();
        [DllImport(Lib)] static extern IntPtr sz_program(int pid);
        [DllImport(Lib)] static extern IntPtr sz_programs();
        [DllImport(Lib)] static extern byte sz_open_program(byte* path);
        [DllImport(Lib)] static extern byte sz_open(byte* address);
        [DllImport(Lib)] static extern byte sz_opens(byte* address);
        [DllImport(Lib)] static extern IntPtr sz_screens();
        [DllImport(Lib)] internal static extern double sz_idle();
        [DllImport(Lib)] static extern byte sz_battery(out int percent, out byte plugged, out int minutes);
        [DllImport(Lib)] internal static extern float sz_brightness();
        [DllImport(Lib)] static extern byte sz_set_brightness(float v);
        [DllImport(Lib)] static extern byte sz_lock();
        [DllImport(Lib)] internal static extern int sz_at_login();
        [DllImport(Lib)] static extern IntPtr sz_set_at_login(byte on);
        [DllImport(Lib)] static extern int sz_is_word(byte* words, byte* language);
        [DllImport(Lib)] static extern IntPtr sz_crypt(byte* data, int n, byte* name, byte close, out int size);
        [DllImport(Lib)] static extern IntPtr sz_windows();
        [DllImport(Lib)] static extern long sz_front(out int pid);
        [DllImport(Lib)] static extern byte sz_window(long h, double* box, out int pid, out int bits);
        [DllImport(Lib)] static extern IntPtr sz_title(long h);
        [DllImport(Lib)] static extern IntPtr sz_window_kind(long h);
        [DllImport(Lib)] static extern byte sz_activate(long h);
        [DllImport(Lib)] static extern byte sz_show(long h, int how);
        [DllImport(Lib)] static extern byte sz_place(long h, double x, double y, double w, double k, byte size);
        [DllImport(Lib)] static extern byte sz_close(long h);
        [DllImport(Lib)] internal static extern void sz_hide_all();
        [DllImport(Lib)] internal static extern void sz_unhide_all();
        [DllImport(Lib)] static extern long sz_window_at(double x, double y, out int pid, out int layer);
        [DllImport(Lib)] static extern IntPtr sz_stack(double x, double y);
        [DllImport(Lib)] static extern IntPtr sz_controls(long h, int what, byte states, int ms);
        [DllImport(Lib)] static extern IntPtr sz_now(long id);
        [DllImport(Lib)] static extern IntPtr sz_focus();
        [DllImport(Lib)] static extern byte sz_same(long a, long b);
        [DllImport(Lib)] static extern int sz_press(long id, byte twice);
        [DllImport(Lib)] static extern byte sz_take_focus(long id);
        [DllImport(Lib)] static extern IntPtr sz_state(long id);
        [DllImport(Lib)] static extern IntPtr sz_read(long id, int most);
        [DllImport(Lib)] static extern byte sz_write(long id, byte* s);
        [DllImport(Lib)] static extern byte sz_insert(long id, byte* s);
        [DllImport(Lib)] static extern IntPtr sz_before_cursor(long id, int n);
        [DllImport(Lib)] static extern int sz_selected(int pid, out IntPtr text, out byte locked);
        [DllImport(Lib)] static extern IntPtr sz_around(long id);
        [DllImport(Lib)] static extern IntPtr sz_texts_near(long id);
        [DllImport(Lib)] static extern IntPtr sz_covering(long id, double x, double y);
        [DllImport(Lib)] static extern double sz_progress(long h);
        [DllImport(Lib)] static extern IntPtr sz_default_button(long h);
        [DllImport(Lib)] static extern byte sz_has_sheet(long h);
        [DllImport(Lib)] static extern byte sz_menu_open(int pid);
        [DllImport(Lib)] static extern IntPtr sz_menu(int pid, byte* path);
        [DllImport(Lib)] static extern IntPtr sz_menu_names(int pid);
        [DllImport(Lib)] static extern void sz_cursor(out double x, out double y);
        [DllImport(Lib)] internal static extern void sz_move(double x, double y);
        [DllImport(Lib)] static extern void sz_click(double x, double y, byte right, int times);
        [DllImport(Lib)] static extern void sz_hold(byte down, double x, double y);
        [DllImport(Lib)] static extern void sz_wheel(int up, int right, byte command);
        [DllImport(Lib)] static extern byte sz_buttons();
        [DllImport(Lib)] internal static extern int sz_modifiers();
        [DllImport(Lib)] internal static extern void sz_key(int code, int modifiers);
        [DllImport(Lib)] static extern void sz_letter(char* s, int n);
        [DllImport(Lib)] internal static extern int sz_key_for(ushort c);
        [DllImport(Lib)] internal static extern void sz_media(int key);
        [DllImport(Lib)] static extern void sz_on_hotkey(delegate* unmanaged[Cdecl]<int, void> f);
        [DllImport(Lib)] static extern byte sz_hotkey(int id, int code, int modifiers, byte on);
        [DllImport(Lib)] static extern IntPtr sz_picture(long h, int longest, byte* cover, out int size, out int wide, out int high);
        [DllImport(Lib)] static extern byte sz_save_picture(byte* path);
        [DllImport(Lib)] static extern byte sz_tiny(double x, double y, double w, double k, int columns, int rows, int* pixels);
        [DllImport(Lib)] static extern IntPtr sz_words(long h, byte* cover, byte* language);
        [DllImport(Lib)] static extern IntPtr sz_words_in(double x, double y, double w, double k, byte* hidden, byte* language);
        [DllImport(Lib)] static extern float sz_volume(out byte muted);
        [DllImport(Lib)] static extern byte sz_set_volume(float v);
        [DllImport(Lib)] static extern byte sz_mute(byte on);
        [DllImport(Lib)] internal static extern void sz_chime();
        [DllImport(Lib)] static extern byte sz_has_voice(byte* language);
        [DllImport(Lib)] static extern byte sz_say(byte* s, byte* language);
        [DllImport(Lib)] internal static extern void sz_quiet();
        [DllImport(Lib)] static extern byte sz_speaking();
        [DllImport(Lib)] static extern IntPtr sz_listen(delegate* unmanaged[Cdecl]<byte*, int, void> f);
        [DllImport(Lib)] internal static extern void sz_deaf();
        [DllImport(Lib)] internal static extern int sz_clip_count();
        [DllImport(Lib)] static extern IntPtr sz_clip_text();
        [DllImport(Lib)] static extern byte sz_clip_secret();
        [DllImport(Lib)] static extern byte sz_clip_set(byte* s, byte secret);
        [DllImport(Lib)] internal static extern int sz_clip_keep();
        [DllImport(Lib)] static extern byte sz_clip_back(int n, byte back);
        [DllImport(Lib)] static extern long sz_window_of_ours(IntPtr w, byte through, int level);
        [DllImport(Lib)] static extern void sz_through(IntPtr w, byte on);
        [DllImport(Lib)] internal static extern void sz_no_dock();
        [DllImport(Lib)] internal static extern void sz_come_forward();
        [DllImport(Lib)] static extern void sz_solid(IntPtr w, double x, double y, double width, double height, byte through);
        [DllImport(Lib)] internal static extern int sz_other();
        [DllImport(Lib)] internal static extern void sz_give_back();
        [DllImport(Lib)] static extern byte sz_esc(byte on, delegate* unmanaged[Cdecl]<void> f);
        [DllImport(Lib)] static extern byte sz_key_taken(int code, int modifiers);
        [DllImport(Lib)] static extern void sz_on_change(delegate* unmanaged[Cdecl]<int, void> f);
        [DllImport(Lib)] internal static extern void sz_allow(int what);
        [DllImport(Lib)] static extern IntPtr sz_simplified(byte* s);
        [DllImport(Lib)] static extern int sz_last_word(byte* s);
        [DllImport(Lib)] static extern byte sz_calm();
        [DllImport(Lib)] static extern byte sz_dark();

        // ---- strings and lists

        static byte B(bool b) { return b ? (byte)1 : (byte)0; }
        static byte[] Z(string s) { return Encoding.UTF8.GetBytes((s ?? "").Replace("\0", "") + "\0"); }
        static string Take(IntPtr p) { if (p == IntPtr.Zero) return null; try { return Marshal.PtrToStringUTF8(p); } finally { sz_free(p); } }
        static object Json(IntPtr p) { string s = Take(p); return s == null ? null : new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(s); }
        static List<Dictionary<string, object>> List(IntPtr p) { return (Json(p) as object[] ?? new object[0]).OfType<Dictionary<string, object>>().ToList(); }
        static List<string> Words(IntPtr p) { return (Json(p) as object[] ?? new object[0]).OfType<string>().ToList(); }
        internal static string Text(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) ? o as string ?? "" : ""; }
        internal static double Number(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is IConvertible && !(o is string) ? Convert.ToDouble(o, CultureInfo.InvariantCulture) : 0; }
        internal static bool Flag(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && (o is bool b ? b : o is int n && n != 0); }
        internal static Rect Box(object o) { var l = o as object[]; return l == null || l.Length != 4 ? Rect.Empty : new Rect(D(l[0]), D(l[1]), Math.Max(0, D(l[2])), Math.Max(0, D(l[3]))); }
        static double D(object o) { return Convert.ToDouble(o, CultureInfo.InvariantCulture); }
        static string Coded(object o) { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(o); }

        /// <summary>A part of the screen in so few dots that nobody can read in it.</summary>
        public static int[] Tiny(Rect r, int columns, int rows) { var px = new int[columns * rows]; fixed (int* p = px) return sz_tiny(r.X, r.Y, r.Width, r.Height, columns, rows, p) != 0 ? px : null; }
        /// <summary>Traditional Chinese letters as simplified ones.</summary>
        public static string Simplified(string s) { fixed (byte* p = Z(s)) return Take(sz_simplified(p)); }
        /// <summary>How many letters the last word of a Chinese text has.</summary>
        public static int LastWord(string s) { fixed (byte* p = Z(s)) return sz_last_word(p); }
        /// <summary>Is there a program for this kind of link?</summary>
        public static bool Opens(string address) { fixed (byte* p = Z(address)) return sz_opens(p) != 0; }
        public static void Free(long id) { if (id != 0) sz_drop(id); }

        // ---- permissions and programs

        public static bool Trusted(bool ask = false) { return sz_trusted(B(ask)) != 0; }
        public static bool MaySee(bool ask = false) { return sz_may_see(B(ask)) != 0; }
        public static bool AskHear() { return sz_ask_hear() != 0; }
        public static Dictionary<string, object> Program(int pid) { return Json(sz_program(pid)) as Dictionary<string, object> ?? new Dictionary<string, object>(); }
        public static List<Dictionary<string, object>> Programs() { return List(sz_programs()); }
        public static bool OpenProgram(string path) { fixed (byte* p = Z(path)) return sz_open_program(p) != 0; }
        public static bool Open(string address) { fixed (byte* p = Z(address)) return sz_open(p) != 0; }
        public static List<Dictionary<string, object>> Screens() { return List(sz_screens()); }
        public static bool Battery(out int percent, out bool plugged, out int minutes) { byte b; bool ok = sz_battery(out percent, out b, out minutes) != 0; plugged = b != 0; return ok; }
        public static bool SetBrightness(float v) { return sz_set_brightness(v) != 0; }
        public static bool LockScreen() { return sz_lock() != 0; }
        public static string SetAtLogin(bool on) { return Take(sz_set_at_login(B(on))); }
        public static int IsWord(string words, string language) { fixed (byte* a = Z(words), b = Z(language)) return sz_is_word(a, b); }
        public static byte[] Crypt(byte[] data, string name, bool close) { int n; IntPtr r; fixed (byte* d = data.Length == 0 ? new byte[1] : data, b = Z(name)) r = sz_crypt(d, data.Length, b, B(close), out n); return Bytes(r, n); }
        static byte[] Bytes(IntPtr p, int n) { if (p == IntPtr.Zero) return null; try { var b = new byte[n]; Marshal.Copy(p, b, 0, n); return b; } finally { sz_free(p); } }

        // ---- windows

        public static List<Dictionary<string, object>> Windows() { return List(sz_windows()); }
        public static long Front(out int pid) { return sz_front(out pid); }
        public static bool Window(long h, out Rect r, out int pid, out int bits) { double* b = stackalloc double[4]; bool ok = sz_window(h, b, out pid, out bits) != 0; r = ok ? new Rect(b[0], b[1], Math.Max(0, b[2]), Math.Max(0, b[3])) : Rect.Empty; return ok; }
        public static string Title(long h) { return Take(sz_title(h)); }
        public static string WindowKind(long h) { return Take(sz_window_kind(h)) ?? ""; }
        public static bool Activate(long h) { return sz_activate(h) != 0; }
        public static bool Show(long h, int how) { return sz_show(h, how) != 0; }
        public static bool Place(long h, Rect r, bool size) { return sz_place(h, r.X, r.Y, r.Width, r.Height, B(size)) != 0; }
        public static bool Close(long h) { return sz_close(h) != 0; }
        public static string Stack(double x, double y) { return Take(sz_stack(x, y)); }
        public static long WindowAt(double x, double y, out int pid, out int layer) { return sz_window_at(x, y, out pid, out layer); }
        public static bool HasSheet(long h) { return sz_has_sheet(h) != 0; }
        public static string DefaultButton(long h) { return Take(sz_default_button(h)) ?? ""; }
        public static bool MenuOpen(int pid) { return sz_menu_open(pid) != 0; }
        public static double Progress(long h) { return sz_progress(h); }

        // ---- controls

        public static List<Dictionary<string, object>> Controls(long h, int what, bool states, int ms) { return List(sz_controls(h, what, B(states), ms)); }
        public static Dictionary<string, object> Now(long id) { return Json(sz_now(id)) as Dictionary<string, object>; }
        public static Dictionary<string, object> Focus() { return Json(sz_focus()) as Dictionary<string, object>; }
        public static bool Same(long a, long b) { return sz_same(a, b) != 0; }
        public static int Press(long id, bool twice) { return sz_press(id, B(twice)); }
        public static bool TakeFocus(long id) { return sz_take_focus(id) != 0; }
        public static string State(long id) { return Take(sz_state(id)); }
        public static string Read(long id, int most) { return Take(sz_read(id, most)); }
        public static bool Write(long id, string s) { fixed (byte* p = Z(s)) return sz_write(id, p) != 0; }
        public static bool Insert(long id, string s) { fixed (byte* p = Z(s)) return sz_insert(id, p) != 0; }
        public static string BeforeCursor(long id, int n) { return Take(sz_before_cursor(id, n)); }
        public static int Selected(int pid, out string text, out bool locked) { IntPtr p; byte b; int r = sz_selected(pid, out p, out b); text = Take(p); locked = b != 0; return r; }
        public static List<string> Around(long id) { return Words(sz_around(id)); }
        public static List<string> TextsNear(long id) { return Words(sz_texts_near(id)); }
        public static string Covering(long id, double x, double y) { return Take(sz_covering(id, x, y)); }
        public static Dictionary<string, object> Menu(int pid, string[] path) { fixed (byte* p = Z(Coded(path))) return Json(sz_menu(pid, p)) as Dictionary<string, object>; }
        public static List<string> MenuNames(int pid) { return Words(sz_menu_names(pid)); }

        // ---- input

        public static System.Windows.Point Cursor() { double x, y; sz_cursor(out x, out y); return new System.Windows.Point(x, y); }
        public static void Click(double x, double y, bool right, int times) { sz_click(x, y, B(right), times); }
        public static void Hold(bool down, double x, double y) { sz_hold(B(down), x, y); }
        public static void Wheel(int up, int right, bool command) { sz_wheel(up, right, B(command)); }
        public static bool ButtonHeld() { return sz_buttons() != 0; }
        public static void Letter(string s) { fixed (char* p = s) sz_letter(p, s.Length); }
        static Action<int> hot;
        [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvCdecl) })] static void OnHot(int id) { try { hot?.Invoke(id); } catch (Exception e) { ErrorLog.Write("shortcut", e); } }
        /// <summary>On the main thread.</summary>
        public static void WhenHot(Action<int> f) { hot = f; sz_on_hotkey(&OnHot); }
        public static bool Hot(int id, int code, int modifiers, bool on) { return sz_hotkey(id, code, modifiers, B(on)) != 0; }

        // ---- pictures

        public static byte[] Picture(long h, int longest, List<Rect> cover, out int wide, out int high) { int n; IntPtr p; fixed (byte* c = Z(Coded(Four(cover)))) p = sz_picture(h, longest, c, out n, out wide, out high); return Bytes(p, n); }
        static List<double[]> Four(List<Rect> l) { return (l ?? new List<Rect>()).ConvertAll(r => new[] { r.X, r.Y, r.Width, r.Height }); }
        public static bool SavePicture(string path) { fixed (byte* p = Z(path)) return sz_save_picture(p) != 0; }
        public static List<OcrLine> Read(long h, List<Rect> cover, string language) { fixed (byte* c = Z(Coded(Four(cover))), l = Z(language)) return Lines(sz_words(h, c, l)); }
        public static List<OcrLine> ReadPlace(Rect r, List<long> hidden, string language) { fixed (byte* c = Z(Coded(hidden)), l = Z(language)) return Lines(sz_words_in(r.X, r.Y, r.Width, r.Height, c, l)); }
        static List<OcrLine> Lines(IntPtr p)
        {
            if (p == IntPtr.Zero) return null; var r = new List<OcrLine>();
            foreach (var d in List(p)) { var line = new OcrLine { Text = Han.Join(Text(d, "t")), Bounds = Rect.Empty }; object w; if (d.TryGetValue("w", out w) && w is object[] all) foreach (var x in all.OfType<Dictionary<string, object>>()) { var one = new OcrWord { Text = Text(x, "t"), Norm = TextTools.Norm(Text(x, "t")), Bounds = Box(x["b"]) }; if (one.Bounds.IsEmpty) continue; line.Words.Add(one); line.Bounds.Union(one.Bounds); } if (line.Words.Count > 0) r.Add(line); } return r;
        }

        // ---- sound

        public static float Volume(out bool muted) { byte b; float v = sz_volume(out b); muted = b != 0; return v; }
        public static bool SetVolume(float v) { return sz_set_volume(v) != 0; }
        public static bool Mute(bool on) { return sz_mute(B(on)) != 0; }
        public static bool HasVoice(string language) { fixed (byte* p = Z(language)) return sz_has_voice(p) != 0; }
        public static bool Say(string s, string language) { fixed (byte* a = Z(s), b = Z(language)) return sz_say(a, b) != 0; }
        public static bool Speaking() { return sz_speaking() != 0; }
        static Action<byte[]> ear;
        [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvCdecl) })]
        static void OnBlock(byte* p, int n) { try { var f = ear; if (f == null) return; if (n < 0) { f(null); return; } var b = new byte[n]; Marshal.Copy((IntPtr)p, b, 0, n); f(b); } catch (Exception e) { ErrorLog.Write("microphone", e); } }
        /// <summary>null when it listens, else why not. A block that is null says that the microphone has changed.</summary>
        public static string Listen(Action<byte[]> block) { ear = block; return Take(sz_listen(&OnBlock)); }

        // ---- clipboard and our own windows

        public static string ClipText() { return Take(sz_clip_text()); }
        public static bool ClipSecret() { return sz_clip_secret() != 0; }
        public static bool ClipSet(string s, bool secret) { fixed (byte* p = Z(s)) return sz_clip_set(p, B(secret)) != 0; }
        public static bool ClipBack(int n, bool back) { return sz_clip_back(n, B(back)) != 0; }
        public static long Ours(IntPtr window, bool through, int level) { return sz_window_of_ours(window, B(through), level); }
        public static void Through(IntPtr window, bool on) { sz_through(window, B(on)); }
        /// <summary>Where this window can be clicked.</summary>
        public static void Solid(IntPtr window, Rect r, bool through) { if (r.IsEmpty) r = new Rect(0, 0, 0, 0); sz_solid(window, r.X, r.Y, r.Width, r.Height, B(through)); }
        static Action esc; [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvCdecl) })] static void OnEsc() { try { esc?.Invoke(); } catch (Exception e) { ErrorLog.Write("esc", e); } }
        /// <summary>f is called on the main thread for every Esc of the user while it is on, and no other program gets that Esc.</summary>
        public static bool Esc(bool on, Action f) { esc = f; return sz_esc(B(on), &OnEsc) != 0; }
        public static bool Taken(int code, int modifiers) { return sz_key_taken(code, modifiers) != 0; }
        static Action<int> change; [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvCdecl) })] static void OnChange(int what) { try { change?.Invoke(what); } catch (Exception e) { ErrorLog.Write("change", e); } }
        public static void WhenChanged(Action<int> f) { change = f; sz_on_change(&OnChange); }
        public static bool Calm() { return sz_calm() != 0; }
        public static bool Dark() { return sz_dark() != 0; }
    }
}
