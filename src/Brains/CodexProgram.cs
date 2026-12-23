// OpenAI's own Codex program on this PC: where it can be, and whether it really comes from OpenAI. Süzül never downloads it and never starts one without a valid signature.
// The usual places follow the installers of OpenAI and app/codex.js and app/connector.js of Opensky. The signature: learn.microsoft.com/windows/win32/seccrypto/example-c-program--verifying-the-signature-of-a-pe-file
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;

namespace Suzul
{
    static class CodexProgram
    {
        /// <summary>How OpenAI says it is installed. Opened only on a press of the user.</summary>
        public const string InstallPage = "https://learn.chatgpt.com/docs/codex/cli";
        /// <summary>All that are there, best place first. Tests put their own answer here.</summary>
        internal static Func<List<string>> Places = Usual;
        /// <summary>Looks at files only, starts nothing. null: there is none.</summary>
        public static string First { get { return Places().FirstOrDefault(); } }

        static readonly object gate = new object(); static List<string> known; static string knownFor; static int knownAt;
        static List<string> Usual()
        {
            string chosen = Settings.Current.BrainCodex;
            lock (gate)
            {
                if (known == null || knownFor != chosen || Environment.TickCount - knownAt > 3000) { known = IsName(chosen) && File.Exists(chosen) ? new List<string> { chosen } : Search(Environment.GetEnvironmentVariable);      // one that was moved or updated away leaves the usual places
                    knownFor = chosen; knownAt = Environment.TickCount; }
                return known.ToList();
            }
        }
        /// <summary>The user installed it or chose another file just now.</summary>
        public static void LookAgain() { lock (gate) known = null; }
        /// <summary>codex.exe, or the name of the file on the page of its releases. Other programs of OpenAI are signed as well, and they open windows.</summary>
        public static bool IsName(string file) { try { return Regex.IsMatch(Path.GetFileName(file), @"^codex(-(x86_64|aarch64)-pc-windows-msvc)?\.exe$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); } catch (ArgumentException) { return false; } }

        internal static List<string> Search(Func<string, string> variable)
        {
            var found = new List<string>(); Func<string, string> v = n => variable(n) ?? "";
            Action<string, string> add = delegate(string folder, string rest) { if (!Here(folder)) return; string f = Path.Combine(folder, rest); if (File.Exists(f) && !found.Contains(f, StringComparer.OrdinalIgnoreCase)) found.Add(f); };
            string user = v("USERPROFILE"), home = v("CODEX_HOME"), npm = Here(v("APPDATA")) ? Path.Combine(v("APPDATA"), "npm") : "";
            if (Here(home)) add(home, @"packages\standalone\current\bin\codex.exe"); add(user, @".codex\packages\standalone\current\bin\codex.exe"); add(user, @".local\bin\codex.exe"); add(v("LOCALAPPDATA"), @"Programs\OpenAI\Codex\bin\codex.exe");
            foreach (string p in v("PATH").Split(';').Select(x => x.Trim().Trim('"'))) { add(p, "codex.exe"); if (Here(p) && File.Exists(Path.Combine(p, "codex.cmd"))) foreach (string f in InPackage(p)) add(f, ""); }
            foreach (string f in InPackage(npm)) add(f, "");
            if (Here(v("APPDATA"))) foreach (string f in Folders(Path.Combine(v("APPDATA"), @"Opensky\connector"), "*").OrderByDescending(Version)) add(f, "codex.exe");
            return found;
        }
        /// <summary>A full path on a drive of this PC. A network drive that is away would hold up everything.</summary>
        static bool Here(string folder)
        {
            try { return folder.Length > 2 && folder[1] == ':' && Path.IsPathRooted(folder) && new DriveInfo(folder.Substring(0, 1)).DriveType != DriveType.Network; } catch (ArgumentException) { return false; }
        }
        /// <summary>npm puts a script in the way, which would need node. The program itself lies deeper in the package.</summary>
        static IEnumerable<string> InPackage(string npm)
        {
            if (!Here(npm)) yield break; string own = Path.Combine(npm, @"node_modules\@openai");
            foreach (string package in Folders(Path.Combine(own, @"codex\node_modules\@openai"), "codex-win32-*").Concat(Folders(own, "codex-win32-*")).Concat(Folders(own, "codex")))
                foreach (string kind in Folders(Path.Combine(package, "vendor"), "*-pc-windows-msvc")) foreach (string at in new[] { @"bin\codex.exe", @"codex\codex.exe" }) yield return Path.Combine(kind, at);
        }
        static string[] Folders(string at, string like) { try { return Directory.Exists(at) ? Directory.GetDirectories(at, like) : new string[0]; } catch (IOException) { return new string[0]; } catch (UnauthorizedAccessException) { return new string[0]; } }
        static Version Version(string folder) { Version v; return System.Version.TryParse(Path.GetFileName(folder), out v) ? v : new Version(0, 0); }

        // ---------------------------------------------------------------- the signature

        /// <summary>The names OpenAI signs its programs with.</summary>
        internal static readonly string[] OpenAi = { "OpenAI OpCo, LLC", "OpenAI, L.L.C.", "OpenAI, LLC", "OpenAI, Inc." };

        /// <summary>null: the file is whole, the signature and its chain are valid, and one of these organizations signed it. Else why not, for the log. file: open, so that nobody changes it between this look and the start.</summary>
        internal static string Wrong(FileStream file, params string[] organizations)
        {
            string signer; uint bad = Verify(file, true, out signer);
            // Windows has no news about withdrawn certificates at hand: the rest of the check decides then. Asking for them online could take a minute and tell others what is started here.
            if (bad == 0x800B010E || bad == 0x80092012 || bad == 0x80092013) bad = Verify(file, false, out signer);
            if (bad != 0) return "signature not valid, 0x" + bad.ToString("X8"); return organizations.Contains(signer) ? null : "signed by somebody else";
        }

        /// <summary>Where the open file really lies. "current" in the folders of OpenAI is a link, and it may lead somewhere else by the time of the start.</summary>
        internal static string Real(FileStream file)
        {
            var b = new StringBuilder(1024); int n = GetFinalPathNameByHandle(file.SafeFileHandle, b, b.Capacity, 0); if (n <= 0 || n >= b.Capacity) throw new IOException("no final path"); string s = b.ToString();
            return s.StartsWith(@"\\?\UNC\", StringComparison.Ordinal) ? @"\\" + s.Substring(8) : s.StartsWith(@"\\?\", StringComparison.Ordinal) ? s.Substring(4) : s;
        }

        static uint Verify(FileStream file, bool withdrawn, out string signer)
        {
            signer = ""; var f = new FileInfoW { Size = Marshal.SizeOf(typeof(FileInfoW)), Path = file.Name, Handle = file.SafeFileHandle.DangerousGetHandle() }; Guid action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"); IntPtr p = Marshal.AllocHGlobal(f.Size);
            try
            {
                Marshal.StructureToPtr(f, p, false);
                // No window (2), a file (1), keep the result (1); only what Windows has already (0x1000), the whole chain (1) or no news (0x10).
                var d = new TrustData { Size = Marshal.SizeOf(typeof(TrustData)), Ui = 2, Revocation = withdrawn ? 1 : 0, Kind = 1, File = p, State = 1, Flags = withdrawn ? 0x1000 | 0x40 : 0x1000 | 0x10 };
                uint result = WinVerifyTrust(new IntPtr(-1), ref action, ref d);
                try { if (result == 0) signer = Signer(d.StateData); } finally { d.State = 2; WinVerifyTrust(new IntPtr(-1), ref action, ref d); }
                return result;
            }
            finally { Marshal.DestroyStructure(p, typeof(FileInfoW)); Marshal.FreeHGlobal(p); }
        }
        /// <summary>The organization in the certificate that was just checked, not in one that is read from the file a second time.</summary>
        static string Signer(IntPtr state)
        {
            IntPtr data = WTHelperProvDataFromStateData(state), signer = data == IntPtr.Zero ? data : WTHelperGetProvSignerFromChain(data, 0, false, 0), proof = signer == IntPtr.Zero ? signer : WTHelperGetProvCertFromChain(signer, 0); if (proof == IntPtr.Zero) return "";
            IntPtr certificate = Marshal.ReadIntPtr(proof, IntPtr.Size); if (certificate == IntPtr.Zero) return ""; var name = new StringBuilder(256); CertGetNameString(certificate, 3, 0, "2.5.4.10", name, name.Capacity); return name.ToString();
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct FileInfoW { public int Size; [MarshalAs(UnmanagedType.LPWStr)] public string Path; public IntPtr Handle, Subject; }
        [StructLayout(LayoutKind.Sequential)] struct TrustData { public int Size; public IntPtr Policy, Sip; public int Ui, Revocation, Kind; public IntPtr File; public int State; public IntPtr StateData, Url; public int Flags, Context; public IntPtr Signature; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern int GetFinalPathNameByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle file, StringBuilder path, int size, int flags);
        [DllImport("wintrust.dll")] static extern uint WinVerifyTrust(IntPtr window, ref Guid action, ref TrustData data);
        [DllImport("wintrust.dll")] static extern IntPtr WTHelperProvDataFromStateData(IntPtr state);
        [DllImport("wintrust.dll")] static extern IntPtr WTHelperGetProvSignerFromChain(IntPtr data, int signer, [MarshalAs(UnmanagedType.Bool)] bool counter, int number);
        [DllImport("wintrust.dll")] static extern IntPtr WTHelperGetProvCertFromChain(IntPtr signer, int number);
        [DllImport("crypt32.dll", CharSet = CharSet.Unicode)] static extern int CertGetNameString(IntPtr certificate, int type, int flags, [MarshalAs(UnmanagedType.LPStr)] string what, StringBuilder name, int size);
    }
}
