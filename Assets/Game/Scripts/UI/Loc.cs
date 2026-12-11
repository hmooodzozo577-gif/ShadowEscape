using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShadowEscape
{
    [Serializable] sealed class StringRow { public string key, en, ar; }
    [Serializable] sealed class StringTable { public StringRow[] strings; }

    // English (default) and Arabic UI text from strings.json (asset pack draft). Every Arabic string, including the extras below,
    // is an unreviewed draft that needs a native reader. Arabic is shaped by ArabicShaper before it reaches Unity's Text.
    public static class Loc
    {
        public static bool Arabic { get; private set; }
        public static event Action Changed;
        static Dictionary<string, StringRow> rows;
        // Strings the game needs that the pack did not include (ASSUMED wording).
        // (Round 7 strings.json now carries the msg.*, ui.* and victory.escaped keys; these few are still the game's own drafts.)
        static readonly string[][] extras =
        {
            new[] { "controls.label.move", "Move", "حركة" },
            new[] { "controls.label.run", "Walk (hold)", "مشي (مع الضغط)" },
            new[] { "controls.label.jump", "Jump, then Dash", "قفز ثم اندفاع" },
            new[] { "controls.label.attack", "Attack", "هجوم" },
            new[] { "controls.label.interact", "Interact", "تفاعل" },
            new[] { "controls.label.pause", "Pause", "إيقاف" },
            new[] { "level.complete", "Level complete", "اكتملت المرحلة" },
        };

        static void Load()
        {
            if (rows != null) return; rows = new Dictionary<string, StringRow>();
            var t = Resources.Load<TextAsset>("strings");
            if (t != null) foreach (var r in JsonUtility.FromJson<StringTable>(t.text).strings) rows[r.key] = r;
            foreach (var e in extras) rows[e[0]] = new StringRow { key = e[0], en = e[1], ar = e[2] };
            Arabic = PlayerPrefs.GetString("lang", "en") == "ar";
        }
        public static void SetArabic(bool arabic) { Load(); Arabic = arabic; PlayerPrefs.SetString("lang", arabic ? "ar" : "en"); if (Changed != null) Changed(); }
        public static void Init() { Load(); }

        public static string Get(string key, params object[] args)
        {
            Load(); StringRow r; string s;
            if (!rows.TryGetValue(key, out r)) s = key; else s = Arabic ? r.ar : r.en;
            if (args != null && args.Length > 0) s = string.Format(s, args);
            return Arabic ? ArabicShaper.Shape(s) : s;
        }
        // Unshaped text (for tests / titles that are drawn as images).
        public static string Raw(string key) { Load(); StringRow r; return rows.TryGetValue(key, out r) ? (Arabic ? r.ar : r.en) : key; }

        static Font cinzel, naskh, amiri;
        public static Font BodyFont { get { if (Arabic) { if (naskh == null) naskh = Resources.Load<Font>("Fonts/NotoNaskhArabic-Variable"); return naskh; } if (cinzel == null) cinzel = Resources.Load<Font>("Fonts/Cinzel-Variable"); return cinzel; } }
        public static Font TitleFont { get { if (Arabic) { if (amiri == null) amiri = Resources.Load<Font>("Fonts/Amiri-Bold"); return amiri; } return BodyFont; } }
    }
}
