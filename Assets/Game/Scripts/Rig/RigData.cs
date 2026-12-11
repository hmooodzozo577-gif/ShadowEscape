using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShadowEscape.Rig
{
    // Flat, JsonUtility-readable mirror of the asset pack's cut-out rigs (written by Tools/build_rigs.py).
    // Rig space is pixels at 256 PPU, y down, origin at the feet midpoint. Unity space is units, y up.
    [Serializable] public sealed class RigPart { public string n; public float px, py, w, h, axisLen, axisAngle, gx, gy, tx, ty, neckX, neckY, shoX, shoY, capeX, capeY, mx, my, mAngle; }
    [Serializable] public sealed class RigEvent { public float frame; public string name; }
    [Serializable] public sealed class RigKey
    {
        public float f; public int has, swordGround, headVar, sheathed;
        public float hipX, hipY, rootY, lean, head, nfx, nfy, nfp, ffx, ffy, ffp, nau, naf, fau, faf, sword, hurt, alt, p2, tint, trail, glow, dissolve, pull, nock, tell;
    }
    [Serializable] public sealed class RigClip
    {
        public string name; public float fps, frames, gaitStep, speed; public bool loop, smooth; public RigKey[] keys; public RigEvent[] events;
        public float Duration { get { return frames / fps; } }
        public float EventTime(string eventName) { foreach (var e in events) if (e.name == eventName) return e.frame / fps; return -1f; }
    }
    [Serializable] public sealed class RigData
    {
        public string name; public float ppu, ankleToSole, bodyHeight; public bool bow; public string[] drawOrder; public RigPart[] parts; public RigClip[] clips;
        public float sheathMountX, sheathMountY, sheathAngle; public string swapClip; public float swapFrame;
        public RigPart Part(string n) { foreach (var p in parts) if (p.n == n) return p; return null; }
        public RigClip Clip(string n) { foreach (var c in clips) if (c.name == n) return c; return null; }
    }

    public static class RigLibrary
    {
        static readonly Dictionary<string, RigData> cache = new Dictionary<string, RigData>();
        public static RigData Get(string character)
        {
            RigData d;
            if (cache.TryGetValue(character, out d)) return d;
            var text = Resources.Load<TextAsset>("Rigs/" + character + "/data");
            if (text == null) { Debug.LogError("Missing rig data for " + character); return null; }
            d = JsonUtility.FromJson<RigData>(text.text);
            cache[character] = d;
            return d;
        }
    }

    // One resolved pose. Optional fields follow the pack's PREVIEW.html: a field defined on only one neighbouring key is used unblended.
    public struct RigPose
    {
        public float hipX, hipY, rootY, lean, head, nfx, nfy, nfp, ffx, ffy, ffp, nau, naf, fau, faf, swordNum, swordG, hurt, alt, p2, tint, trail, glow, dissolve, pull, nock, tell;
        public int headVar, sheathed;
        static float L(float a, float b, float u) { return a + (b - a) * u; }
        static float Opt(RigKey a, RigKey b, int bit, float x, float y, float u)
        {
            bool ha = ((a.has >> bit) & 1) == 1, hb = ((b.has >> bit) & 1) == 1;
            return ha && hb ? L(x, y, u) : ha ? x : hb ? y : 0f;
        }
        public static RigPose Blend(RigKey a, RigKey b, float u)
        {
            var p = new RigPose();
            p.hipY = L(a.hipY, b.hipY, u);
            p.nfx = L(a.nfx, b.nfx, u); p.nfy = L(a.nfy, b.nfy, u); p.nfp = L(a.nfp, b.nfp, u);
            p.ffx = L(a.ffx, b.ffx, u); p.ffy = L(a.ffy, b.ffy, u); p.ffp = L(a.ffp, b.ffp, u);
            p.nau = L(a.nau, b.nau, u); p.naf = L(a.naf, b.naf, u); p.fau = L(a.fau, b.fau, u); p.faf = L(a.faf, b.faf, u);
            p.rootY = Opt(a, b, 0, a.rootY, b.rootY, u); p.hurt = Opt(a, b, 1, a.hurt, b.hurt, u); p.alt = Opt(a, b, 2, a.alt, b.alt, u); p.p2 = Opt(a, b, 3, a.p2, b.p2, u);
            p.tint = Opt(a, b, 4, a.tint, b.tint, u); p.trail = Opt(a, b, 5, a.trail, b.trail, u); p.glow = Opt(a, b, 6, a.glow, b.glow, u); p.dissolve = Opt(a, b, 7, a.dissolve, b.dissolve, u);
            p.hipX = Opt(a, b, 8, a.hipX, b.hipX, u); p.lean = Opt(a, b, 9, a.lean, b.lean, u); p.head = Opt(a, b, 10, a.head, b.head, u);
            p.pull = Opt(a, b, 11, a.pull, b.pull, u); p.nock = Opt(a, b, 12, a.nock, b.nock, u); p.tell = Opt(a, b, 13, a.tell, b.tell, u);
            bool ga = a.swordGround == 1, gb = b.swordGround == 1;
            p.swordNum = ga ? (gb ? 0f : b.sword) : (gb ? a.sword : L(a.sword, b.sword, u));
            p.swordG = ga && gb ? 1f : ga ? 1f - u : gb ? u : 0f;
            p.headVar = a.headVar; p.sheathed = a.sheathed; // discrete: taken from the key that has started
            return p;
        }
        // Short cross-fade between the last pose of one clip and the first pose of the next.
        public static RigPose Mix(RigPose a, RigPose b, float u)
        {
            var p = new RigPose();
            p.hipX = L(a.hipX, b.hipX, u); p.hipY = L(a.hipY, b.hipY, u); p.rootY = L(a.rootY, b.rootY, u); p.lean = L(a.lean, b.lean, u); p.head = L(a.head, b.head, u);
            p.nfx = L(a.nfx, b.nfx, u); p.nfy = L(a.nfy, b.nfy, u); p.nfp = L(a.nfp, b.nfp, u); p.ffx = L(a.ffx, b.ffx, u); p.ffy = L(a.ffy, b.ffy, u); p.ffp = L(a.ffp, b.ffp, u);
            p.nau = L(a.nau, b.nau, u); p.naf = L(a.naf, b.naf, u); p.fau = L(a.fau, b.fau, u); p.faf = L(a.faf, b.faf, u);
            p.swordNum = L(a.swordNum, b.swordNum, u); p.swordG = L(a.swordG, b.swordG, u);
            p.pull = L(a.pull, b.pull, u); p.tint = L(a.tint, b.tint, u); p.trail = L(a.trail, b.trail, u); p.glow = L(a.glow, b.glow, u);
            p.nock = b.nock; p.tell = b.tell; p.hurt = b.hurt; p.alt = b.alt; p.p2 = b.p2; p.dissolve = b.dissolve; p.headVar = b.headVar; p.sheathed = b.sheathed;
            return p;
        }
        public static RigPose Sample(RigClip c, float frame)
        {
            var ks = c.keys; float n = c.frames;
            float ff = c.loop ? Mathf.Repeat(frame, n) : Mathf.Clamp(frame, 0f, n);
            int i; for (i = 0; i < ks.Length - 1; i++) { if (ff < ks[i + 1].f) break; }
            var k0 = ks[Mathf.Min(i, ks.Length - 1)]; var k1 = ks[Mathf.Min(i + 1, ks.Length - 1)]; float f1 = k1.f;
            if (c.loop && ff >= ks[ks.Length - 1].f) { k0 = ks[ks.Length - 1]; k1 = ks[0]; f1 = n; }
            float u = Mathf.Approximately(f1, k0.f) ? 0f : (ff - k0.f) / (f1 - k0.f);
            u = Mathf.Clamp01(u); if (c.smooth) u = u * u * (3f - 2f * u);
            return Blend(k0, k1, u);
        }
    }
}
