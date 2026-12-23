// Things the PC can do or tell by itself: brightness, lock, sleep, screen off, recycle bin, battery, disk, internet.
// Four parts: the sentences, the calls into Windows, the step "system:" of the hands, and the questions that are answered at once.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Suzul
{
    /// <summary>Sentences for the table in Phrases, in its language. Data only, because Phrases reads it while it is being built.</summary>
    internal static class InstantWords
    {
        const string Pc = "bilgisayarı/bilgisayarımı/pc'yi/laptopu/laptop'u/dizüstünü", Machine = "the computer/my computer/the pc/my pc/the laptop/my laptop", It = Machine + "/the screen/my screen";
        public static List<string[]> Table()
        {
            var t = new List<string[]>
            {
                new[] { "system: brightness up", "ekranı (aydınlat/parlat); ekranı (biraz/) daha parlak yap; make the screen brighter; brighten (the/my) screen" },
                new[] { "system: brightness down", "ekranı (karart/kıs/biraz karart/biraz kıs); ekranı (biraz/) daha karanlık yap; dim (the/my) screen; make the screen (darker/dimmer)" },
                new[] { "system: lock", "(" + Pc + "/ekranı/ekranımı/oturumu/windows'u) kilitle; kilit ekranına geç; (" + Pc + "/ekranı) kilit ekranına al; lock (" + It + ")" },
                new[] { "system: sleep", "(" + Pc + ") (uyku moduna/uyku modunda/uykuya) (al/geçir/gönder/sok/koy); (" + Pc + ") uyut; uyku moduna (geç/al/gir); uykuya geç; put (" + Machine + ") (to sleep/in sleep mode); send (" + Machine + ") to sleep" },
                new[] { "system: screen-off", "(ekranı/ekranımı/monitörü/ekranları/monitörleri) (kapat/söndür); turn off (the screen/my screen/the monitor/the display/the screens/the monitors); turn (the screen/my screen/the monitor/the display) off; screen off; put (the screen/my screen/the monitor/the display) to sleep" },
                new[] { "system: empty-bin", "(geri dönüşüm kutusunu/geri dönüşümü/çöp kutusunu/çöpü) (boşalt/temizle); empty (the/my/) (recycle bin/trash/recycling bin)" },
                new[] { "system: save-as", "farklı kaydet; (bunu/şunu/dosyayı/bu dosyayı/belgeyi/bu belgeyi/projeyi) farklı kaydet; (başka/farklı) (bir/) (adla/isimle) kaydet; save as; save (this/it/the file/this file) as; save (this/it) (as a new file/under another name)" },
                new[] { "system: screenshot", "(tüm/bütün) ekranın (görüntüsünü/resmini/fotoğrafını) (al/çek/kaydet); ekran görüntüsünü kaydet; ekranın (görüntüsünü/resmini) kaydet; ekran görüntüsü kaydet; tam ekran görüntüsü (al/çek); save a screenshot; take a full screenshot; screenshot the whole screen" },
                new[] { "?half", "sesi (yarıya/yarı yarıya/yarısına) (indir/düşür/kıs/azalt); ses seviyesini yarıya (indir/düşür); sesin yarısını kıs; cut the volume in half; turn the volume down by half; (halve/half) the volume" },
                new[] { "key: volume 50", "sesi (yarıya/ortaya/yarı seviyeye) (getir/al/ayarla/aç); sesi (yarım/orta) yap; (set/turn) the volume to (half/medium); half volume" },
                new[] { "key: play", "(bir/biraz/) müzik (çal/aç/başlat/koy); müziği aç; (bir/) şarkı (çal/aç/başlat/koy); bir şeyler çal; (put on/play) (some/a/) (music/song); start (the/) (music/song)" },
                new[] { "open: ms-settings:network-wifi", "(wifi/wi-fi/wi fi/kablosuz/kablosuz ağ) (ayarları/ayarlarını göster/ayarlarına git/ayarlarına gir); (wifi/kablosuz) ağlarını göster; (wifi/wi-fi/wi fi) settings" },
                new[] { "?battery", "(pil/şarj/batarya) (yüzde kaç/ne kadar/kaç/kaçta/ne durumda/durumu/durumu ne/durumu nedir/seviyesi/seviyesi ne/ne kadar kaldı/kaç kaldı/yüzde kaç kaldı); (pilim/şarjım/bataryam) (yüzde kaç/ne kadar/kaç/ne kadar kaldı/yüzde kaç kaldı); (ne kadar/yüzde kaç) (pil/şarj/şarjım/pilim) (var/kaldı); bilgisayarın (şarjı/pili) (ne kadar/yüzde kaç/kaç); (bilgisayar/laptop/) şarj oluyor mu; how much battery (is left/do i have/do i have left/left); (what is/what's) (the/my) battery (level/percentage/status); battery (level/status/percentage); is (the/my) (laptop/computer/battery) charging" },
                new[] { "?disk", "(diskte/diskinde/diskimde/bilgisayarda/bilgisayarımda) ne kadar (yer/boş yer/alan/boş alan) (var/kaldı); disk ne kadar (boş/dolu); (diskin/diskimin) ne kadarı boş; disk (doldu mu/dolu mu/durumu/durumu ne); ne kadar (yerim/boş yerim/alanım/boş alanım) (var/kaldı); (disk/diskte) kaç (gb/giga/gigabayt) (yer/boş yer/boş) (var/kaldı/); how much (disk space/storage/free space) (is left/do i have/do i have left/is free/left); (free/) disk space; is (the/my) disk full" },
                new[] { "?internet", "internet (var mı/bağlı mı/geldi mi/gitti mi/çalışıyor mu/kesildi mi/kesik mi/bağlantısı var mı/bağlantım var mı); internetim (var mı/çalışıyor mu); internete bağlı (mıyım/mıyız/mı); is (the/my) internet (working/connected/down/up); am i (online/connected to the internet); do i have internet; is there (an/) internet (connection/)" },
                new[] { "?ip", "(ip adresim/ip adresimiz/ip'm/ip numaram) (ne/nedir/kaç/); (bu/) bilgisayarın ip (adresi/numarası) (ne/nedir/kaç/); ip adresimi (söyle/göster); (what is/what's) my ip (address/); my ip address; show (me/) my ip address" },
                new[] { "?uptime", "bilgisayar (ne zamandır/ne kadardır/kaç saattir/kaç gündür/ne zamandan beri) (açık/çalışıyor); (ne zamandır/ne kadardır/kaç saattir) açık (bu/) bilgisayar; bilgisayar ne zaman açıldı; bilgisayarı ne zaman açtım; how long has (the/my/this) (computer/pc/laptop) been (on/running/up); (computer/system) uptime; when (was/did) (the/my/this) (computer/pc) (started/turned on/start)" }
            };
            foreach (char d in "cdefgh") t.Add(new[] { "?disk " + d, d + " (diskinde/sürücüsünde/diskimde) ne kadar (yer/boş yer/alan) (var/kaldı); " + d + " (diski/sürücüsü) (ne kadar boş/ne kadar dolu/doldu mu/dolu mu); " + d + "'de ne kadar (yer/boş yer) (var/kaldı); how much space is (left/free) on " + d + "; how much (free/) space (is left/is there/do i have) on (the/my/) " + d + " drive" });
            return t;
        }

        static readonly Dictionary<string, string> bare = new Dictionary<string, string>(), asked = new Dictionary<string, string>(), wished = new Dictionary<string, string>();
        static InstantWords()
        {
            // Verbs that only these sentences need. They are no command words inside a dictated text, so Phrases does not know them.
            foreach (string v in "kilitle kilitler ei|uyut uyutur au|bosalt bosaltir ai|karart karartir ai|aydinlat aydinlatir ai|parlat parlatir ai|sondur sondurur eu|cal calar ai|koy koyar au|gonder gonderir ei|gecir gecirir ei|sok sokar au".Split('|'))
            {
                string[] p = v.Split(' '); string w = p[0], a = p[2].Substring(0, 1), i = p[2].Substring(1), y = "aeiou".IndexOf(w[w.Length - 1]) >= 0 ? "y" : ""; asked[p[1]] = asked[w + y + a + "bilir"] = w;
                foreach (string f in new[] { w, w + "s" + a + "n" + a, w + y + i + "n", w + y + i + "n" + i + "z", w + y + i + "ver", w + y + a + "l" + i + "m" }) bare[f] = w; wished[w + "m" + a + "n" + i] = wished[w + "m" + a + "k"] = w;
            }
        }
        /// <summary>The words with one of these verbs in its plain form at the end, or the same list.</summary>
        public static List<Word> Plain(List<Word> l)
        {
            int n = l.Count, cut = 0; if (n == 0 || l[n - 1].Quoted) return l; string w = l[n - 1].Plain, v = null;
            if (n > 1 && !l[n - 2].Quoted && (Asks(w) && asked.TryGetValue(l[n - 2].Plain, out v) || (w == "istiyorum" || w == "isterim") && wished.TryGetValue(l[n - 2].Plain, out v))) cut = 2; else if (bare.TryGetValue(w, out v) && v != w) cut = 1;
            if (cut == 0) return l; var r = l.GetRange(0, n - cut); r.Add(Word.As(l[n - cut], v)); r[r.Count - 1].End = l[n - 1].End; r[r.Count - 1].TextEnd = l[n - 1].TextEnd; return r;
        }
        static bool Asks(string w) { return w == "misin" || w == "misiniz" || w == "musun" || w == "musunuz"; }
    }

    internal sealed partial class Run
    {
        /// <summary>Sentences of Instant.cs with a verb of their own in a polite form, and everything about the brightness: it is said exactly like the volume, so the rules for that are used.</summary>
        Part Quick(List<Word> all)
        {
            if (HasQuotes(all)) return null; var l = InstantWords.Plain(all); if (!ReferenceEquals(l, all)) { var f = Phrases.Find(Tight(l)); if (f != null) return new Part { Plan = f.Plan, Complete = f.Complete, Text = f.Text }; }
            int at = -1; string sound = null;
            for (int i = 0; i < l.Count && at < 0; i++)
            {
                string w = At(l, i); if (Is(w, "parlakligi parlakligini")) sound = "sesi"; else if (w == "parlaklik") sound = "ses"; else if (w == "brightness") sound = "volume";
                else if (guess && w.Length >= 8 && Math.Max(TextTools.Similarity(w, "parlakligi"), TextTools.Similarity(w, "parlakligini")) >= Alike) { sound = "sesi"; guessed = true; } else continue; at = i;
            }
            if (at < 0) return null; l = new List<Word>(l); l[at] = Word.As(l[at], sound); while (at > 0 && Is(At(l, at - 1), "ekran ekranin ekranimin monitorun bilgisayarin laptopun screen display monitor")) l.RemoveAt(--at);
            var known = Phrases.Find(Tight(l)); Part p = known != null ? new Part { Plan = known.Plan, Complete = known.Complete } : Level(l), more = p == null ? Amount(l) : null; if (p == null && more == null) return null;
            int by = 0; if (more != null) foreach (var w in l) if (Count(w, out by)) break; string plan = Instant.FromSound((p ?? more).Plan, by); return plan == null ? null : Do(plan, (p ?? more).Complete);
        }
        internal static bool Percent(string said, out int n) { return Points(said, out n); }
    }

    // ==================================================================================================================

    internal static class Instant
    {
        /// <summary>What the step "system:" can do.</summary>
        static readonly Regex Known = new Regex(@"^(brightness (\d{1,3}|(up|down)( \d{1,3})?)|lock|sleep|screen-off|empty-bin|save-as|screenshot)$", RegexOptions.CultureInvariant);
        public static string Check(string arg)
        {
            string a = Regex.Replace(arg.Trim().ToLowerInvariant(), @"\s+", " ").Replace("%", ""); Match m = Known.Match(a); int n;
            if (!m.Success || a.StartsWith("brightness ", StringComparison.Ordinal) && int.TryParse(a.Substring(a.LastIndexOf(' ') + 1), NumberStyles.None, CultureInfo.InvariantCulture, out n) && n > 100) throw new PlanException("system needs brightness 0 to 100, brightness up, brightness down, lock, sleep, screen-off, empty-bin, save-as or screenshot");
            return a;
        }

        const int Step = 15;
        /// <summary>The plan for the volume as one for the brightness; null when it means nothing there. by: the number that was said, 0: none.</summary>
        internal static string FromSound(string plan, int by)
        {
            int n; if (plan == Phrases.SoundOn) return "system: brightness up"; if (plan.StartsWith("key: volume ", StringComparison.Ordinal)) return "system: brightness " + plan.Substring(12);
            foreach (string way in new[] { "up", "down" }) if (plan.StartsWith("key: volume" + way + " x", StringComparison.Ordinal) && int.TryParse(plan.Substring(plan.LastIndexOf('x') + 1), out n)) return "system: brightness " + way + (by > 0 ? " " + by : n == 5 ? "" : n < 5 ? " 7" : " 30");
            return null;
        }
        /// <summary>The brightness before the last change, for "geri al"; -1: not known.</summary>
        internal static volatile int Before = -1;
        /// <summary>"Biraz daha", "tersini yap" after a change of the brightness. null: the last plan was something else.</summary>
        internal static string Again(string plan, string how)
        {
            if (!plan.StartsWith("system: brightness ", StringComparison.Ordinal) || plan.IndexOf('\n') >= 0) return null; bool up = plan.IndexOf(" up", StringComparison.Ordinal) > 0, down = plan.IndexOf(" down", StringComparison.Ordinal) > 0;
            if (how == "up" || how == "down") return "system: brightness " + how + " 7"; if (!up && !down) return how == "reverse" && Before >= 0 ? "system: brightness " + Before : null;
            return how == "more" ? "system: brightness " + (up ? "up 7" : "down 7") : "system: brightness " + (up ? plan.Substring(19).Replace("up", "down") : plan.Substring(19).Replace("down", "up"));
        }
        /// <summary>The step in words, for the list of a routine.</summary>
        internal static string Words(string a)
        {
            if (a.StartsWith("brightness ", StringComparison.Ordinal)) { string v = a.Substring(11); return v.StartsWith("up", StringComparison.Ordinal) ? Settings.L("Parlaklığı artır", "Brightness up") : v.StartsWith("down", StringComparison.Ordinal) ? Settings.L("Parlaklığı kıs", "Brightness down") : Settings.L("Parlaklığı yüzde " + v + " yap", "Set the brightness to " + v); }
            return a == "lock" ? Settings.L("Bilgisayarı kilitle", "Lock the computer") : a == "sleep" ? Settings.L("Bilgisayarı uyku moduna al", "Put the computer to sleep") : a == "screen-off" ? Settings.L("Ekranı kapat", "Turn the screen off") : a == "empty-bin" ? Settings.L("Geri dönüşüm kutusunu boşalt", "Empty the recycle bin") : a == "save-as" ? Settings.L("Farklı kaydet", "Save as") : Settings.L("Ekran görüntüsünü kaydet", "Save a screenshot");
        }
        /// <summary>These two are asked about. Agreed: the user said yes when it was planned for later, so nobody is asked twice.</summary>
        internal static bool Asks(string plan) { foreach (string s in (plan ?? "").Split('\n')) if (s == "system: sleep" || s == "system: empty-bin") return true; return false; }

        // ---- questions -----------------------------------------------------------------------------------------------
        internal static Machine Pc = new Machine();
        /// <summary>null: this is no question of this file. Looking may take a moment, so it happens when the command is really given.</summary>
        internal static IntentResult Ask(string what, bool complete, string heard)
        {
            if (what == "?half") return new IntentResult { Complete = complete, Heard = heard, Act = delegate { int? now = Pc.Loudness(); return now == null ? Helpers.Say(Settings.L("Sesin şu anki seviyesini okuyamadım. “Sesi yüzde 30 yap” diyebilirsin.", "I could not read the volume. You can say “set the volume to 30”."), true) : new IntentResult { Plan = "key: volume " + (now.Value / 2).ToString(CultureInfo.InvariantCulture) }; } };
            Func<string> f = what == "?battery" ? Battery : what == "?internet" ? Internet : what == "?ip" ? Address : what == "?uptime" ? Uptime : (Func<string>)null; if (what == "?disk" || what.StartsWith("?disk ", StringComparison.Ordinal)) f = delegate { return Disk(what.Length > 6 ? what.Substring(6).ToUpperInvariant() : null); };
            if (f == null) return null; return new IntentResult { Complete = complete, Heard = heard, Act = delegate { return Helpers.Say(f(), true); } };
        }

        static string Battery()
        {
            int percent, left; bool plugged; if (!Pc.Battery(out percent, out plugged, out left)) return Settings.L("Bu bilgisayarda pil yok.", "This computer has no battery."); if (percent < 0) return Settings.L("Pilin ne kadar dolu olduğunu Windows söylemiyor.", "Windows does not say how full the battery is.");
            string s = Settings.L("Pil yüzde " + percent, "The battery is at " + percent + "%"); if (plugged) return s + (percent >= 100 ? Settings.L(", dolu ve fişe takılı.", ", full and plugged in.") : Settings.L(", fişe takılı.", " and plugged in."));
            return s + (left > 60 ? Settings.L(", yaklaşık " + Timers.Span(left / 60 * 60) + " daha gider.", ", about " + Timers.Span(left / 60 * 60) + " left.") : ".");
        }
        static string Size(double bytes) { double g = bytes / 1073741824.0; var c = Settings.Culture; return g >= 1024 ? (g / 1024).ToString("0.#", c) + " TB" : g >= 10 ? Math.Floor(g).ToString("0", c) + " GB" : g >= 1 ? g.ToString("0.#", c) + " GB" : Math.Floor(bytes / 1048576.0).ToString("0", c) + " MB"; }
        static string Disk(string letter)
        {
            var l = Pc.Disks(); if (letter != null) l = l.FindAll(delegate(DiskSpace d) { return d.Name == letter; }); if (l.Count == 0) return letter == null ? Settings.L("Diskleri okuyamadım.", "I could not read the disks.") : Settings.L(letter + " adında bir disk yok.", "There is no disk " + letter + "."); var b = new StringBuilder();
            foreach (DiskSpace d in l) { if (b.Length > 0) b.Append('\n'); b.Append(d.Name).Append(Settings.L(" diskinde " + Size(d.Free) + " boş yer var, toplam " + Size(d.Total) + ".", ": " + Size(d.Free) + " free of " + Size(d.Total) + ".")); if (d.Total > 0 && d.Free < d.Total * 0.05) b.Append(Settings.L(" Neredeyse dolu.", " Almost full.")); }
            return b.ToString();
        }
        /// <summary>People ask both "is it there" and "is it gone", so the answer says what is, not yes or no.</summary>
        static string Internet()
        {
            bool net; bool? on = Pc.Internet(out net); return on == true ? Settings.L("İnternet var, bağlısın.", "You are connected to the internet.") : !net ? Settings.L("İnternet yok, bilgisayar hiçbir ağa bağlı değil.", "No internet. The computer is not on any network.") : on == false ? Settings.L("Bir ağa bağlısın ama internet yok.", "You are on a network, but there is no internet.") : Settings.L("Bir ağa bağlısın, internet olup olmadığını Windows söylemiyor.", "You are on a network. Windows does not say whether it reaches the internet.");
        }
        static string Address() { var l = Pc.Addresses(); return l.Count == 0 ? Settings.L("Bilgisayar bir ağa bağlı değil, adresi yok.", "The computer is not on any network, so it has no address.") : Settings.L("Bu bilgisayarın ağdaki adresi " + string.Join(", ", l.ToArray()) + ". Bu, evin ya da işin içindeki adres; dışarıdan görünen başka.", "This computer's address on your network is " + string.Join(", ", l.ToArray()) + ". Websites see a different one."); }
        static string Uptime()
        {
            double s = Pc.UpSeconds(); string t = Timers.Span(s < 60 ? s : Math.Floor(s / 60) * 60); if (Settings.Current.Language != "tr") return Settings.L("Bilgisayar " + t + " açık.", "The computer has been on for " + t + ".");
            return "Bilgisayar " + t + (t.EndsWith("gün", StringComparison.Ordinal) ? "dür" : t.EndsWith("saat", StringComparison.Ordinal) ? "tir" : t.EndsWith("dakika", StringComparison.Ordinal) ? "dır" : "dir") + " açık.";
        }
        internal static string SizeText(double bytes) { return Size(bytes); }
    }

    public sealed class DiskSpace { public string Name; public double Free, Total; }

    // ==================================================================================================================

    /// <summary>The calls into Windows. The tests put a pretend one in its place: they must not lock or darken the PC of whoever runs them.</summary>
    public class Machine
    {
        [StructLayout(LayoutKind.Sequential)] struct POWER { public byte Plugged, Battery, Percent, Flag; public int Left, Full; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct MONITOR { public IntPtr Handle; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Name; }
        [StructLayout(LayoutKind.Sequential)] struct BIN { public int Size; public long Bytes, Items; }
        delegate bool MonitorProc(IntPtr monitor, IntPtr dc, IntPtr area, IntPtr data);
        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out POWER p);
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
        [DllImport("powrprof.dll")] static extern bool GetPwrCapabilities(byte[] all);
        [DllImport("powrprof.dll", SetLastError = true)] static extern bool SetSuspendState(bool hibernate, bool force, bool noWake);
        [DllImport("user32.dll", SetLastError = true)] static extern bool LockWorkStation();
        [DllImport("user32.dll")] static extern IntPtr DefWindowProc(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr area, MonitorProc p, IntPtr data);
        [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor, out uint n);
        [DllImport("dxva2.dll", CharSet = CharSet.Unicode)] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor, uint n, [Out] MONITOR[] all);
        [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitor(IntPtr h);
        [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(IntPtr h, out uint least, out uint now, out uint most);
        [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(IntPtr h, uint value);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string root, ref BIN info);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHEmptyRecycleBin(IntPtr owner, string root, uint flags);

        public virtual int? Loudness() { try { bool off; int n = Sound.Level(out off); return off ? 0 : n; } catch (COMException) { return null; } catch (InvalidCastException) { return null; } }

        // ---- brightness

        /// <summary>Every screen that lets itself be set. to: from the brightness now to the wanted one. Returns what they have afterwards; failed: screens that do not take it from the PC.</summary>
        public virtual List<int> Brightness(Func<int, int> to, out int failed)
        {
            var r = new List<int>(); int built = 0, screens = 0;
            BuiltIn(delegate(int now) { built++; return Within(to(now)); }, r);
            var all = new List<IntPtr>(); MonitorProc p = delegate(IntPtr m, IntPtr dc, IntPtr a, IntPtr d) { all.Add(m); return true; }; EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, p, IntPtr.Zero); GC.KeepAlive(p);
            foreach (IntPtr m in all)
            {
                uint n; if (!GetNumberOfPhysicalMonitorsFromHMONITOR(m, out n) || n == 0) continue; var l = new MONITOR[n]; if (!GetPhysicalMonitorsFromHMONITOR(m, n, l)) continue;
                foreach (MONITOR x in l)
                {
                    screens++;
                    try
                    {
                        uint least, now, most; if (!GetMonitorBrightness(x.Handle, out least, out now, out most) || most <= least) continue;
                        int percent = (int)Math.Round((now - least) * 100.0 / (most - least)), want = Within(to(percent)); uint value = least + (uint)Math.Round((most - least) * want / 100.0);
                        if (value == now || SetMonitorBrightness(x.Handle, value)) r.Add(want);
                    }
                    finally { DestroyPhysicalMonitor(x.Handle); }
                }
            }
            failed = Math.Max(0, Math.Max(screens, built) - r.Count); return r;
        }
        static int Within(int v) { return Math.Max(0, Math.Min(100, v)); }

        /// <summary>The screen of a laptop, through Windows' own management interface. Desktops have none, which is no fault.</summary>
        static void BuiltIn(Func<int, int> to, List<int> done)
        {
            object locator = null, service = null;
            try
            {
                locator = Activator.CreateInstance(Type.GetTypeFromProgID("WbemScripting.SWbemLocator", true)); service = Call(locator, "ConnectServer", ".", "root\\wmi");
                var want = new Dictionary<string, int>();
                foreach (object o in (System.Collections.IEnumerable)Call(service, "ExecQuery", "SELECT InstanceName, CurrentBrightness FROM WmiMonitorBrightness WHERE Active=TRUE", "WQL", 0)) want[(string)Get(o, "InstanceName")] = to(Convert.ToInt32(Get(o, "CurrentBrightness"), CultureInfo.InvariantCulture));
                if (want.Count == 0) return;
                foreach (object o in (System.Collections.IEnumerable)Call(service, "ExecQuery", "SELECT * FROM WmiMonitorBrightnessMethods WHERE Active=TRUE", "WQL", 0)) { int v; if (!want.TryGetValue((string)Get(o, "InstanceName"), out v)) continue; Call(o, "WmiSetBrightness", 1, v); done.Add(v); }
            }
            catch (COMException e) { NoSuchScreen(e); } catch (TargetInvocationException e) { if (!(e.InnerException is COMException)) throw; NoSuchScreen((COMException)e.InnerException); }
            finally { if (service != null) Marshal.ReleaseComObject(service); if (locator != null) Marshal.ReleaseComObject(locator); }
        }
        /// <summary>"Not supported", "no such class", "not found": there is no screen of that kind. Anything else is a fault.</summary>
        static void NoSuchScreen(COMException e) { if (e.ErrorCode != unchecked((int)0x8004100C) && e.ErrorCode != unchecked((int)0x80041010) && e.ErrorCode != unchecked((int)0x80041002)) ErrorLog.Write("brightness", e); }
        internal static object Call(object o, string method, params object[] args) { return o.GetType().InvokeMember(method, BindingFlags.InvokeMethod, null, o, args, CultureInfo.InvariantCulture); }
        internal static object Get(object o, string property) { return o.GetType().InvokeMember(property, BindingFlags.GetProperty, null, o, null, CultureInfo.InvariantCulture); }

        // ---- power

        public virtual void Lock() { if (!LockWorkStation()) throw new PlanException("Windows did not lock the computer (" + Marshal.GetLastWin32Error() + ")"); }
        /// <summary>Newer laptops have no other sleep than the one that begins when the screen goes dark.</summary>
        public virtual bool SleepsWithScreen { get { var b = new byte[256]; return GetPwrCapabilities(b) && b[20] != 0; } }          // SYSTEM_POWER_CAPABILITIES.AoAc
        public virtual void Sleep() { if (SetSuspendState(false, false, false)) return; if (!SleepsWithScreen) throw new PlanException("Windows does not let this computer sleep"); ScreenOff(); }
        /// <summary>The first movement of the mouse brings the picture back.</summary>
        public virtual void ScreenOff()
        {
            using (var w = new HiddenWindow()) { System.Threading.Thread.Sleep(600); DefWindowProc(w.Handle, 0x112, new IntPtr(0xF170), new IntPtr(2)); }      // SC_MONITORPOWER; a moment first, so that the key that gave the command does not wake it again
        }
        sealed class HiddenWindow : System.Windows.Forms.NativeWindow, IDisposable { public HiddenWindow() { CreateHandle(new System.Windows.Forms.CreateParams()); } public void Dispose() { DestroyHandle(); } }

        // ---- files

        public virtual long InBin(out double bytes) { var b = new BIN(); b.Size = Marshal.SizeOf(typeof(BIN)); bytes = 0; if (SHQueryRecycleBin(null, ref b) != 0) return -1; bytes = b.Bytes; return b.Items; }
        public virtual bool EmptyBin() { int r = SHEmptyRecycleBin(IntPtr.Zero, null, 7); double x; return r == 0 || InBin(out x) == 0; }        // no question, no progress window, no sound: Süzül has asked already

        /// <summary>All screens as one picture in the folder of Windows' own screenshots. Returns the path.</summary>
        public virtual string Picture()
        {
            Native.RECT r = Native.VirtualScreen(); string folder = Folder(), name = Settings.L("Ekran görüntüsü ", "Screenshot ") + DateTime.Now.ToString("yyyy-MM-dd HHmmss", CultureInfo.InvariantCulture), path = Path.Combine(folder, name + ".png"); for (int i = 2; File.Exists(path); i++) path = Path.Combine(folder, name + " (" + i + ").png");
            using (var b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppRgb)) { using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(r.Left, r.Top, 0, 0, b.Size, CopyPixelOperation.SourceCopy); b.Save(path, ImageFormat.Png); } return path;
        }
        static string Folder()
        {
            string own = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots"); foreach (string f in new FileFinder().Folders("screenshots")) return f; Directory.CreateDirectory(own); return own;
        }

        // ---- only looking

        /// <summary>False: there is none. percent -1: Windows does not know. left: seconds, 0 when unknown.</summary>
        public virtual bool Battery(out int percent, out bool plugged, out int left)
        {
            POWER p; percent = -1; plugged = false; left = 0; if (!GetSystemPowerStatus(out p) || p.Battery == 255 || (p.Battery & 128) != 0) return false; percent = p.Percent > 100 ? -1 : p.Percent; plugged = p.Plugged == 1; left = plugged ? 0 : Math.Max(0, p.Left); return true;
        }
        public virtual List<DiskSpace> Disks()
        {
            var l = new List<DiskSpace>(); foreach (DriveInfo d in DriveInfo.GetDrives()) try { if ((d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Removable) && d.IsReady) l.Add(new DiskSpace { Name = d.Name.Substring(0, 1), Free = d.AvailableFreeSpace, Total = d.TotalSize }); } catch (IOException) { } catch (UnauthorizedAccessException) { } return l;      // an empty card reader
        }
        /// <summary>Windows' own opinion; nothing is sent for it. null: it has none.</summary>
        public virtual bool? Internet(out bool network)
        {
            network = NetworkInterface.GetIsNetworkAvailable(); object o = null;
            try { o = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B"), true)); return Convert.ToBoolean(Get(o, "IsConnectedToInternet"), CultureInfo.InvariantCulture); }
            catch (COMException) { return null; } catch (TargetInvocationException) { return null; } finally { if (o != null) Marshal.ReleaseComObject(o); }
        }
        /// <summary>Only networks that lead somewhere: virtual ones have no gateway.</summary>
        public virtual List<string> Addresses()
        {
            var l = new List<string>(); foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue; IPInterfaceProperties p = n.GetIPProperties(); bool out_ = false; foreach (GatewayIPAddressInformation g in p.GatewayAddresses) out_ |= g.Address.AddressFamily == AddressFamily.InterNetwork && g.Address.ToString() != "0.0.0.0"; if (!out_) continue;
                foreach (UnicastIPAddressInformation a in p.UnicastAddresses) if (a.Address.AddressFamily == AddressFamily.InterNetwork && !l.Contains(a.Address.ToString())) l.Add(a.Address.ToString());
            }
            return l;
        }
        public virtual double UpSeconds() { return GetTickCount64() / 1000.0; }
    }

    // ==================================================================================================================

    public sealed partial class Hands
    {
        /// <summary>The tests put a pretend one here.</summary>
        public Machine Pc = new Machine();
        /// <summary>Something is being watched that a sleeping computer would stop, such as a render.</summary>
        public Func<bool> KeepsRunning = delegate { return false; };

        /// <summary>A sentence of the hands themselves; it stands on the card beside what the plan says.</summary>
        void Report(string tr, string en) { string s = Settings.L(tr, en); result.Say = string.IsNullOrEmpty(result.Say) ? s : result.Say + "\n" + s; if (context.Said != null) context.Said(result.Say, null); }
        /// <summary>The user said yes when it was put off for later.</summary>
        bool Agreed(string step) { return context.Agreed != null && Array.IndexOf(context.Agreed.Split('\n'), step) >= 0; }

        void DoSystem(string what)
        {
            if (what.StartsWith("brightness ", StringComparison.Ordinal)) { Brightness(what.Substring(11)); return; }
            switch (what)
            {
                case "lock": Tell("Kilitliyorum", "Locking"); Pc.Lock(); Acted(true); break;
                case "sleep":
                    if (!Agreed("system: sleep")) Ask(KeepsRunning() ? "Bilgisayarı uyku moduna alayım mı? İzlediğim iş yarıda kalır." : "Bilgisayarı uyku moduna alayım mı?", KeepsRunning() ? "Put the computer to sleep? What I am watching would stop." : "Put the computer to sleep?", "putting the computer to sleep");
                    Tell("Uyku moduna alıyorum", "Going to sleep"); Pc.Sleep(); Acted(true); break;
                case "screen-off":
                    if (Pc.SleepsWithScreen && KeepsRunning()) Ask("Bu bilgisayar ekranı kapanınca uykuya geçebilir, izlediğim iş yarıda kalabilir. Yine de kapatayım mı?", "This computer may go to sleep with its screen, and what I am watching could stop. Turn it off anyway?", "turning the screen off");
                    Tell("Ekranı kapatıyorum", "Turning the screen off"); Pc.ScreenOff(); Acted(true); break;
                case "empty-bin": EmptyBin(); break;
                case "save-as": SaveAs(); break;
                case "screenshot":
                    Tell("Ekranın resmini alıyorum", "Taking a picture of the screen"); MakeWay(null); string path = Pc.Picture(); Acted(true); string file = Path.GetFileName(path); Report("Kaydettim: " + file + "\n“Son ekran görüntüsünü aç” dersen açarım.", "Saved: " + file + "\nSay “open the last screenshot” to see it."); break;
                default: throw new PlanException("unknown step");
            }
        }

        void Brightness(string how)
        {
            Tell("Parlaklığı ayarlıyorum", "Setting the brightness"); string[] p = how.Split(' '); int n; bool fixed_ = int.TryParse(p[0], NumberStyles.None, CultureInfo.InvariantCulture, out n); int by = p.Length > 1 ? int.Parse(p[1], CultureInfo.InvariantCulture) : 15; if (p[0] == "down") by = -by;
            int failed; int before = -1; List<int> now = Pc.Brightness(delegate(int was) { if (before < 0) before = was; return fixed_ ? n : was + by; }, out failed); if (now.Count > 0) Instant.Before = before; Check();
            if (now.Count == 0) { result.Verified = false; Report("Bu ekranın parlaklığı bilgisayardan değişmiyor. Ekranın kendi düğmesinden ayarlayabilirsin.", "This screen does not let the computer change its brightness. Use the buttons on the screen itself."); return; }
            Acted(true); Report("Parlaklık yüzde " + now[0] + (failed > 0 ? ". Diğer ekranınki buradan değişmiyor." : "."), "The brightness is at " + now[0] + "%" + (failed > 0 ? ". The other screen does not let me change it." : "."));
        }

        void EmptyBin()
        {
            double bytes; long n = Pc.InBin(out bytes); if (n == 0) { Report("Geri dönüşüm kutusu zaten boş.", "The recycle bin is already empty."); return; }
            string size = Instant.SizeText(bytes); if (!Agreed("system: empty-bin")) Ask(n < 0 ? "Geri dönüşüm kutusu boşaltılsın mı? Geri alınamaz." : "Geri dönüşüm kutusunda " + n + " öğe var (" + size + "). Hepsi kalıcı olarak silinsin mi?", n < 0 ? "Empty the recycle bin? This cannot be undone." : "There are " + n + " items in the recycle bin (" + size + "). Delete all of them for good?", "emptying the recycle bin");
            Tell("Geri dönüşüm kutusunu boşaltıyorum", "Emptying the recycle bin"); if (!Pc.EmptyBin()) throw new PlanException("Windows did not empty the recycle bin"); Acted(true); Report("Geri dönüşüm kutusunu boşalttım.", "The recycle bin is empty.");
        }

        static readonly HashSet<string> noFiles = new HashSet<string>(new[] { "explorer", "systemsettings", "spotify", "whatsapp", "whatsapp.root", "discord", "telegram", "steamwebhelper", "taskmgr", "calculatorapp" });
        /// <summary>The shortcut differs: F12 in Office and Paint, Ctrl+S in a browser, where the same keys with Shift do something else.</summary>
        void SaveAs()
        {
            string program = desk.Process(Window()); if (noFiles.Contains(program)) throw new PlanException("this program has no 'save as'");
            string keys = IsOffice(program) || program == "mspaint" ? "f12" : Safety.IsBrowser(program) ? "ctrl+s" : "ctrl+shift+s"; Tell("Farklı kaydet penceresini açıyorum", "Opening “save as”"); PressKeys(PlanParser.ParseKey(keys), keys);
        }

        // ---- "müzik çal" when no player is open

        static readonly string[] players = { "spotify", "apple music", "youtube music", "deezer", "tidal", "amazon music", "fizy", "muud", "itunes", "medya oynatici", "media player", "windows media player", "vlc media player", "aimp", "foobar2000", "winamp" };
        static readonly Regex OfMusic = new Regex(@"(?<![\p{L}\p{N}])(muzi[kg]|sarki|music|song|bir seyler cal)", RegexOptions.CultureInvariant);
        bool playerOpened;
        /// <summary>Opens the player this user has. Only when the words speak of music: "videoyu başlat" must not open one.</summary>
        void OpenPlayer()
        {
            playerOpened = false; if (lastApp != null || !OfMusic.IsMatch(TextTools.Norm(context.Words ?? ""))) return; List<AppEntry> all = KnownApps(TimeSpan.FromMinutes(5), false);
            foreach (string p in players) foreach (AppEntry a in all) if (TextTools.Norm(a.Name) == p && !Safety.IsBlockedApp(a.Name)) { Tell("Açıyorum: " + a.Name, "Opening " + a.Name); Open(a.Name); playerOpened = true; return; }
        }
        /// <summary>It is open, but Windows does not know it as a player yet: the key is what is left, and nobody can say whether it plays.</summary>
        bool StartOpened() { if (!playerOpened) return false; playerOpened = false; desk.Keys(new ushort[] { 0xB3 }); Acted(true); result.Verified = false; Report(lastApp + " açık. Çalmaya başlamazsa bir şarkı seç.", lastApp + " is open. If nothing plays, choose a song."); return true; }
    }
}
