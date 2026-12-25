// The usual folders and the search index of Windows.
using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Suzul
{
    public sealed partial class FileFinder
    {
        // ---- Windows -------------------------------------------------------------------------------------------------
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);
        static string Known(string id) { IntPtr p; if (SHGetKnownFolderPath(new Guid(id), 0, IntPtr.Zero, out p) != 0) { if (p != IntPtr.Zero) Marshal.FreeCoTaskMem(p); return null; } try { return Marshal.PtrToStringUni(p); } finally { Marshal.FreeCoTaskMem(p); } }
        static List<string> KnownFolders(string where)
        {
            const string downloads = "374DE290-123F-4565-9164-39C4925E467B", screenshots = "B7BEDE81-DF94-4682-A7D8-57A52620B86F"; string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            string[] l = where == "downloads" ? new[] { Known(downloads) } : where == "screenshots" ? new[] { Known(screenshots), Path.Combine(pictures, "Screenshots"), Path.Combine(pictures, "Ekran Görüntüleri") } : where == "desktop" ? new[] { desktop } : where == "documents" ? new[] { documents } : new[] { Known(downloads), desktop, documents, pictures, Environment.GetFolderPath(Environment.SpecialFolder.MyVideos) };
            var r = new List<string>(); foreach (string f in l) if (!string.IsNullOrEmpty(f) && Directory.Exists(f) && !r.Exists(delegate(string x) { return x.Equals(f, StringComparison.OrdinalIgnoreCase); })) r.Add(f); return r;
        }

        /// <summary>The index of Windows. Letters that Turkish and English write differently are sent as "any letter" and compared here.</summary>
        internal static string Sql(FileWish w)
        {
            var b = new StringBuilder("SELECT TOP 200 System.ItemUrl, System.DateModified FROM SystemIndex WHERE scope='file:'");
            foreach (string part in TextTools.Norm(w.Name).Split(' ')) { var p = new StringBuilder(); foreach (char c in part) p.Append(c < 128 && char.IsLetterOrDigit(c) && "cgiosu".IndexOf(c) < 0 ? c : '_'); if (p.Length > 0 && p.ToString().Trim('_') != "") b.Append(" AND System.FileName LIKE '%").Append(p).Append("%'"); }
            if (w.Types != null) { b.Append(" AND ("); for (int i = 0; i < w.Types.Length; i++) b.Append(i > 0 ? " OR " : "").Append("System.FileExtension = '.").Append(w.Types[i]).Append('\''); b.Append(')'); }
            if (w.From != null) b.Append(" AND System.DateModified >= '").Append(w.From.Value.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append("' AND System.DateModified < '").Append(w.To.Value.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append('\'');
            return b.Append(" ORDER BY System.DateModified DESC").ToString();
        }
        /// <summary>"file:C:/Users/x/a.pdf". The path that Windows shows people is translated ("C:\Kullanıcılar") and leads nowhere.</summary>
        internal static string PathOfUrl(string url) { return url != null && url.StartsWith("file:", StringComparison.OrdinalIgnoreCase) ? url.Substring(5).TrimStart('/').Replace('/', '\\') : null; }
        static List<FoundFile> AskIndex(FileWish wish, Func<bool> end)
        {
            var r = new List<FoundFile>(); using (var c = new OleDbConnection("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';")) { c.Open(); using (var q = new OleDbCommand(Sql(wish), c)) using (var read = q.ExecuteReader()) while (read.Read() && !end()) { string p = PathOfUrl(read[0] as string); if (p == null || p.IndexOf(":\\", StringComparison.Ordinal) != 1) continue; object t = read[1]; r.Add(new FoundFile { Path = p, Time = t is DateTime ? DateTime.SpecifyKind((DateTime)t, DateTimeKind.Utc).ToLocalTime() : DateTime.MinValue }); } } 
            return r.FindAll(delegate(FoundFile f) { return !Private(f.Path) && File.Exists(f.Path); });
        }
    }
}
