// Keys and tokens of the user. Windows encrypts them for this user on this PC (CryptProtectData), one file per name in Settings.Home\secrets.
// learn.microsoft.com/windows/win32/api/dpapi/nf-dpapi-cryptprotectdata: only the same user on the same PC can open them again.
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Suzul
{
    public static class Secrets
    {
        static readonly object gate = new object();

        /// <summary>null when there is none. Throws ModelException when it is there but Windows cannot open it any more (another PC, another user, a damaged file).</summary>
        public static string Get(string name)
        {
            string file = FileOf(name); byte[] closed;
            lock (gate)
            {
                if (!File.Exists(file)) return null;
                try { closed = File.ReadAllBytes(file); }
                catch (IOException e) { throw Unreadable(ModelTrouble.Other, e); }
                catch (UnauthorizedAccessException e) { throw Unreadable(ModelTrouble.Other, e); }
            }
            byte[] open;
            try { open = Crypt(closed, name, false); } catch (Win32Exception e) { throw Unreadable(ModelTrouble.Key, e); }
            try { return new UTF8Encoding(false, true).GetString(open); }
            catch (ArgumentException e) { throw Unreadable(ModelTrouble.Key, e); }
            finally { Array.Clear(open, 0, open.Length); }
        }

        /// <summary>Keeps the value in place of an older one; an empty value removes it. The old one stays whole when writing fails. Throws IOException, UnauthorizedAccessException or Win32Exception.</summary>
        public static void Set(string name, string value)
        {
            if (string.IsNullOrEmpty(value)) { Delete(name); return; }
            string file = FileOf(name), part = file + "." + Guid.NewGuid().ToString("N") + ".tmp"; byte[] open = Encoding.UTF8.GetBytes(value), closed;
            try { closed = Crypt(open, name, true); } finally { Array.Clear(open, 0, open.Length); }
            lock (gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                try
                {
                    using (var f = new FileStream(part, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { f.Write(closed, 0, closed.Length); f.Flush(true); }
                    Swap(part, file);
                }
                finally { if (File.Exists(part)) File.Delete(part); }
            }
        }

        /// <summary>Puts the finished file in the place of the old one. Virus scanners hold a file for a moment after each change; giving up then would lose a renewed sign-in or a count.</summary>
        internal static void Swap(string part, string file)
        {
            for (int tries = 0; ; tries++) try { if (File.Exists(file)) File.Replace(part, file, null); else File.Move(part, file); return; } catch (IOException) { if (tries == 10 || !File.Exists(part)) throw; System.Threading.Thread.Sleep(30); }
        }

        public static void Delete(string name) { string file = FileOf(name); lock (gate) if (File.Exists(file)) File.Delete(file); }

        /// <summary>Something is kept under this name. Fast; does not open it.</summary>
        public static bool Has(string name) { return File.Exists(FileOf(name)); }

        static string FileOf(string name)
        {
            bool ok = !string.IsNullOrEmpty(name) && name.Length <= 40;
            if (ok) foreach (char c in name) if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-')) ok = false;
            if (!ok) throw new ArgumentException("A secret is named with a-z, 0-9 and -.", "name");      // it becomes a file name
            return Path.Combine(Settings.Home, "secrets", name + ".bin");
        }

        static ModelException Unreadable(ModelTrouble trouble, Exception cause)
        {
            return new ModelException(trouble, trouble == ModelTrouble.Key
                ? Settings.L("Kayıtlı giriş bilgin bu bilgisayarda açılamadı. Ayarlardan yeniden ekler misin?", "Your saved sign-in could not be opened on this PC. Please add it again in the settings.")
                : Settings.L("Kayıtlı giriş bilgin şu an okunamıyor. Birazdan yeniden dene.", "Your saved sign-in cannot be read right now. Try again in a moment."), 0, cause);
        }

#if MAC
        /// <summary>With a key that lies in the keychain of this user.</summary>
        static byte[] Crypt(byte[] data, string name, bool protect) { byte[] r = Mac.Crypt(data, "Suzul secret 1: " + name, protect); if (r == null) throw new Win32Exception("The keychain did not open it."); return r; }
#else
        [StructLayout(LayoutKind.Sequential)] struct Blob { public int Size; public IntPtr Data; }
        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool CryptProtectData(ref Blob data, string about, ref Blob entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob result);
        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool CryptUnprotectData(ref Blob data, IntPtr about, ref Blob entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob result);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr memory);
        const int NoWindow = 1;      // CRYPTPROTECT_UI_FORBIDDEN: fail, never ask with a window

        static byte[] Crypt(byte[] data, string name, bool protect)
        {
            byte[] extra = Encoding.UTF8.GetBytes("Suzul secret 1: " + name);      // the name is part of it, so a file under another name does not open
            GCHandle d = GCHandle.Alloc(data, GCHandleType.Pinned), x = GCHandle.Alloc(extra, GCHandleType.Pinned); Blob result = new Blob();
            try
            {
                var from = new Blob { Size = data.Length, Data = d.AddrOfPinnedObject() }; var entropy = new Blob { Size = extra.Length, Data = x.AddrOfPinnedObject() };
                bool ok = protect ? CryptProtectData(ref from, null, ref entropy, IntPtr.Zero, IntPtr.Zero, NoWindow, out result) : CryptUnprotectData(ref from, IntPtr.Zero, ref entropy, IntPtr.Zero, IntPtr.Zero, NoWindow, out result);
                if (!ok) throw new Win32Exception(Marshal.GetLastWin32Error());
                var bytes = new byte[result.Size]; Marshal.Copy(result.Data, bytes, 0, bytes.Length);
                if (!protect) Marshal.Copy(new byte[result.Size], 0, result.Data, result.Size);
                return bytes;
            }
            finally { if (result.Data != IntPtr.Zero) LocalFree(result.Data); d.Free(); x.Free(); }
        }
#endif
    }
}
