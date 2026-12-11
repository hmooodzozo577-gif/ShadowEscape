using System.Collections.Generic;
using System.Text;

namespace ShadowEscape
{
    // Unity's UI text does not join Arabic letters or reorder right-to-left text. This converts logical Arabic to visual order
    // with presentation forms (isolated/final/initial/medial, lam-alef ligatures). Latin letters, digits and "{0}" results stay left-to-right inside the line.
    // Draft quality: tashkeel is kept in place; no bidi mirroring of brackets.
    public static class ArabicShaper
    {
        // base letter -> isolated, final, initial, medial (0 = form does not exist)
        static readonly Dictionary<char, char[]> forms = new Dictionary<char, char[]>
        {
            {'ء', new[]{'ﺀ','\0','\0','\0'}}, {'آ', new[]{'ﺁ','ﺂ','\0','\0'}}, {'أ', new[]{'ﺃ','ﺄ','\0','\0'}}, {'ؤ', new[]{'ﺅ','ﺆ','\0','\0'}},
            {'إ', new[]{'ﺇ','ﺈ','\0','\0'}}, {'ئ', new[]{'ﺉ','ﺊ','ﺋ','ﺌ'}}, {'ا', new[]{'ﺍ','ﺎ','\0','\0'}}, {'ب', new[]{'ﺏ','ﺐ','ﺑ','ﺒ'}},
            {'ة', new[]{'ﺓ','ﺔ','\0','\0'}}, {'ت', new[]{'ﺕ','ﺖ','ﺗ','ﺘ'}}, {'ث', new[]{'ﺙ','ﺚ','ﺛ','ﺜ'}}, {'ج', new[]{'ﺝ','ﺞ','ﺟ','ﺠ'}},
            {'ح', new[]{'ﺡ','ﺢ','ﺣ','ﺤ'}}, {'خ', new[]{'ﺥ','ﺦ','ﺧ','ﺨ'}}, {'د', new[]{'ﺩ','ﺪ','\0','\0'}}, {'ذ', new[]{'ﺫ','ﺬ','\0','\0'}},
            {'ر', new[]{'ﺭ','ﺮ','\0','\0'}}, {'ز', new[]{'ﺯ','ﺰ','\0','\0'}}, {'س', new[]{'ﺱ','ﺲ','ﺳ','ﺴ'}}, {'ش', new[]{'ﺵ','ﺶ','ﺷ','ﺸ'}},
            {'ص', new[]{'ﺹ','ﺺ','ﺻ','ﺼ'}}, {'ض', new[]{'ﺽ','ﺾ','ﺿ','ﻀ'}}, {'ط', new[]{'ﻁ','ﻂ','ﻃ','ﻄ'}}, {'ظ', new[]{'ﻅ','ﻆ','ﻇ','ﻈ'}},
            {'ع', new[]{'ﻉ','ﻊ','ﻋ','ﻌ'}}, {'غ', new[]{'ﻍ','ﻎ','ﻏ','ﻐ'}}, {'ف', new[]{'ﻑ','ﻒ','ﻓ','ﻔ'}}, {'ق', new[]{'ﻕ','ﻖ','ﻗ','ﻘ'}},
            {'ك', new[]{'ﻙ','ﻚ','ﻛ','ﻜ'}}, {'ل', new[]{'ﻝ','ﻞ','ﻟ','ﻠ'}}, {'م', new[]{'ﻡ','ﻢ','ﻣ','ﻤ'}}, {'ن', new[]{'ﻥ','ﻦ','ﻧ','ﻨ'}},
            {'ه', new[]{'ﻩ','ﻪ','ﻫ','ﻬ'}}, {'و', new[]{'ﻭ','ﻮ','\0','\0'}}, {'ى', new[]{'ﻯ','ﻰ','\0','\0'}}, {'ي', new[]{'ﻱ','ﻲ','ﻳ','ﻴ'}},
        };
        // lam + alef ligatures: alef variant -> isolated, final
        static readonly Dictionary<char, char[]> lamAlef = new Dictionary<char, char[]>
        {
            {'آ', new[]{'ﻵ','ﻶ'}}, {'أ', new[]{'ﻷ','ﻸ'}}, {'إ', new[]{'ﻹ','ﻺ'}}, {'ا', new[]{'ﻻ','ﻼ'}},
        };

        public static bool HasArabic(string s) { foreach (char c in s) if (c >= '؀' && c <= 'ۿ') return true; return false; }
        static bool IsLetter(char c) { return forms.ContainsKey(c); }
        static bool IsMark(char c) { return c >= 'ً' && c <= 'ْ'; }
        static bool JoinsNext(char c) { char[] f; return forms.TryGetValue(c, out f) && f[2] != '\0'; }
        static bool JoinsPrev(char c) { char[] f; return forms.TryGetValue(c, out f) && f[1] != '\0'; }

        public static string Shape(string logical)
        {
            if (string.IsNullOrEmpty(logical) || !HasArabic(logical)) return logical;
            // 1) contextual forms (logical order)
            var shaped = new List<char>(logical.Length);
            for (int i = 0; i < logical.Length; i++)
            {
                char c = logical[i];
                if (!IsLetter(c)) { shaped.Add(c); continue; }
                int p = i - 1; while (p >= 0 && IsMark(logical[p])) p--;
                bool prevJoins = p >= 0 && JoinsNext(logical[p]) && JoinsPrevOf(c);
                if (c == 'ل' && i + 1 < logical.Length && lamAlef.ContainsKey(logical[i + 1]))
                { shaped.Add(lamAlef[logical[i + 1]][prevJoins ? 1 : 0]); i++; continue; }
                int n = i + 1; while (n < logical.Length && IsMark(logical[n])) n++;
                bool nextJoins = n < logical.Length && IsLetter(logical[n]) && JoinsPrev(logical[n]) && JoinsNext(c);
                var f = forms[c]; char form;
                if (prevJoins && nextJoins) form = f[3] != '\0' ? f[3] : f[1];
                else if (prevJoins) form = f[1] != '\0' ? f[1] : f[0];
                else if (nextJoins) form = f[2] != '\0' ? f[2] : f[0];
                else form = f[0];
                shaped.Add(form);
            }
            // 2) visual order: split into Arabic runs (reversed) and LTR runs (kept), then reverse the run order
            // The line is a right-to-left paragraph: neutrals (spaces, ':') stay in the RTL flow; only Latin/digit sequences keep their own left-to-right order.
            var tokens = new List<string>(); int i2 = 0;
            while (i2 < shaped.Count)
            {
                if (IsLtr(shaped[i2]))
                {
                    int end = i2; int j = i2;
                    while (j < shaped.Count) { if (IsLtr(shaped[j])) { end = j; j++; } else if (IsNeutral(shaped[j])) { j++; } else break; }
                    var sbr = new StringBuilder(); for (int k = i2; k <= end; k++) sbr.Append(shaped[k]); tokens.Add(sbr.ToString()); i2 = end + 1;
                }
                else { tokens.Add(shaped[i2].ToString()); i2++; }
            }
            var sb = new StringBuilder();
            for (int i = tokens.Count - 1; i >= 0; i--) sb.Append(tokens[i]);
            return sb.ToString();
        }
        static bool JoinsPrevOf(char c) { return JoinsPrev(c); }
        static bool IsLtr(char c) { return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '%'; }
        static bool IsArabicChar(char c) { return (c >= '؀' && c <= 'ۿ') || (c >= 'ﭐ' && c <= '﻿'); }
        static bool IsNeutral(char c) { return !IsLtr(c) && !IsArabicChar(c); }
    }
}
