using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShadowEscape
{
    [Serializable] public sealed class ArtEntry { public string n, src; public int fw, fh, frames, cols, rows, px, py; public float fps, parallax, ppu; public bool loop; public int[] border; }
    [Serializable] sealed class ArtIndex { public ArtEntry[] items; }

    // Access to the pack art collected by Tools/build_art.py. Pivots come from each asset's JSON (pixels from the bottom-left of the cell),
    // frames of a sheet are read row-major from the top-left. Sprites are cached for the whole session.
    public static class Art
    {
        static Dictionary<string, ArtEntry> index; static readonly Dictionary<string, Sprite[]> cache = new Dictionary<string, Sprite[]>();

        static void Load()
        {
            if (index != null) return;
            index = new Dictionary<string, ArtEntry>();
            var text = Resources.Load<TextAsset>("Art/art_index");
            if (text == null) { Debug.LogError("Art index missing (run Tools/build_art.py)"); return; }
            foreach (var e in JsonUtility.FromJson<ArtIndex>(text.text).items) index[e.n] = e;
        }
        public static bool Has(string name) { Load(); return index.ContainsKey(name); }
        public static ArtEntry Info(string name) { Load(); ArtEntry e; return index.TryGetValue(name, out e) ? e : null; }

        public static Sprite[] Frames(string name)
        {
            Load(); Sprite[] s;
            if (cache.TryGetValue(name, out s) && s != null && s.Length > 0 && s[0] != null) return s;
            ArtEntry e; if (!index.TryGetValue(name, out e)) { Debug.LogError("Art missing: " + name); return null; }
            var tex = Resources.Load<Texture2D>("Art/" + name);
            if (tex == null) { Debug.LogError("Art texture missing: " + name); return null; }
            int fw = e.fw > 0 ? e.fw : tex.width, fh = e.fh > 0 ? e.fh : tex.height, frames = Mathf.Max(1, e.frames), cols = Mathf.Max(1, e.cols);
            Vector2 pivot = e.fw > 0 ? new Vector2((float)e.px / fw, (float)e.py / fh) : new Vector2(.5f, .5f);
            s = new Sprite[frames];
            for (int i = 0; i < frames; i++)
            {
                int c = i % cols, r = i / cols;
                var border = e.border != null && e.border.Length == 4 ? new Vector4(e.border[0], e.border[1], e.border[2], e.border[3]) : Vector4.zero;
                s[i] = Sprite.Create(tex, new Rect(c * fw, tex.height - (r + 1) * fh, fw, fh), pivot, e.ppu > 0 ? e.ppu : 256f, 0, SpriteMeshType.FullRect, border);
                s[i].name = name + "#" + i;
            }
            cache[name] = s; return s;
        }
        public static Sprite Get(string name, int frame = 0) { var f = Frames(name); return f == null ? null : f[Mathf.Clamp(frame, 0, f.Length - 1)]; }
        // Size in world units of a frame (width, height).
        public static Vector2 Size(string name) { var e = Info(name); if (e == null) return Vector2.one; var s = Get(name); return s == null ? Vector2.one : new Vector2(s.rect.width / s.pixelsPerUnit, s.rect.height / s.pixelsPerUnit); }

        static Material additive;
        public static Material Additive() { if (additive == null) additive = new Material(Resources.Load<Shader>("Shaders/AdditiveSprite")); return additive; }

        public static SpriteRenderer Add(Transform parent, string name, Vector3 position, int order, float scaleX = 1f, float scaleY = 1f, int frame = 0)
        {
            var sprite = Get(name, frame); if (sprite == null) return null;
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = position; go.transform.localScale = new Vector3(scaleX, scaleY, 1f);
            var r = go.AddComponent<SpriteRenderer>(); r.sprite = sprite; r.sortingOrder = order; return r;
        }
    }

    public static class Fx
    {
        // One-shot effect at a world position; facing flips X. Sorting order above the actors.
        public static AnimSprite Spawn(string sheet, Vector3 position, int facing = 1, float scale = 1f, int order = 300, bool additive = false)
        {
            if (!Art.Has(sheet)) return null;
            var go = new GameObject("fx_" + sheet); go.transform.position = position; go.transform.localScale = new Vector3(facing >= 0 ? scale : -scale, scale, 1f);
            var r = go.AddComponent<SpriteRenderer>(); r.sortingOrder = order;
            var a = go.AddComponent<AnimSprite>(); a.Sheet = sheet; a.Loop = false; a.DestroyAtEnd = true; a.Additive = additive; return a;
        }
    }
}

