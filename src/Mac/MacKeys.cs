// Shortcuts of Windows as those of the Mac. Plans, taught jobs and the tables of Süzül say "ctrl+c"; here that is Command+C. What has another key on the Mac
// (going back, the end of a line, closing a program) is turned into that key.
using System;
using System.Collections.Generic;

namespace Suzul
{
    static class MacKeys
    {
        public const int Shift = 1, Control = 2, Option = 4, Command = 8;
        static readonly Dictionary<ushort, int> codes = new Dictionary<ushort, int> {
            { 0x0D, 36 }, { 9, 48 }, { 0x1B, 53 }, { 0x20, 49 }, { 8, 51 }, { 0x2E, 117 }, { 0x2D, 114 }, { 0x24, 115 }, { 0x23, 119 }, { 0x21, 116 }, { 0x22, 121 }, { 0x26, 126 }, { 0x28, 125 }, { 0x25, 123 }, { 0x27, 124 }, { 0x6B, 69 }, { 0x6D, 78 },
            { 0x70, 122 }, { 0x71, 120 }, { 0x72, 99 }, { 0x73, 118 }, { 0x74, 96 }, { 0x75, 97 }, { 0x76, 98 }, { 0x77, 100 }, { 0x78, 101 }, { 0x79, 109 }, { 0x7A, 103 }, { 0x7B, 111 } };
        // Where the letters stand on an American keyboard; for layouts without Latin letters, where shortcuts go by place.
        const string Letters = "asdfhgzxcv§bqweryt123465=97-80]ou[ip\nlj'k;\\,/nm.";
        static int Place(char c) { return Letters.IndexOf(char.ToLowerInvariant(c)); }

        // A sign that needs shift or option on this keyboard. The shared code hands it back as a key, so it gets a number that Windows does not use.
        const int First = 0xC1; static readonly List<int> signs = new List<int>();
        /// <summary>As Windows answers it: the key, and in the next byte 1 for shift and 4 for alt; -1: there is none.</summary>
        public static int For(char c)
        {
            int k = Mac.sz_key_for(c); if (k < 0) return -1; lock (signs) { int code = k & 0xFF, i = signs.IndexOf(code); if (i < 0) { if (signs.Count >= 25) return -1; signs.Add(code); i = signs.Count - 1; } return First + i | ((k & 256) != 0 ? 0x100 : 0) | ((k & 512) != 0 ? 0x400 : 0); }
        }
        static int Code(ushort k)
        {
            int c; if (codes.TryGetValue(k, out c)) return c; lock (signs) if (k >= First && k - First < signs.Count) return signs[k - First]; if (k >= 'A' && k <= 'Z' || k >= '0' && k <= '9') { char l = char.ToLowerInvariant((char)k); int f = Mac.sz_key_for(l); return f >= 0 && (f & ~0xFF) == 0 ? f : Place(l); } return -1;
        }

        static readonly Dictionary<ushort, int> media = new Dictionary<ushort, int> { { 0xAF, 0 }, { 0xAE, 1 }, { 0xAD, 7 }, { 0xB3, 16 }, { 0xB0, 17 }, { 0xB1, 18 } };
        /// <summary>The key and its modifiers on the Mac. key -1: only modifiers, or nothing that exists here.</summary>
        internal static void Translate(IList<ushort> keys, string program, out int key, out int modifiers)
        {
            bool ctrl = keys.Contains(0x11), alt = keys.Contains(0x12), shift = keys.Contains(0x10); ushort main = 0; foreach (ushort k in keys) if (k != 0x10 && k != 0x11 && k != 0x12) main = k; modifiers = (ctrl ? Command : 0) | (alt ? Option : 0) | (shift ? Shift : 0); key = main == 0 ? -1 : Code(main); int s = shift ? Shift : 0; bool finder = program == "finder";
            if (ctrl && !alt) switch (main)
                {
                    case 'Y': key = Code('Z'); modifiers = Command | Shift; return; case 'H': key = Code('F'); modifiers = Command | Option; if (Safety.IsBrowser(program)) { key = Code('Y'); modifiers = Command; } return;      // Command+H hides the program here
                    case 0x24: key = 126; modifiers = Command | s; return; case 0x23: key = 125; modifiers = Command | s; return; case 8: if (finder) { modifiers = Command; return; } modifiers = Option | s; return; case 0x25: case 0x27: case 0x2E: modifiers = Option | s; return;
                    case 9: modifiers = Control | s; return; case 0x73: key = Code('W'); modifiers = Command; return; case 'J': if (Safety.IsBrowser(program)) modifiers = Command | Shift; return; case 0x1B: modifiers = Command | Option; return;
                }
            else if (alt && !ctrl) switch (main)
                {
                    case 0x73: key = Code('Q'); modifiers = Command; return; case 9: modifiers = Command | s; return; case 0x26: modifiers = Command; return;
                    case 0x25: case 0x27: int b = Mac.sz_key_for(main == 0x25 ? '[' : ']'); if (b >= 0 && (b & ~0xFF) == 0) key = b; modifiers = Command; return;
                }
            else if (!ctrl && !alt) switch (main)
                {
                    case 0x74: key = Code('R'); modifiers = Command | s; return; case 0x7A: key = Code('F'); modifiers = Command | Control; return; case 0x24: key = 123; modifiers = Command | s; return; case 0x23: key = 124; modifiers = Command | s; return;
                    case 0x7B: key = Code('S'); modifiers = Command | Shift; return; case 0x2C: key = Code('5'); modifiers = Command | Shift; return; case 0x71: if (finder) key = 36; return; case 0x2E: if (finder) { key = 51; modifiers = Command; } return;
                }
        }
        public static void Press(IList<ushort> keys, string program)
        {
            int m; if (keys.Count == 1 && media.TryGetValue(keys[0], out m)) { Mac.sz_media(m); return; } int key, modifiers; Translate(keys, program, out key, out modifiers); if (key >= 0) Mac.sz_key(key, modifiers);
        }
    }
}
