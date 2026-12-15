// Language choice (English or Arabic) and everything needed to show Arabic in Unity's legacy UI Text:
// - Translation: every piece of text the game shows passes through LocText, which looks it up in
//   Resources/Lang/ar.txt (one "English<TAB>Arabic" pair per line). Long strings are split at the game's own
//   separators (" · ", new lines, rich-text tags, ": " and sentence ends) and each piece is translated on its own.
//   Numbers are written as # in the keys (they are put back in order; #1, #2... reorder them), and {} in a key
//   stands for a name or other changing text (put back as {} or {0}, {1}...). Untranslated pieces stay in English.
// - Shaping: Arabic letters are swapped for their joined forms (initial, medial, final, lam-alef), because
//   legacy Text draws each letter on its own.
// - Right-to-left: each line is reversed for display, keeping numbers and English words in their own order,
//   and LocText wraps long Arabic text itself so its lines come out in the right order.
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace Khaleej
{
    public static class Loc
    {
        const string PrefKey = "khaleej.lang";
        static string lang;
        public static int Version { get; private set; } = 1;

        /// "en" or "ar".
        public static string Lang
        {
            get
            {
                if (lang == null)
                {
                    lang = PlayerPrefs.GetString(PrefKey, "");
                    if (lang != "en" && lang != "ar") lang = Application.systemLanguage == SystemLanguage.Arabic ? "ar" : "en";
                }
                return lang;
            }
        }
        public static bool Arabic => Lang == "ar";
        /// Whether the player has picked a language yet (the first launch asks).
        public static bool Chosen => PlayerPrefs.HasKey(PrefKey);

        public static void Set(string l)
        {
            if (l != "ar") l = "en";
            PlayerPrefs.SetString(PrefKey, l); PlayerPrefs.Save();
            if (l == lang) return;
            lang = l; Version++; segCache.Clear();
            foreach (var t in LocText.All) if (t != null) t.Refresh();
        }

        // ------------------------------------------------------------------ money in the local currency

        /// The country the player is in (UAE, KSA, QAT, BHR, KWT, OMN); set by GulfLife.
        /// Changing it re-renders every LocText, so prices already on screen switch currency at the border.
        public static string Country
        {
            get => country;
            set
            {
                if (value == null) value = "";
                if (value == country) return;
                country = value;
                if (Dollars) return;   // prices stay in dollars: nothing on screen changes
                Version++; segCache.Clear();
                foreach (var t in LocText.All) if (t != null) t.Refresh();
            }
        }
        static string country = "";
        /// The whole game uses one currency (dollars, as before the local-currency experiment). The conversion
        /// code below is kept but switched off; set this to read a preference again to bring it back.
        public static bool Dollars
        {
            get => true;
            set { }
        }
        // the Gulf currencies are pegged to the dollar (the Kuwaiti dinar to a basket, close to this)
        static float Rate(string c) { switch (c) { case "UAE": return 3.6725f; case "KSA": return 3.75f; case "QAT": return 3.64f; case "BHR": return .376f; case "KWT": return .307f; case "OMN": return .3845f; default: return 1f; } }
        static string Code(string c, bool ar)
        {
            switch (c)
            {
                case "UAE": return ar ? "د.إ" : "AED"; case "KSA": return ar ? "ر.س" : "SAR"; case "QAT": return ar ? "ر.ق" : "QAR";
                case "BHR": return ar ? "د.ب" : "BHD"; case "KWT": return ar ? "د.ك" : "KWD"; case "OMN": return ar ? "ر.ع" : "OMR"; default: return "$";
            }
        }
        public static string CurrencyName(string c)
        {
            if (Dollars) return Arabic ? "الدولار" : "US dollars";
            switch (c)
            {
                case "UAE": return Arabic ? "الدرهم الإماراتي" : "UAE dirhams"; case "KSA": return Arabic ? "الريال السعودي" : "Saudi riyals";
                case "QAT": return Arabic ? "الريال القطري" : "Qatari riyals"; case "BHR": return Arabic ? "الدينار البحريني" : "Bahraini dinars";
                case "KWT": return Arabic ? "الدينار الكويتي" : "Kuwaiti dinars"; case "OMN": return Arabic ? "الريال العماني" : "Omani rials";
                default: return Arabic ? "الدولار" : "US dollars";
            }
        }
        static readonly Regex MoneyRe = new Regex(@"\$(\d[\d,]*(?:\.\d+)?)(k\b)?", RegexOptions.Compiled);
        /// Dollar amounts ("$1,250", "$12.5k") shown in the local currency of the country you are in.
        public static string Money(string s)
        {
            if (Dollars || string.IsNullOrEmpty(Country) || s.IndexOf('$') < 0) return s;
            float rate = Rate(Country); bool ar = Arabic; string code = Code(Country, ar);
            bool fine = Country == "BHR" || Country == "KWT" || Country == "OMN";   // dinars and Omani rials are worth more: show decimals
            return MoneyRe.Replace(s, m =>
            {
                if (!float.TryParse(m.Groups[1].Value.Replace(",", ""), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v)) return m.Value;
                if (m.Groups[2].Success) v *= 1000;
                v *= rate;
                string n = v >= 10000 && m.Groups[2].Success ? (v / 1000f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "k"
                         : fine && v < 1000 ? v.ToString("N2", System.Globalization.CultureInfo.InvariantCulture)
                         : Mathf.RoundToInt(v).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
                return ar ? n + " " + code : code + " " + n;
            });
        }

        // ------------------------------------------------------------------ fonts

        static Font arFont; static bool arTried;
        /// An OS font that has the Arabic presentation forms (Arial and Tahoma on Windows, Geeza Pro on Apple, Noto on Android).
        public static Font ArabicFont
        {
            get
            {
                if (arTried) return arFont; arTried = true;
                try { arFont = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Tahoma", "Segoe UI", "Geeza Pro", "Noto Naskh Arabic", "Noto Sans Arabic", "Droid Arabic Naskh", "Roboto" }, 16); } catch { arFont = null; }
                return arFont;
            }
        }

        // ------------------------------------------------------------------ translation

        static Dictionary<string, string> dict;
        static List<(Regex re, string ar, string kinds)> templates;
        static readonly Dictionary<string, string> segCache = new Dictionary<string, string>();
        static readonly Regex Sep = new Regex(@"(<[^<>]{1,40}>|\n| · | \| |: |\. (?=[A-Z])|, then |\? |! )", RegexOptions.Compiled);
        static readonly Regex Num = new Regex(@"[$]?[+-]?\d[\d,]*(?:\.\d+)?%?", RegexOptions.Compiled);
        const string NumPat = @"([$]?[+-]?\d[\d,]*(?:\.\d+)?%?)";

        static void Load()
        {
            dict = new Dictionary<string, string>(); templates = new List<(Regex, string, string)>();
            var ta = Resources.Load<TextAsset>("Lang/ar");
            if (ta == null) return;
            foreach (var raw in ta.text.Split('\n'))
            {
                var line = raw.TrimEnd('\r'); if (line.Length == 0 || line[0] == ';') continue;
                int tab = line.IndexOf('\t'); if (tab <= 0) continue;
                string en = line.Substring(0, tab), ar = line.Substring(tab + 1).Replace("\\n", "\n");
                if (en.Contains("{}"))
                {
                    var pat = Regex.Escape(en).Replace(@"\{}", "(.+?)").Replace(@"\#", NumPat).Replace("#", NumPat);
                    // the order of the captures: p = a {} (text), n = a # (number)
                    var kinds = new StringBuilder();
                    for (int i = 0; i < en.Length; i++) { if (en[i] == '#') kinds.Append('n'); else if (en[i] == '{' && i + 1 < en.Length && en[i + 1] == '}') { kinds.Append('p'); i++; } }
                    try { templates.Add((new Regex("^" + pat + "$"), ar, kinds.ToString())); } catch { }
                }
                else dict[en] = ar;
            }
            // longer templates first, so the most specific one wins
            templates.Sort((a, b) => b.re.ToString().Length.CompareTo(a.re.ToString().Length));
        }

        /// The Arabic for an English text (unchanged when the language is English or nothing matches).
        public static string Tr(string s)
        {
            if (!Arabic || string.IsNullOrEmpty(s)) return s;
            if (dict == null) Load();
            if (!Sep.IsMatch(s)) return Piece(s);
            var sb = new StringBuilder(s.Length + 16);
            foreach (var p in Sep.Split(s))
            {
                if (p.Length == 0) continue;
                if (Sep.IsMatch(p) && Sep.Match(p).Length == p.Length) sb.Append(SepAr(p));
                else sb.Append(Piece(p));
            }
            return sb.ToString();
        }

        static string SepAr(string p)
        {
            switch (p)
            {
                case "? ": return "؟ ";
                case ", then ": return "، ثم ";
                default: return p;
            }
        }

        /// One piece between separators: keep its surrounding spaces, translate the words.
        static string Piece(string p)
        {
            int a = 0, b = p.Length;
            while (a < b && char.IsWhiteSpace(p[a])) a++;
            while (b > a && char.IsWhiteSpace(p[b - 1])) b--;
            if (a >= b) return p;
            string core = p.Substring(a, b - a), t = Core(core);
            return a == 0 && b == p.Length ? t : p.Substring(0, a) + t + p.Substring(b);
        }

        static string Core(string s)
        {
            if (segCache.TryGetValue(s, out var hit)) return hit;
            string r = Lookup(s, true) ?? s;
            if (segCache.Count > 20000) segCache.Clear();
            segCache[s] = r; return r;
        }

        static string Lookup(string s, bool useTemplates)
        {
            if (dict.TryGetValue(s, out var ar)) return ar;
            if (!HasLetters(s)) return null;
            // numbers written as #
            var nums = new List<string>();
            string key = Num.Replace(s, m => { nums.Add(m.Value); return "#"; });
            if (nums.Count > 0 && dict.TryGetValue(key, out ar)) return PutNumbers(ar, nums);
            // a trailing full stop or exclamation that the key leaves out
            if (s.Length > 1 && (s[s.Length - 1] == '.' || s[s.Length - 1] == '!'))
            {
                var inner = Lookup(s.Substring(0, s.Length - 1), useTemplates);
                if (inner != null) return inner + s[s.Length - 1];
            }
            if (!useTemplates) return null;
            foreach (var (re, tr, kinds) in templates)
            {
                var m = re.Match(s); if (!m.Success) continue;
                var parts = new List<string>(); var numbers = new List<string>();
                for (int i = 1; i < m.Groups.Count; i++)
                {
                    var g = m.Groups[i].Value;
                    bool isNum = i - 1 < kinds.Length ? kinds[i - 1] == 'n' : false;
                    if (isNum) numbers.Add(g);
                    else parts.Add(Num.IsMatch(g) && Num.Match(g).Length == g.Length ? g : Lookup(g.Trim(), false) ?? g);
                }
                string o = tr;
                for (int i = 0; i < parts.Count; i++) o = o.Replace("{" + i + "}", parts[i]);
                int k = 0; o = Regex.Replace(o, @"\{\}", _ => k < parts.Count ? parts[k++] : "");
                return PutNumbers(o, numbers);
            }
            return null;
        }

        static string PutNumbers(string ar, List<string> nums)
        {
            if (nums.Count == 0) return ar;
            var sb = new StringBuilder(ar.Length + 8); int k = 0;
            for (int i = 0; i < ar.Length; i++)
            {
                char c = ar[i];
                if (c != '#') { sb.Append(c); continue; }
                if (i + 1 < ar.Length && ar[i + 1] >= '1' && ar[i + 1] <= '9') { int n = ar[i + 1] - '1'; sb.Append(n < nums.Count ? nums[n] : ""); i++; }
                else sb.Append(k < nums.Count ? nums[k++] : "#");
            }
            return sb.ToString();
        }

        static bool HasLetters(string s) { foreach (char c in s) if (char.IsLetter(c)) return true; return false; }

        // ------------------------------------------------------------------ Arabic shaping

        public static bool IsArabic(char c) => (c >= '\u0600' && c <= '\u06FF') || (c >= '\uFB50' && c <= '\uFDFF') || (c >= '\uFE70' && c <= '\uFEFF');
        /// Whether a paragraph reads right to left: its first letter (outside rich-text tags) is Arabic.
        /// "Wadi rescue · إنقاذ الوادي · ..." is an English line with an Arabic phrase in it, laid out left to right.
        public static bool RtlBase(string s)
        {
            if (s == null) return false; bool tag = false;
            foreach (char c in s)
            {
                if (c == '<') tag = true; else if (c == '>') { tag = false; continue; }
                if (tag) continue;
                if (IsArabic(c)) return true;
                if (char.IsLetter(c)) return false;
            }
            return false;
        }
        /// A left-to-right line in display order: each run of Arabic (with the spaces and marks inside it) is reversed in
        /// place, everything else keeps its order.
        public static string VisualLtr(string s)
        {
            if (!HasArabic(s)) return s;
            var sb = new StringBuilder(s.Length); int i = 0;
            while (i < s.Length)
            {
                if (!IsArabic(s[i])) { sb.Append(s[i]); i++; continue; }
                int j = i, last = i;
                while (j < s.Length && (IsArabic(s[j]) || s[j] == ' ' || s[j] == '\u0640')) { if (IsArabic(s[j])) last = j; j++; }
                for (int k = last; k >= i; k--) sb.Append(Mirror(s[k]));
                i = last + 1;
            }
            return sb.ToString();
        }
        public static bool HasArabic(string s) { if (s == null) return false; foreach (char c in s) if (IsArabic(c)) return true; return false; }

        // isolated, final, initial, medial (0 = the letter has no such form)
        static readonly Dictionary<char, char[]> Forms = new Dictionary<char, char[]>
        {
            ['\u0621'] = new[] { '\uFE80', '\0', '\0', '\0' }, ['\u0622'] = new[] { '\uFE81', '\uFE82', '\0', '\0' },
            ['\u0623'] = new[] { '\uFE83', '\uFE84', '\0', '\0' }, ['\u0624'] = new[] { '\uFE85', '\uFE86', '\0', '\0' },
            ['\u0625'] = new[] { '\uFE87', '\uFE88', '\0', '\0' }, ['\u0626'] = new[] { '\uFE89', '\uFE8A', '\uFE8B', '\uFE8C' },
            ['\u0627'] = new[] { '\uFE8D', '\uFE8E', '\0', '\0' }, ['\u0628'] = new[] { '\uFE8F', '\uFE90', '\uFE91', '\uFE92' },
            ['\u0629'] = new[] { '\uFE93', '\uFE94', '\0', '\0' }, ['\u062A'] = new[] { '\uFE95', '\uFE96', '\uFE97', '\uFE98' },
            ['\u062B'] = new[] { '\uFE99', '\uFE9A', '\uFE9B', '\uFE9C' }, ['\u062C'] = new[] { '\uFE9D', '\uFE9E', '\uFE9F', '\uFEA0' },
            ['\u062D'] = new[] { '\uFEA1', '\uFEA2', '\uFEA3', '\uFEA4' }, ['\u062E'] = new[] { '\uFEA5', '\uFEA6', '\uFEA7', '\uFEA8' },
            ['\u062F'] = new[] { '\uFEA9', '\uFEAA', '\0', '\0' }, ['\u0630'] = new[] { '\uFEAB', '\uFEAC', '\0', '\0' },
            ['\u0631'] = new[] { '\uFEAD', '\uFEAE', '\0', '\0' }, ['\u0632'] = new[] { '\uFEAF', '\uFEB0', '\0', '\0' },
            ['\u0633'] = new[] { '\uFEB1', '\uFEB2', '\uFEB3', '\uFEB4' }, ['\u0634'] = new[] { '\uFEB5', '\uFEB6', '\uFEB7', '\uFEB8' },
            ['\u0635'] = new[] { '\uFEB9', '\uFEBA', '\uFEBB', '\uFEBC' }, ['\u0636'] = new[] { '\uFEBD', '\uFEBE', '\uFEBF', '\uFEC0' },
            ['\u0637'] = new[] { '\uFEC1', '\uFEC2', '\uFEC3', '\uFEC4' }, ['\u0638'] = new[] { '\uFEC5', '\uFEC6', '\uFEC7', '\uFEC8' },
            ['\u0639'] = new[] { '\uFEC9', '\uFECA', '\uFECB', '\uFECC' }, ['\u063A'] = new[] { '\uFECD', '\uFECE', '\uFECF', '\uFED0' },
            ['\u0641'] = new[] { '\uFED1', '\uFED2', '\uFED3', '\uFED4' }, ['\u0642'] = new[] { '\uFED5', '\uFED6', '\uFED7', '\uFED8' },
            ['\u0643'] = new[] { '\uFED9', '\uFEDA', '\uFEDB', '\uFEDC' }, ['\u0644'] = new[] { '\uFEDD', '\uFEDE', '\uFEDF', '\uFEE0' },
            ['\u0645'] = new[] { '\uFEE1', '\uFEE2', '\uFEE3', '\uFEE4' }, ['\u0646'] = new[] { '\uFEE5', '\uFEE6', '\uFEE7', '\uFEE8' },
            ['\u0647'] = new[] { '\uFEE9', '\uFEEA', '\uFEEB', '\uFEEC' }, ['\u0648'] = new[] { '\uFEED', '\uFEEE', '\0', '\0' },
            ['\u0649'] = new[] { '\uFEEF', '\uFEF0', '\0', '\0' }, ['\u064A'] = new[] { '\uFEF1', '\uFEF2', '\uFEF3', '\uFEF4' },
            ['\u067E'] = new[] { '\uFB56', '\uFB57', '\uFB58', '\uFB59' }, ['\u0686'] = new[] { '\uFB7A', '\uFB7B', '\uFB7C', '\uFB7D' },
            ['\u06A4'] = new[] { '\uFB6A', '\uFB6B', '\uFB6C', '\uFB6D' }, ['\u06AF'] = new[] { '\uFB92', '\uFB93', '\uFB94', '\uFB95' },
            ['\u06CC'] = new[] { '\uFBFC', '\uFBFD', '\uFBFE', '\uFBFF' },
            ['\u0640'] = new[] { '\u0640', '\u0640', '\u0640', '\u0640' },
        };
        static bool Harakah(char c) => (c >= '\u064B' && c <= '\u065F') || c == '\u0670';
        static bool Dual(char c) => Forms.TryGetValue(c, out var f) && f[2] != '\0';
        static bool Joins(char c) => Forms.ContainsKey(c) && c != '\u0621';

        /// Arabic letters to their joined presentation forms (logical order is kept; marks are dropped).
        public static string Shape(string s)
        {
            if (!HasArabic(s)) return s;
            var src = new StringBuilder(s.Length);
            foreach (char c in s) if (!Harakah(c)) src.Append(c);
            var t = src.ToString(); var o = new StringBuilder(t.Length);
            bool inTag = false;
            for (int i = 0; i < t.Length; i++)
            {
                char c = t[i];
                if (c == '<' && LooksLikeTag(t, i)) inTag = true;
                if (inTag) { o.Append(c); if (c == '>') inTag = false; continue; }
                if (!Forms.TryGetValue(c, out var f)) { o.Append(c); continue; }
                char prev = i > 0 ? t[i - 1] : '\0', next = i + 1 < t.Length ? t[i + 1] : '\0';
                bool pj = Dual(prev), nj = Joins(next) && Dual(c);
                // lam + alef ligatures
                if (c == '\u0644' && (next == '\u0627' || next == '\u0622' || next == '\u0623' || next == '\u0625'))
                {
                    char lig = next == '\u0627' ? '\uFEFB' : next == '\u0622' ? '\uFEF5' : next == '\u0623' ? '\uFEF7' : '\uFEF9';
                    o.Append(pj ? (char)(lig + 1) : lig); i++; continue;
                }
                char form = pj && nj ? f[3] : pj ? f[1] : nj ? f[2] : f[0];
                o.Append(form == '\0' ? f[0] : form);
            }
            return o.ToString();
        }
        static bool LooksLikeTag(string s, int i)
        {
            int e = s.IndexOf('>', i); if (e < 0 || e - i > 40) return false;
            string tag = s.Substring(i + 1, e - i - 1).TrimStart('/');
            return tag.StartsWith("b") || tag.StartsWith("i") || tag.StartsWith("color") || tag.StartsWith("size") || tag.StartsWith("material") || tag.StartsWith("quad");
        }

        // ------------------------------------------------------------------ right-to-left display

        static bool Ltr(char c) => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || (c >= '\u00C0' && c <= '\u024F');
        static char Mirror(char c) { switch (c) { case '(': return ')'; case ')': return '('; case '[': return ']'; case ']': return '['; case '<': return '>'; case '>': return '<'; case '\u00AB': return '\u00BB'; case '\u00BB': return '\u00AB'; default: return c; } }

        struct Tok { public bool tag, ltr; public string s; public int pair; }

        /// One line in display order: runs of Arabic are reversed, English words and numbers keep their order,
        /// and rich-text tags are swapped so they still open before what they style.
        public static string VisualLine(string line)
        {
            if (!HasArabic(line)) return line;
            var toks = new List<Tok>();
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '<' && LooksLikeTag(line, i)) { int e = line.IndexOf('>', i); toks.Add(new Tok { tag = true, s = line.Substring(i, e - i + 1), pair = -1 }); i = e; continue; }
                toks.Add(new Tok { s = c.ToString(), ltr = Ltr(c), pair = -1 });
            }
            // pair the tags
            var stack = new Stack<int>();
            for (int i = 0; i < toks.Count; i++)
            {
                if (!toks[i].tag) continue;
                if (toks[i].s.StartsWith("</")) { if (stack.Count > 0) { int o = stack.Pop(); var a = toks[o]; a.pair = i; toks[o] = a; var b = toks[i]; b.pair = o; toks[i] = b; } }
                else stack.Push(i);
            }
            // neutral characters between two left-to-right ones stay with them ("12.5", "km/h", "Al-Balad")
            for (int i = 0; i < toks.Count; i++)
            {
                if (toks[i].tag || toks[i].ltr) continue;
                char c = toks[i].s[0]; if (char.IsWhiteSpace(c) || IsArabic(c)) continue;
                int p = i - 1; while (p >= 0 && toks[p].tag) p--;
                int n = i + 1; while (n < toks.Count && (toks[n].tag || (!toks[n].ltr && !char.IsWhiteSpace(toks[n].s[0]) && !IsArabic(toks[n].s[0])))) n++;
                if (p >= 0 && n < toks.Count && toks[p].ltr && toks[n].ltr)
                {
                    for (int k = i; k < n; k++) if (!toks[k].tag) { var t = toks[k]; t.ltr = true; toks[k] = t; }
                }
                else if (p >= 0 && toks[p].ltr && (c == '%' || c == '+')) { var t = toks[i]; t.ltr = true; toks[i] = t; }
                else if (n < toks.Count && toks[n].ltr && c == '$') { var t = toks[i]; t.ltr = true; toks[i] = t; }
            }
            // spaces between English words stay inside the English run
            for (int i = 1; i < toks.Count - 1; i++)
            {
                if (toks[i].tag || toks[i].ltr || toks[i].s != " ") continue;
                int p = i - 1; while (p >= 0 && toks[p].tag) p--;
                int n = i + 1; while (n < toks.Count && toks[n].tag) n++;
                if (p >= 0 && n < toks.Count && toks[p].ltr && toks[n].ltr && Latin(toks[p].s[0]) && Latin(toks[n].s[0])) { var t = toks[i]; t.ltr = true; toks[i] = t; }
            }
            var sb = new StringBuilder(line.Length + 8);
            int j = toks.Count - 1;
            while (j >= 0)
            {
                var t = toks[j];
                if (!t.tag && t.ltr)
                {
                    int s = j; while (s - 1 >= 0 && (toks[s - 1].ltr || (toks[s - 1].tag && InnerTag(toks, s - 1, j)))) s--;
                    for (int k = s; k <= j; k++) sb.Append(toks[k].s);
                    j = s - 1; continue;
                }
                if (t.tag) sb.Append(t.pair < 0 ? "" : t.s.StartsWith("</") ? toks[t.pair].s : CloseOf(t.s));
                else sb.Append(Mirror(t.s[0]));
                j--;
            }
            return sb.ToString();
        }
        static bool Latin(char c) => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');
        /// A tag inside an English run whose partner is also inside the run keeps its place.
        static bool InnerTag(List<Tok> toks, int i, int end) => toks[i].pair >= 0 && toks[i].pair > i && toks[i].pair <= end && i - 1 >= 0 && toks[i - 1].ltr;
        static string CloseOf(string open)
        {
            string n = open.Substring(1, open.Length - 2); int eq = n.IndexOf('='); if (eq >= 0) n = n.Substring(0, eq);
            return "</" + n + ">";
        }

        /// The whole text in display order, wrapped to the width of its box when it wraps.
        public static string Visual(string logical, Text t, float width)
        {
            var paras = logical.Split('\n'); var sb = new StringBuilder(logical.Length + 16);
            bool wrap = t.horizontalOverflow == HorizontalWrapMode.Wrap && width > 4 && !t.resizeTextForBestFit;
            for (int p = 0; p < paras.Length; p++)
            {
                if (p > 0) sb.Append('\n');
                if (!wrap || !HasArabic(paras[p])) { sb.Append(VisualLine(paras[p])); continue; }
                var lines = Wrap(paras[p], t, width);
                for (int l = 0; l < lines.Count; l++) { if (l > 0) sb.Append('\n'); sb.Append(VisualLine(lines[l])); }
            }
            return sb.ToString();
        }

        /// Greedy word wrap in logical order, measuring with the text's font (rich-text tags take no room).
        static List<string> Wrap(string para, Text t, float width)
        {
            var res = new List<string>(); var font = t.font; int baseSize = t.fontSize; var style = t.fontStyle;
            if (font == null) { res.Add(para); return res; }
            var line = new StringBuilder(); float lineW = 0; int lastSpace = -1; float wAtSpace = 0;
            var sizes = new Stack<int>(); sizes.Push(baseSize);
            for (int i = 0; i < para.Length; i++)
            {
                char c = para[i];
                if (c == '<' && LooksLikeTag(para, i))
                {
                    int e = para.IndexOf('>', i); string tag = para.Substring(i, e - i + 1); line.Append(tag); i = e;
                    if (tag.StartsWith("<size=")) { int.TryParse(tag.Substring(6, tag.Length - 7), out int sz); sizes.Push(sz > 0 ? sz : baseSize); }
                    else if (tag == "</size>" && sizes.Count > 1) sizes.Pop();
                    continue;
                }
                int size = sizes.Peek();
                font.RequestCharactersInTexture(c.ToString(), size, style);
                float adv = font.GetCharacterInfo(c, out var ci, size, style) ? ci.advance : size * .5f;
                if (c == ' ') { lastSpace = line.Length; wAtSpace = lineW; }
                if (lineW + adv > width && lastSpace > 0 && c != ' ')
                {
                    string head = line.ToString(0, lastSpace), rest = line.ToString(lastSpace + 1, line.Length - lastSpace - 1);
                    // close the tags open at the break and reopen them on the next line
                    var closeSb = new StringBuilder(head); var reopen = new StringBuilder();
                    var openAtBreak = OpenTags(head);
                    for (int k = openAtBreak.Count - 1; k >= 0; k--) closeSb.Append(CloseOf(openAtBreak[k]));
                    foreach (var tg in openAtBreak) reopen.Append(tg);
                    res.Add(closeSb.ToString());
                    line.Clear(); line.Append(reopen).Append(rest); lineW = lineW - wAtSpace - Adv(font, ' ', size, style); lastSpace = -1;
                    if (lineW < 0) lineW = 0;
                }
                line.Append(c); lineW += adv;
            }
            res.Add(line.ToString());
            return res;
        }
        static float Adv(Font f, char c, int size, FontStyle st) { f.RequestCharactersInTexture(c.ToString(), size, st); return f.GetCharacterInfo(c, out var ci, size, st) ? ci.advance : size * .3f; }
        static List<string> OpenTags(string s)
        {
            var open = new List<string>();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] != '<' || !LooksLikeTag(s, i)) continue;
                int e = s.IndexOf('>', i); string tag = s.Substring(i, e - i + 1); i = e;
                if (tag.StartsWith("</")) { if (open.Count > 0) open.RemoveAt(open.Count - 1); } else open.Add(tag);
            }
            return open;
        }
    }
}
