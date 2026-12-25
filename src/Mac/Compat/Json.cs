// The JSON reader and writer of the .NET Framework under its old name, as far as Süzül uses it, so that files and answers mean the same on both systems.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;

namespace System.Web.Script.Serialization
{
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)] public sealed class ScriptIgnoreAttribute : Attribute { }

    public sealed class JavaScriptSerializer
    {
        public int MaxJsonLength = 2097152, RecursionLimit = 100;

        // ---- reading
        /// <summary>Objects are dictionaries, lists are arrays; a number is an int when it fits, else a long, a decimal or a double. Bad text throws ArgumentException.</summary>
        public object DeserializeObject(string s)
        {
            if (s == null) throw new ArgumentNullException("s"); if (s.Length > MaxJsonLength) throw new ArgumentException("The JSON text is too long.");
            int i = 0; Space(s, ref i); if (i >= s.Length) return null; object o = Value(s, ref i, 1); Space(s, ref i); if (i < s.Length) throw Bad(i); return o;
        }
        public T Deserialize<T>(string s) { object o = To(DeserializeObject(s), typeof(T)); return o == null ? default(T) : (T)o; }

        static ArgumentException Bad(int i) { return new ArgumentException("Invalid JSON at " + i + "."); }
        static void Space(string s, ref int i) { while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n' || s[i] == '\uFEFF')) i++; }
        object Value(string s, ref int i, int depth)
        {
            if (depth > RecursionLimit) throw new ArgumentException("The JSON text is too deep."); Space(s, ref i); if (i >= s.Length) throw Bad(i); char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>(); i++; Space(s, ref i); if (i < s.Length && s[i] == '}') { i++; return d; }
                while (true)
                {
                    Space(s, ref i); if (i >= s.Length || s[i] != '"' && s[i] != '\'') throw Bad(i); string k = Text(s, ref i); Space(s, ref i); if (i >= s.Length || s[i] != ':') throw Bad(i); i++; d[k] = Value(s, ref i, depth + 1); Space(s, ref i);
                    if (i >= s.Length) throw Bad(i); if (s[i] == ',') { i++; continue; } if (s[i] == '}') { i++; return d; } throw Bad(i);
                }
            }
            if (c == '[')
            {
                var l = new List<object>(); i++; Space(s, ref i); if (i < s.Length && s[i] == ']') { i++; return l.ToArray(); }
                while (true) { l.Add(Value(s, ref i, depth + 1)); Space(s, ref i); if (i >= s.Length) throw Bad(i); if (s[i] == ',') { i++; continue; } if (s[i] == ']') { i++; return l.ToArray(); } throw Bad(i); }
            }
            if (c == '"' || c == '\'') return Text(s, ref i);
            int from = i; while (i < s.Length && ",]}: \t\r\n".IndexOf(s[i]) < 0) i++; string w = s.Substring(from, i - from); if (w == "true") return true; if (w == "false") return false; if (w == "null" || w == "undefined") return null; return Number(w, from);
        }
        static object Number(string w, int at)
        {
            if (w.Length == 0 || !(char.IsAsciiDigit(w[0]) || w[0] == '-' || w[0] == '.')) throw Bad(at); int n; long l; decimal m; double d; CultureInfo c = CultureInfo.InvariantCulture;
            if (w.IndexOfAny(new[] { '.', 'e', 'E' }) < 0) { if (int.TryParse(w, NumberStyles.AllowLeadingSign, c, out n)) return n; if (long.TryParse(w, NumberStyles.AllowLeadingSign, c, out l)) return l; }
            if (w.IndexOfAny(new[] { 'e', 'E' }) < 0 && decimal.TryParse(w, NumberStyles.Number, c, out m)) return m; if (double.TryParse(w, NumberStyles.Float, c, out d) && !double.IsInfinity(d)) return d; throw Bad(at);
        }
        static string Text(string s, ref int i)
        {
            char q = s[i++]; var b = new StringBuilder();
            while (true)
            {
                if (i >= s.Length) throw Bad(i); char c = s[i++]; if (c == q) return b.ToString(); if (c != '\\') { b.Append(c); continue; } if (i >= s.Length) throw Bad(i); c = s[i++];
                switch (c)
                {
                    case 'n': b.Append('\n'); break; case 't': b.Append('\t'); break; case 'r': b.Append('\r'); break; case 'b': b.Append('\b'); break; case 'f': b.Append('\f'); break; case '"': case '\\': case '/': case '\'': b.Append(c); break;
                    case 'u': int v; if (i + 4 > s.Length || !int.TryParse(s.AsSpan(i, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out v)) throw Bad(i); b.Append((char)v); i += 4; break; default: throw Bad(i);
                }
            }
        }

        // ---- into a type
        static readonly Dictionary<Type, Dictionary<string, MemberInfo>> known = new Dictionary<Type, Dictionary<string, MemberInfo>>();
        static Dictionary<string, MemberInfo> Members(Type t)
        {
            lock (known)
            {
                Dictionary<string, MemberInfo> d; if (known.TryGetValue(t, out d)) return d; d = new Dictionary<string, MemberInfo>(StringComparer.OrdinalIgnoreCase);
                foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.Instance)) if (!f.IsDefined(typeof(ScriptIgnoreAttribute), true)) d[f.Name] = f; foreach (PropertyInfo p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance)) if (p.GetIndexParameters().Length == 0 && p.GetGetMethod() != null && !p.IsDefined(typeof(ScriptIgnoreAttribute), true)) d[p.Name] = p; return known[t] = d;
            }
        }
        /// <summary>Lists that go where anything may stand are of the old kind, as in .NET Framework.</summary>
        static object Loose(object o)
        {
            var l = o as object[]; if (l != null) { var a = new ArrayList(l.Length); foreach (object x in l) a.Add(Loose(x)); return a; } var d = o as Dictionary<string, object>; if (d == null) return o; var r = new Dictionary<string, object>(); foreach (var p in d) r[p.Key] = Loose(p.Value); return r;
        }
        static object To(object o, Type t)
        {
            if (t == typeof(object)) return Loose(o); Type inner = Nullable.GetUnderlyingType(t); if (o == null) { if (t.IsValueType && inner == null) throw new InvalidOperationException("Null does not fit " + t.Name + "."); return null; } if (inner != null) t = inner; if (!(o is Dictionary<string, object>) && t.IsInstanceOfType(o)) return o;
            var list = o as object[]; if (list != null)
            {
                if (t.IsArray) { Array a = Array.CreateInstance(t.GetElementType(), list.Length); for (int i = 0; i < list.Length; i++) a.SetValue(To(list[i], t.GetElementType()), i); return a; }
                if (t.IsGenericType && typeof(IList).IsAssignableFrom(t)) { var l = (IList)Activator.CreateInstance(t); foreach (object x in list) l.Add(To(x, t.GetGenericArguments()[0])); return l; } throw new InvalidOperationException("A list does not fit " + t.Name + ".");
            }
            var map = o as Dictionary<string, object>; if (map != null)
            {
                if (typeof(IDictionary).IsAssignableFrom(t) && t.IsGenericType) { var d = (IDictionary)Activator.CreateInstance(t); foreach (var p in map) d[p.Key] = To(p.Value, t.GetGenericArguments()[1]); return d; } if (t.IsPrimitive || t == typeof(string)) throw new InvalidOperationException("An object does not fit " + t.Name + ".");
                object r = Activator.CreateInstance(t); var m = Members(t); foreach (var p in map) { MemberInfo x; if (!m.TryGetValue(p.Key, out x)) continue; var f = x as FieldInfo; if (f != null) { if (!f.IsInitOnly) f.SetValue(r, To(p.Value, f.FieldType)); continue; } var q = (PropertyInfo)x; if (q.GetSetMethod() != null) q.SetValue(r, To(p.Value, q.PropertyType)); } return r;
            }
            if (typeof(IList).IsAssignableFrom(t) || typeof(IDictionary).IsAssignableFrom(t)) throw new InvalidOperationException("A value does not fit " + t.Name + "."); CultureInfo c = CultureInfo.InvariantCulture; var s = o as string;
            if (t == typeof(string)) return Convert.ToString(o, c); if (t.IsEnum) return s != null ? Enum.Parse(t, s, true) : Enum.ToObject(t, o); if (s != null && t == typeof(bool)) return bool.Parse(s); if (t == typeof(DateTime) && s != null) return DateTime.Parse(s, c); if (t == typeof(Guid) && s != null) return new Guid(s);
            if (typeof(IConvertible).IsAssignableFrom(t)) return Convert.ChangeType(o, t, c); throw new InvalidOperationException(o.GetType().Name + " does not fit " + t.Name + ".");
        }

        // ---- writing
        public string Serialize(object o) { var b = new StringBuilder(); Write(b, o, 1); if (b.Length > MaxJsonLength) throw new InvalidOperationException("The JSON text is too long."); return b.ToString(); }
        void Write(StringBuilder b, object o, int depth)
        {
            if (depth > RecursionLimit) throw new ArgumentException("The object is too deep."); if (o == null) { b.Append("null"); return; } CultureInfo c = CultureInfo.InvariantCulture; var s = o as string; if (s != null) { Quote(b, s); return; } if (o is char) { Quote(b, o.ToString()); return; } if (o is bool) { b.Append((bool)o ? "true" : "false"); return; }
            if (o is double) { b.Append(((double)o).ToString("R", c)); return; } if (o is float) { b.Append(((float)o).ToString("R", c)); return; } if (o is Enum) { b.Append(Convert.ToInt64(o, c).ToString(c)); return; } if (o is DateTime) { b.Append("\"\\/Date(").Append((((DateTime)o).ToUniversalTime().Ticks - 621355968000000000L) / 10000).Append(")\\/\""); return; } if (o is Guid) { Quote(b, o.ToString()); return; } if (o is IConvertible) { b.Append(((IConvertible)o).ToString(c)); return; }
            var d = o as IDictionary; if (d != null) { b.Append('{'); bool any = false; foreach (DictionaryEntry e in d) { if (any) b.Append(','); any = true; Quote(b, Convert.ToString(e.Key, c)); b.Append(':'); Write(b, e.Value, depth + 1); } b.Append('}'); return; }
            var l = o as IEnumerable; if (l != null) { b.Append('['); bool any = false; foreach (object x in l) { if (any) b.Append(','); any = true; Write(b, x, depth + 1); } b.Append(']'); return; }
            b.Append('{'); bool some = false; foreach (var m in Members(o.GetType()).Values) { object v = m is FieldInfo ? ((FieldInfo)m).GetValue(o) : ((PropertyInfo)m).GetValue(o); if (some) b.Append(','); some = true; Quote(b, m.Name); b.Append(':'); Write(b, v, depth + 1); } b.Append('}');
        }
        static void Quote(StringBuilder b, string s)
        {
            b.Append('"'); foreach (char c in s) switch (c) { case '"': b.Append("\\\""); break; case '\\': b.Append("\\\\"); break; case '\n': b.Append("\\n"); break; case '\r': b.Append("\\r"); break; case '\t': b.Append("\\t"); break; case '\b': b.Append("\\b"); break; case '\f': b.Append("\\f"); break; default: if (c < ' ' || c == '<' || c == '>' || c == '&' || c == '\'' || c == '\u0085' || c == '\u2028' || c == '\u2029') b.Append("\\u").Append(((int)c).ToString("x4")); else b.Append(c); break; } b.Append('"');
        }
    }
}
