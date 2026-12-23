// The program files inside the setup: an index with size and SHA-256 of every file, then the files one after another, compressed. It is read as a stream
// straight out of the running program, so nothing is ever copied as a whole. scripts/setup.ps1 writes it with the same class (Add-Type), so this file uses nothing else of Süzül.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace Suzul
{
    public sealed class PackedFile { public string Name; public long Size, Packed, At; public byte[] Sha; }

    /// <summary>A file that does not match its SHA-256, or a setup that was cut off while downloading.</summary>
    public sealed class DamagedException : IOException { public DamagedException(string what) : base(what) { } }

    public sealed class SetupPack
    {
        const uint Magic = 0x4B505A53; const int Block = 128 * 1024;
        public string Version = ""; public readonly List<PackedFile> Files = new List<PackedFile>();
        public long Total { get { long n = 0; foreach (PackedFile f in Files) n += f.Size; return n; } }
        Stream from;

        /// <summary>Names use \ and stay below the folder of the program.</summary>
        static bool Good(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 180 || name.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || name.IndexOf(':') >= 0 || name.IndexOf('/') >= 0) return false;
            foreach (string part in name.Split('\\')) if (part.Trim(' ', '.').Length == 0) return false; return true;
        }

        public static void Write(Stream to, string version, IList<string> names, IList<string> files)
        {
            var index = new MemoryStream(); var w = new BinaryWriter(index, Encoding.UTF8); var packed = new List<byte[]>(); w.Write(Magic); w.Write(1); w.Write(version); w.Write(names.Count);
            for (int i = 0; i < names.Count; i++)
            {
                if (!Good(names[i])) throw new ArgumentException("This name does not belong into a setup: " + names[i]); var m = new MemoryStream(); long size = 0; byte[] sha;
                using (FileStream f = File.OpenRead(files[i])) using (SHA256 h = Hash()) { using (var d = new DeflateStream(m, CompressionLevel.Optimal, true)) { var b = new byte[Block]; int n; while ((n = f.Read(b, 0, b.Length)) > 0) { d.Write(b, 0, n); h.TransformBlock(b, 0, n, null, 0); size += n; } } h.TransformFinalBlock(new byte[0], 0, 0); sha = h.Hash; }
                byte[] all = m.ToArray(); packed.Add(all); w.Write(names[i]); w.Write(size); w.Write((long)all.Length); w.Write(sha);
            }
            w.Flush(); byte[] head = index.ToArray(); byte[] own; using (SHA256 h = Hash()) own = h.ComputeHash(head);
            var o = new BinaryWriter(to, Encoding.UTF8); o.Write(head.Length); o.Write(own); o.Write(head); foreach (byte[] p in packed) o.Write(p); o.Flush();
        }

        static SHA256 Hash() { return new SHA256CryptoServiceProvider(); }

        /// <summary>Reads the index. The stream stays open and must be able to seek.</summary>
        public static SetupPack Read(Stream s)
        {
            try
            {
                var r = new BinaryReader(s, Encoding.UTF8); int length = r.ReadInt32(); byte[] own = r.ReadBytes(32); if (length < 16 || length > 1 << 20) throw new DamagedException("index"); byte[] head = r.ReadBytes(length);
                using (SHA256 h = Hash()) if (head.Length != length || !Same(h.ComputeHash(head), own)) throw new DamagedException("index");
                var i = new BinaryReader(new MemoryStream(head), Encoding.UTF8); if (i.ReadUInt32() != Magic || i.ReadInt32() != 1) throw new DamagedException("index"); var p = new SetupPack { from = s, Version = i.ReadString() }; long at = 36 + length;
                for (int n = i.ReadInt32(); n > 0; n--) { var f = new PackedFile { Name = i.ReadString(), Size = i.ReadInt64(), Packed = i.ReadInt64(), Sha = i.ReadBytes(32), At = at }; at += f.Packed; if (!Good(f.Name)) throw new DamagedException(f.Name); p.Files.Add(f); }
                if (s.Length < at) throw new DamagedException("end"); return p;
            }
            catch (EndOfStreamException) { throw new DamagedException("index"); }
        }

        internal static bool Same(byte[] a, byte[] b) { if (a == null || b == null || a.Length != b.Length) return false; int d = 0; for (int i = 0; i < a.Length; i++) d |= a[i] ^ b[i]; return d == 0; }
        public static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant(); }

        /// <summary>Unpacks one file and checks it on the way. step gets the bytes that were written; stop ends it with an OperationCanceledException.</summary>
        public void Unpack(PackedFile f, Stream to, Action<int> step, Func<bool> stop)
        {
            long done = 0;
            using (SHA256 h = Hash())
            {
                try
                {
                    using (var d = new DeflateStream(new Part(from, f.At, f.Packed), CompressionMode.Decompress))
                    {
                        var b = new byte[Block]; int n;
                        while ((n = d.Read(b, 0, b.Length)) > 0) { if (stop()) throw new OperationCanceledException(); done += n; if (done > f.Size) throw new DamagedException(f.Name); to.Write(b, 0, n); h.TransformBlock(b, 0, n, null, 0); step(n); }
                    }
                }
                catch (InvalidDataException) { throw new DamagedException(f.Name); }
                h.TransformFinalBlock(new byte[0], 0, 0); if (done != f.Size || !Same(h.Hash, f.Sha)) throw new DamagedException(f.Name);
            }
        }

        /// <summary>Is this file on the disk already the right one? Then nothing has to be written.</summary>
        public static bool Matches(string file, PackedFile f, Func<bool> stop)
        {
            var i = new FileInfo(file); if (!i.Exists || i.Length != f.Size) return false;
            using (var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, Block, FileOptions.SequentialScan)) using (SHA256 h = Hash())
            {
                var b = new byte[Block]; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { if (stop()) throw new OperationCanceledException(); h.TransformBlock(b, 0, n, null, 0); }
                h.TransformFinalBlock(new byte[0], 0, 0); return Same(h.Hash, f.Sha);
            }
        }

        /// <summary>A piece of the big stream, for reading only.</summary>
        sealed class Part : Stream
        {
            readonly Stream s; readonly long from, length; long at;
            public Part(Stream s, long from, long length) { this.s = s; this.from = from; this.length = length; }
            public override int Read(byte[] b, int offset, int count) { count = (int)Math.Min(count, length - at); if (count <= 0) return 0; s.Position = from + at; int n = s.Read(b, offset, count); at += n; return n; }
            public override bool CanRead { get { return true; } } public override bool CanSeek { get { return false; } } public override bool CanWrite { get { return false; } } public override long Length { get { return length; } }
            public override long Position { get { return at; } set { throw new NotSupportedException(); } } public override void Flush() { } public override long Seek(long o, SeekOrigin w) { throw new NotSupportedException(); } public override void SetLength(long v) { throw new NotSupportedException(); } public override void Write(byte[] b, int o, int c) { throw new NotSupportedException(); }
        }
    }
}
