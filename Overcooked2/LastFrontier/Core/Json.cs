using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace LastFrontier.Core
{
    public static class Json
    {
        private const int MaxDepth = 64;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly Dictionary<Type, FieldInfo[]> FieldCache = new Dictionary<Type, FieldInfo[]>();

        private sealed class Num { public string s; }

        private static FieldInfo[] Fields(Type t)
        {
            lock (FieldCache)
            {
                FieldInfo[] f;
                if (!FieldCache.TryGetValue(t, out f))
                {
                    f = t.GetFields(BindingFlags.Public | BindingFlags.Instance);
                    FieldCache[t] = f;
                }
                return f;
            }
        }

        public static string Write(object o)
        {
            var sb = new StringBuilder(256);
            WriteValue(sb, o, 0);
            return sb.ToString();
        }

        private static void WriteValue(StringBuilder sb, object v, int depth)
        {
            if (depth > MaxDepth) throw new InvalidOperationException("Json.Write: nested too deep (cycle?)");
            if (v == null) { sb.Append("null"); return; }
            var t = v.GetType();
            if (v is string) { WriteString(sb, (string)v); return; }
            if (v is bool) { sb.Append((bool)v ? "true" : "false"); return; }
            if (v is char) { WriteString(sb, v.ToString()); return; }
            if (t.IsEnum) { WriteString(sb, v.ToString()); return; }
            if (v is double) { WriteDouble(sb, (double)v); return; }
            if (v is float) { WriteDouble(sb, (float)v); return; }
            if (t.IsPrimitive || v is decimal) { sb.Append(Convert.ToString(v, Inv)); return; }
            var dict = v as IDictionary;
            if (dict != null)
            {
                sb.Append('{');
                bool first = true;
                foreach (DictionaryEntry e in dict)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    WriteString(sb, Convert.ToString(e.Key, Inv));
                    sb.Append(':');
                    WriteValue(sb, e.Value, depth + 1);
                }
                sb.Append('}');
                return;
            }
            var list = v as IList;
            if (list != null)
            {
                sb.Append('[');
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    WriteValue(sb, list[i], depth + 1);
                }
                sb.Append(']');
                return;
            }
            sb.Append('{');
            var fields = Fields(t);
            for (int i = 0; i < fields.Length; i++)
            {
                if (i > 0) sb.Append(',');
                WriteString(sb, fields[i].Name);
                sb.Append(':');
                WriteValue(sb, fields[i].GetValue(v), depth + 1);
            }
            sb.Append('}');
        }

        private static void WriteDouble(StringBuilder sb, double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) { sb.Append("null"); return; }   // not JSON; reading keeps the default
            string s = d.ToString("R", Inv);
            // Old runtimes' "R" does not always round-trip; G17 always does.
            if (double.Parse(s, NumberStyles.Float, Inv) != d) s = d.ToString("G17", Inv);
            sb.Append(s);
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '/': sb.Append("\\/"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", Inv));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        public static T Read<T>(string s) where T : new()
        {
            if (s == null) throw new FormatException("Json.Read: null input");
            var p = new Parser(s);
            object tree = p.Value(0);
            p.SkipWs();
            if (p.i < s.Length) throw new FormatException("Json.Read: trailing data at " + p.i);
            if (tree == null) throw new FormatException("Json.Read: root is null");
            return (T)ConvertTo(tree, typeof(T), "$", 0);
        }

        private static object ConvertTo(object node, Type t, string path, int depth)
        {
            if (depth > MaxDepth) throw new FormatException("Json.Read: nested too deep at " + path);
            if (node == null) return t.IsValueType ? Activator.CreateInstance(t) : null;
            if (t == typeof(string))
            {
                var str = node as string;
                if (str == null) throw Bad(path, "string");
                return str;
            }
            if (t == typeof(bool))
            {
                if (!(node is bool)) throw Bad(path, "bool");
                return node;
            }
            if (t == typeof(char))
            {
                var str = node as string;
                if (str == null || str.Length != 1) throw Bad(path, "char");
                return str[0];
            }
            if (t.IsEnum)
            {
                var str = node as string;
                try
                {
                    if (str != null) return Enum.Parse(t, str, true);
                    var en = node as Num;
                    if (en != null) return Enum.ToObject(t, long.Parse(en.s, NumberStyles.Integer, Inv));
                }
                catch (Exception e)
                {
                    if (e is FormatException) throw;
                    throw new FormatException("Json.Read: bad enum value at " + path, e);
                }
                throw Bad(path, t.Name);
            }
            if (t.IsPrimitive || t == typeof(decimal))
            {
                var num = node as Num;
                if (num == null) throw Bad(path, "number");
                return ParseNumber(num.s, t, path);
            }
            if (t.IsArray)
            {
                var items = node as List<object>;
                if (items == null) throw Bad(path, "array");
                var et = t.GetElementType();
                var arr = Array.CreateInstance(et, items.Count);
                for (int i = 0; i < items.Count; i++)
                    arr.SetValue(ConvertTo(items[i], et, path + "[" + i + "]", depth + 1), i);
                return arr;
            }
            if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>))
            {
                var items = node as List<object>;
                if (items == null) throw Bad(path, "array");
                var et = t.GetGenericArguments()[0];
                var list = (IList)Activator.CreateInstance(t);
                for (int i = 0; i < items.Count; i++)
                    list.Add(ConvertTo(items[i], et, path + "[" + i + "]", depth + 1));
                return list;
            }
            if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Dictionary<,>))
            {
                var args = t.GetGenericArguments();
                if (args[0] != typeof(string)) throw new FormatException("Json.Read: only string dictionary keys are supported at " + path);
                var obj = node as Dictionary<string, object>;
                if (obj == null) throw Bad(path, "object");
                var dict = (IDictionary)Activator.CreateInstance(t);
                foreach (var kv in obj)
                    dict[kv.Key] = ConvertTo(kv.Value, args[1], path + "." + kv.Key, depth + 1);
                return dict;
            }
            var src = node as Dictionary<string, object>;
            if (src == null) throw Bad(path, "object");
            object inst = Activator.CreateInstance(t);
            var fields = Fields(t);
            for (int i = 0; i < fields.Length; i++)
            {
                object val;
                // Missing or null keeps the field's default: that is how older saves get new fields filled.
                if (!src.TryGetValue(fields[i].Name, out val) || val == null) continue;
                fields[i].SetValue(inst, ConvertTo(val, fields[i].FieldType, path + "." + fields[i].Name, depth + 1));
            }
            return inst;
        }

        private static object ParseNumber(string s, Type t, string path)
        {
            try
            {
                if (t == typeof(double)) return double.Parse(s, NumberStyles.Float, Inv);
                if (t == typeof(float)) return float.Parse(s, NumberStyles.Float, Inv);
                if (t == typeof(decimal)) return decimal.Parse(s, NumberStyles.Float, Inv);
                long l;
                if (!long.TryParse(s, NumberStyles.Integer, Inv, out l))
                {
                    double d = double.Parse(s, NumberStyles.Float, Inv);
                    if (d != Math.Floor(d) || Math.Abs(d) > 9.2e18) throw Bad(path, "integer");
                    l = (long)d;
                }
                return Convert.ChangeType(l, t, Inv);
            }
            catch (FormatException) { throw; }
            catch (Exception e) { throw new FormatException("Json.Read: number out of range at " + path, e); }
        }

        private static FormatException Bad(string path, string want)
        {
            return new FormatException("Json.Read: expected " + want + " at " + path);
        }

        private sealed class Parser
        {
            private readonly string s;
            public int i;

            public Parser(string text) { s = text; }

            public void SkipWs()
            {
                while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r')) i++;
            }

            private FormatException Err(string what)
            {
                return new FormatException("Json.Read: " + what + " at " + i);
            }

            public object Value(int depth)
            {
                if (depth > MaxDepth) throw Err("nested too deep");
                SkipWs();
                if (i >= s.Length) throw Err("unexpected end");
                char c = s[i];
                if (c == '{') return Obj(depth);
                if (c == '[') return Arr(depth);
                if (c == '"') return Str();
                if (c == '-' || (c >= '0' && c <= '9')) return Number();
                if (Lit("true")) return true;
                if (Lit("false")) return false;
                if (Lit("null")) return null;
                throw Err("unexpected '" + c + "'");
            }

            private bool Lit(string word)
            {
                if (string.CompareOrdinal(s, i, word, 0, word.Length) != 0) return false;
                i += word.Length;
                return true;
            }

            private Dictionary<string, object> Obj(int depth)
            {
                var d = new Dictionary<string, object>();
                i++;
                SkipWs();
                if (i < s.Length && s[i] == '}') { i++; return d; }
                while (true)
                {
                    SkipWs();
                    if (i >= s.Length || s[i] != '"') throw Err("expected key");
                    string k = Str();
                    SkipWs();
                    if (i >= s.Length || s[i] != ':') throw Err("expected ':'");
                    i++;
                    d[k] = Value(depth + 1);
                    SkipWs();
                    if (i >= s.Length) throw Err("unexpected end in object");
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == '}') { i++; return d; }
                    throw Err("expected ',' or '}'");
                }
            }

            private List<object> Arr(int depth)
            {
                var l = new List<object>();
                i++;
                SkipWs();
                if (i < s.Length && s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Value(depth + 1));
                    SkipWs();
                    if (i >= s.Length) throw Err("unexpected end in array");
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == ']') { i++; return l; }
                    throw Err("expected ',' or ']'");
                }
            }

            private string Str()
            {
                i++;
                var sb = new StringBuilder();
                while (true)
                {
                    if (i >= s.Length) throw Err("unterminated string");
                    char c = s[i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (i >= s.Length) throw Err("unterminated escape");
                    char e = s[i++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            int code;
                            if (i + 4 > s.Length || !int.TryParse(s.Substring(i, 4), NumberStyles.AllowHexSpecifier, Inv, out code))
                                throw Err("bad \\u escape");
                            sb.Append((char)code);
                            i += 4;
                            break;
                        default: throw Err("bad escape '\\" + e + "'");
                    }
                }
            }

            private Num Number()
            {
                int start = i;
                if (s[i] == '-') i++;
                int digits = Digits();
                if (digits == 0) throw Err("bad number");
                if (i < s.Length && s[i] == '.')
                {
                    i++;
                    if (Digits() == 0) throw Err("bad fraction");
                }
                if (i < s.Length && (s[i] == 'e' || s[i] == 'E'))
                {
                    i++;
                    if (i < s.Length && (s[i] == '+' || s[i] == '-')) i++;
                    if (Digits() == 0) throw Err("bad exponent");
                }
                return new Num { s = s.Substring(start, i - start) };
            }

            private int Digits()
            {
                int n = 0;
                while (i < s.Length && s[i] >= '0' && s[i] <= '9') { i++; n++; }
                return n;
            }
        }

        public static bool SelfTest(out string error)
        {
            error = null;
            try
            {
                var w = Sample();
                string a = Write(w);
                var back = Read<World>(a);
                // Doubles may differ in the last bit on a runtime whose parser is not exact; that must not block saving.
                if (!Same(w, back, "world", 1e-12, out error)) return false;
                if (Write(Read<World>(Write(back))) != Write(back)) { error = "second round trip differs"; return false; }
                return true;
            }
            catch (Exception e)
            {
                error = e.GetType().Name + ": " + e.Message;
                return false;
            }
        }

        internal static World Sample()
        {
            var w = Sim.New("c0ffee-1234", 987654321);
            w.minutes = 4321.123456789;
            w.weather = "storm";
            w.weatherUntil = 4320 + 720;
            w.forecast = "rain";
            w.coins = -7;
            w.reputation = 1000;
            w.chapter = 3;
            w.scene = "greenvale";
            w.restaurantOpen = false;
            w.cargoCap = 2147483647;
            w.unlocks.Add("mill");
            w.unlocks.Add("Tiếng Việt: đã mở khoá \"cối xay\" \\ / ✓");
            w.discoveries.Add("golden_morel");
            w.discoveries.Add("中文 🍅 \u0001\b\f\n\r\t end");
            w.stock.Add(new Stock { loc = "cargo", good = "wood", lots = { new Lot { qty = 3, born = 0.1, quality = 3, rare = true } } });
            w.plots.Add(new Plot { id = "homestead.p01", crop = "tomato", planted = 1.0 / 3, growth = 0.7, water = 0.25, fertility = 0.35, lastFamily = "root", yieldLeft = 2, quality = 2 });
            w.nodes.Add(new Node { id = "greenvale.mushroom.r1", kind = "forage", good = "mushroom", left = 1, regrowAt = 1e-300, rareNode = true });
            w.nodes.Add(new Node { id = "greenvale.fish.01", kind = "fish", good = "fish", biteUntil = 123456.789, nextBite = 1.7976931348623157e308, rareBite = true });
            FeedLog.Push(w, "sold", "Người chơi 1", "tomato", "", 8);
            w.today = new Ledger { day = 4, income = 10, expense = 2, served = 3, lost = 1, sold = 5, harvested = 6 };
            w.history.Add(new Ledger { day = 3, income = 1, expense = 2, served = 3, lost = 4, sold = 5, harvested = 6 });
            w.stats["spoiled"] = 4;
            w.stats["khoá \"lạ\""] = -1;
            w.layout.Add(new Place { unit = "Kitchen Counter (3)", c = 3, r = 13, q = 2 });
            w.layoutMode = true;
            return w;
        }

        // Deep compare by public fields; tolerance is relative, for doubles only (0 = exact).
        internal static bool Same(object a, object b, string path, double tol, out string error)
        {
            error = null;
            if (a == null || b == null)
            {
                if (a == null && b == null) return true;
                error = path + ": one side is null";
                return false;
            }
            if (a.GetType() != b.GetType()) { error = path + ": type " + a.GetType().Name + " vs " + b.GetType().Name; return false; }
            var t = a.GetType();
            if (a is double)
            {
                double x = (double)a, y = (double)b;
                if (x == y || (double.IsNaN(x) && double.IsNaN(y)) || Math.Abs(x - y) <= tol * Math.Max(1, Math.Abs(x))) return true;
                error = path + ": " + x.ToString("R", Inv) + " vs " + y.ToString("R", Inv);
                return false;
            }
            if (a is string || t.IsPrimitive || t.IsEnum || a is decimal)
            {
                if (a.Equals(b)) return true;
                error = path + ": " + a + " vs " + b;
                return false;
            }
            var da = a as IDictionary;
            if (da != null)
            {
                var db = (IDictionary)b;
                if (da.Count != db.Count) { error = path + ": count " + da.Count + " vs " + db.Count; return false; }
                foreach (DictionaryEntry e in da)
                {
                    if (!db.Contains(e.Key)) { error = path + ": missing key " + e.Key; return false; }
                    if (!Same(e.Value, db[e.Key], path + "." + e.Key, tol, out error)) return false;
                }
                return true;
            }
            var la = a as IList;
            if (la != null)
            {
                var lb = (IList)b;
                if (la.Count != lb.Count) { error = path + ": count " + la.Count + " vs " + lb.Count; return false; }
                for (int i = 0; i < la.Count; i++)
                    if (!Same(la[i], lb[i], path + "[" + i + "]", tol, out error)) return false;
                return true;
            }
            var fields = Fields(t);
            for (int i = 0; i < fields.Length; i++)
                if (!Same(fields[i].GetValue(a), fields[i].GetValue(b), path + "." + fields[i].Name, tol, out error)) return false;
            return true;
        }
    }
}
