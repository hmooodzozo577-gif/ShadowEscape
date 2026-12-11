using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShadowEscape.Rig
{
    // Draws one cut-out actor from its rig data. It is the ONLY presentation owner of that actor: gameplay code
    // never touches the part sprites. The driver says which clip to show (Play/Gait) every frame; this class solves
    // the pose (a line-for-line port of solve() in the pack's PREVIEW.html) and places the parts.
    public sealed class RigView : MonoBehaviour
    {
        public string Character = "Wanderer";
        public int SortingBase = 100;
        public float ArmScale = 1f;
        public int Facing = 1;
        public bool Phase2;
        public event Action<string> ClipEvent;

        public string CurrentClip { get; private set; }
        public float CurrentFrame { get; private set; } public float RequestedTime { get { return reqTime; } }
        public RigPose Pose { get { return lastPose; } }
        public RigData Data { get { if (data == null) data = RigLibrary.Get(Character); return data; } }

        sealed class Slot { public string part; public bool far; public SpriteRenderer r, glow; }

        const int Strips = 6;
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        static Material additive;

        RigData data; float ppu;
        readonly Dictionary<string, Slot> slots = new Dictionary<string, Slot>();
        readonly List<Slot> ordered = new List<Slot>();
        SpriteRenderer scabbard;
        SpriteRenderer[] cape = new SpriteRenderer[Strips]; Transform capeRoot; float capeHeight; int capeOrder;
        LineRenderer bowString, arrowShaft, arrowHead;
        // request from the driver
        string reqClip = "idle"; float reqTime; bool reqGait; float reqSpeed; float reqBlend = .06f;
        // playback state
        string lastClip = ""; RigPose lastPose, fromPose; bool posed; float blendT = 1f, blendDur = .06f, gaitFrame, prevFrame = -1f;
        float flashUntil; float clock;

        // ---------------- driver API
        public void Play(string clip, float time, float blend = .06f) { reqClip = clip; reqTime = time; reqGait = false; reqBlend = blend; }
        public void Gait(string clip, float speed, float blend = .06f, float startFrame = -1f) { if (clip != reqClip || !reqGait) reqStartFrame = startFrame; reqClip = clip; reqGait = true; reqSpeed = Mathf.Abs(speed); reqBlend = blend; }
        float reqStartFrame = -1f;   // when a gait clip starts from a transition (run_start hands over to run frame 6)
        public void Flash(float seconds = .18f) { flashUntil = Time.time + seconds; }
        public bool HasClip(string clip) { return Data != null && Data.Clip(clip) != null; }
        public float ClipDuration(string clip) { var c = Data != null ? Data.Clip(clip) : null; return c != null ? c.Duration : 0f; }

        // ---------------- assets
        Sprite SpriteOf(string part)
        {
            string key = Character + "/" + part; Sprite s;
            if (sprites.TryGetValue(key, out s) && s != null) return s;
            var p = data.Part(part); if (p == null) return null;
            var tex = TextureOf(part); if (tex == null) return null;
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(p.px / tex.width, 1f - p.py / tex.height), ppu, 0, SpriteMeshType.FullRect);
            s.name = key; sprites[key] = s; return s;
        }
        Texture2D TextureOf(string part)
        {
            string key = Character + "/" + part; Texture2D t;
            if (textures.TryGetValue(key, out t) && t != null) return t;
            t = Resources.Load<Texture2D>("Rigs/" + Character + "/parts/" + part);
            if (t == null) Debug.LogError("RigView: missing texture " + key);
            textures[key] = t; return t;
        }
        bool Has(string part) { return data.Part(part) != null; }

        static Material Additive()
        {
            if (additive == null) { var sh = Resources.Load<Shader>("Shaders/AdditiveSprite"); if (sh == null) sh = Shader.Find("Sprites/Default"); additive = new Material(sh); }
            return additive;
        }

        // ---------------- construction
        // Start, not Awake: Awake runs inside AddComponent, before the spawner sets Character, so every enemy used to load the Wanderer's rig.
        void Start()
        {
            data = RigLibrary.Get(Character);
            if (data == null) { enabled = false; return; }
            ppu = data.ppu;
            int order = 0;
            foreach (var entry in data.drawOrder)
            {
                order += 2;
                if (entry == "cape") { capeOrder = SortingBase + order; BuildCape(); continue; }
                var bits = entry.Split(':'); string part = bits[0]; bool far = bits.Length > 1 && bits[1] == "far";
                if (!Has(part)) continue;
                var go = new GameObject(entry); go.transform.SetParent(transform, false);
                var slot = new Slot { part = part, far = far, r = go.AddComponent<SpriteRenderer>() };
                slot.r.sortingOrder = SortingBase + order; slot.r.sprite = SpriteOf(part);
                slots[entry] = slot; ordered.Add(slot);
            }
            if (Has("sword_sheathed"))
            {
                var go = new GameObject("Scabbard"); go.transform.SetParent(transform, false);
                scabbard = go.AddComponent<SpriteRenderer>(); scabbard.sprite = SpriteOf("sword_sheathed"); scabbard.sortingOrder = capeOrder + 1; scabbard.enabled = false;
            }
            if (ArmScale != 1f) foreach (var k in new[] { "upper_arm:far", "forearm:far", "upper_arm:near", "forearm:near" }) { Slot s; if (slots.TryGetValue(k, out s)) s.r.transform.localScale = Vector3.one * ArmScale; }
            if (data.bow) { bowString = Line("Bow string", new Color(.93f, .9f, .82f, .95f), .018f); arrowShaft = Line("Nocked arrow", new Color(.54f, .42f, .32f), .03f); arrowHead = Line("Arrow head", new Color(.72f, .78f, .8f), .06f); arrowHead.endWidth = 0; }
        }
        LineRenderer Line(string name, Color color, float width)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>(); line.useWorldSpace = false; line.sortingOrder = SortingBase + 80;
            line.sharedMaterial = new Material(Shader.Find("Sprites/Default")); line.startColor = line.endColor = color;
            line.startWidth = line.endWidth = width; line.numCapVertices = 2; line.enabled = false; return line;
        }
        void BuildCape()
        {
            var part = data.Part("cape"); var tex = TextureOf("cape"); if (part == null || tex == null) return;
            var go = new GameObject("Cape"); go.transform.SetParent(transform, false); capeRoot = go.transform; capeHeight = tex.height;
            for (int i = 0; i < Strips; i++)
            {
                int top = Mathf.RoundToInt(i * capeHeight / Strips), bottom = Mathf.Min(tex.height, Mathf.RoundToInt((i + 1) * capeHeight / Strips) + 1);
                string key = Character + "/cape" + i; Sprite sp;
                if (!sprites.TryGetValue(key, out sp) || sp == null)
                {
                    sp = Sprite.Create(tex, new Rect(0, tex.height - bottom, tex.width, bottom - top), new Vector2(0, 1), ppu, 0, SpriteMeshType.FullRect); sp.name = key; sprites[key] = sp;
                }
                var child = new GameObject("Cape strip " + i); child.transform.SetParent(capeRoot, false);
                var r = child.AddComponent<SpriteRenderer>(); r.sprite = sp; r.sortingOrder = capeOrder; cape[i] = r;
            }
        }

        // ---------------- math helpers (pack space: pixels, y down; angle a gives direction (sin a, cos a))
        static Vector2 Dir(float a) { return new Vector2(Mathf.Sin(a * Mathf.Deg2Rad), Mathf.Cos(a * Mathf.Deg2Rad)); }
        static float AOf(Vector2 v) { return Mathf.Atan2(v.x, v.y) * Mathf.Rad2Deg; }
        static Vector2 Rot(Vector2 v, float deg) { float c = Mathf.Cos(deg * Mathf.Deg2Rad), s = Mathf.Sin(deg * Mathf.Deg2Rad); return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c); }
        void Put(Transform t, Vector2 pos, float rot) { t.localPosition = new Vector3(pos.x / ppu, -pos.y / ppu, 0); t.localRotation = Quaternion.Euler(0, 0, -rot); }
        Vector3 Local(Vector2 px) { return new Vector3(px.x / ppu, -px.y / ppu, 0); }

        // ---------------- per frame
        void LateUpdate()
        {
            if (data == null) return;
            clock = Time.deltaTime;
            transform.localScale = new Vector3(Facing >= 0 ? 1 : -1, 1, 1);
            var clip = data.Clip(reqClip) ?? data.Clip("idle"); if (clip == null) return;
            if (reqClip != lastClip)
            {
                var previous = data.Clip(lastClip);
                if (posed) { fromPose = lastPose; blendT = 0; blendDur = reqBlend; }
                if (reqGait && reqStartFrame >= 0f) gaitFrame = reqStartFrame; else if (reqGait && previous != null && previous.gaitStep > 0) gaitFrame = gaitFrame / previous.frames * clip.frames; else if (reqGait) gaitFrame = 0;
                prevFrame = -1f; lastClip = reqClip; CurrentClip = reqClip;
            }
            float frame;
            if (reqGait && clip.gaitStep > 0) { gaitFrame += reqSpeed * clock / clip.gaitStep; frame = gaitFrame; }
            else frame = reqTime * clip.fps;
            CurrentFrame = frame;
            FireEvents(clip, frame);
            var pose = RigPose.Sample(clip, frame);
            if (blendT < 1f && blendDur > 0f) { blendT = Mathf.Min(1f, blendT + clock / blendDur); pose = RigPose.Mix(fromPose, pose, Mathf.SmoothStep(0, 1, blendT)); }
            lastPose = pose; posed = true;
            Apply(pose);
        }
        void FireEvents(RigClip clip, float frame)
        {
            if (ClipEvent == null || clip.events == null) { prevFrame = frame; return; }
            float a = prevFrame, b = frame;
            if (clip.loop && a >= 0 && b < a) { foreach (var e in clip.events) if (e.frame > a || e.frame <= Mathf.Repeat(b, clip.frames)) ClipEvent(e.name); }
            else
            {
                if (clip.loop) { b = Mathf.Repeat(b, clip.frames); if (a >= 0 && b < a) a = -1f; }
                foreach (var e in clip.events) if (e.frame > a && e.frame <= b) ClipEvent(e.name);
            }
            prevFrame = frame;
        }

        string SpriteName(Slot s)
        {
            string part = s.part;
            if (Phase2 && Has(part + "_p2")) return part + "_p2";
            if (s.far && Has(part + "_far")) return part + "_far";
            return part;
        }

        void Apply(RigPose pose)
        {
            var tor = data.Part("torso"); var thigh = data.Part("thigh"); var shin = data.Part("shin"); var upper = data.Part("upper_arm"); var fore = data.Part("forearm"); var fist = data.Part("fist"); var sw = data.Part("sword");
            float rootY = pose.rootY * ppu; var H = new Vector2(pose.hipX * ppu, -pose.hipY * ppu - rootY); float lean = pose.lean;
            var pivot = new Vector2(tor.px, tor.py);
            var neck = H + Rot(new Vector2(tor.neckX, tor.neckY) - pivot, lean);
            var sho = H + Rot(new Vector2(tor.shoX, tor.shoY) - pivot, lean);
            var capeMount = H + Rot(new Vector2(tor.capeX, tor.capeY) - pivot, lean);
            float pulse = Phase2 ? .55f + .45f * Mathf.Sin(Time.time * Mathf.PI * 3f) : 0f;
            float flash = Time.time < flashUntil ? 1f : 0f;
            float hurtTint = Mathf.Max(flash * .6f, Mathf.Clamp01(pose.tint) * .6f);

            // sprites and colours
            foreach (var s in ordered)
            {
                string name = SpriteName(s);
                var sp = SpriteOf(name); if (sp != null && s.r.sprite != sp) s.r.sprite = sp;
                bool farTint = s.far && !name.EndsWith("_far");
                float shade = farTint ? .62f : 1f;
                float alpha = 1f - Mathf.Clamp01(pose.dissolve);
                s.r.color = new Color(shade, shade * (1f - hurtTint), shade * (1f - hurtTint), alpha);
                if (Phase2 && Has(s.part + "_glow")) { EnsureGlow(s); s.glow.enabled = true; s.glow.color = new Color(1, 1, 1, pulse * alpha * (s.far ? .6f : 1f)); }
                else if (s.glow != null) s.glow.enabled = false;
            }
            // legs
            float L1 = thigh.axisLen, L2 = shin.axisLen, off = data.ankleToSole * ppu;
            Leg(slots["thigh:far"], slots["shin:far"], slots["boot:far"], pose.ffx, pose.ffy, pose.ffp, H, rootY, L1, L2, off, thigh, shin);
            Leg(slots["thigh:near"], slots["shin:near"], slots["boot:near"], pose.nfx, pose.nfy, pose.nfp, H, rootY, L1, L2, off, thigh, shin);
            // torso, scarf, head
            Put(slots["torso"].r.transform, H, lean);
            Slot scarf; if (slots.TryGetValue("scarf", out scarf)) Put(scarf.r.transform, neck, lean);
            var headSlot = slots["head"];
            string headName = "head";
            if (pose.headVar == 1 && Has("head_hurt")) headName = "head_hurt"; else if (pose.headVar == 2 && Has("head_death")) headName = "head_death";
            else if (Phase2 && Has("head_alt_p2")) headName = "head_alt_p2";
            else if ((pose.hurt >= .5f || pose.alt >= .5f) && Has("head_alt")) headName = "head_alt";
            { var sp = SpriteOf(headName); if (sp != null) headSlot.r.sprite = sp; }
            Put(headSlot.r.transform, neck, lean + pose.head);
            // the quiver hangs from its mount on the torso (pixels from the torso part's top-left) and turns with the torso (Round 7 rig data)
            Slot quiver; if (slots.TryGetValue("quiver", out quiver)) { var qp = data.Part("quiver"); Put(quiver.r.transform, H + Rot(new Vector2(qp.mx, qp.my) - pivot, lean), lean + qp.mAngle); }
            // arms and weapon
            bool sheathed = pose.sheathed == 1 && scabbard != null;
            Vector2 bowGrip = Vector2.zero, bowTv = Vector2.zero;
            Arm(slots["upper_arm:near"], slots["forearm:near"], slots["fist:near"], pose.nau, pose.naf, false, sho, upper, fore, fist, sw, pose, sheathed, ref bowGrip, ref bowTv);
            float farUpper = pose.fau, farFore = pose.faf; bool pulling = data.bow && pose.pull >= 0f; Vector2 pullPoint = Vector2.zero;
            if (pulling)
            {
                pullPoint = new Vector2(bowGrip.x - pose.pull * ppu, bowGrip.y); float gripOffset = fist.gx - fist.px; var T = new Vector2(pullPoint.x - gripOffset, pullPoint.y);
                float l1 = upper.axisLen * ArmScale, l2 = fore.axisLen * ArmScale; float dx = T.x - sho.x, dy = T.y - sho.y, d = Mathf.Max(1f, Mathf.Sqrt(dx * dx + dy * dy)), dd = Mathf.Min(d, l1 + l2 - 1f);
                float baseAngle = Mathf.Atan2(dy, dx), an = Mathf.Acos(Mathf.Clamp((l1 * l1 + dd * dd - l2 * l2) / (2f * l1 * dd), -1f, 1f));
                var e1 = sho + new Vector2(Mathf.Cos(baseAngle + an), Mathf.Sin(baseAngle + an)) * l1; var e2 = sho + new Vector2(Mathf.Cos(baseAngle - an), Mathf.Sin(baseAngle - an)) * l1;
                var elbow = e1.y < e2.y ? e1 : e2; var reach = sho + new Vector2(dx, dy) * (dd / d);
                farUpper = AOf(elbow - sho); farFore = AOf(reach - elbow);
            }
            Arm(slots["upper_arm:far"], slots["forearm:far"], slots["fist:far"], farUpper, farFore, true, sho, upper, fore, fist, sw, pose, false, ref bowGrip, ref bowTv);
            // sheathed sword on the back
            if (scabbard != null)
            {
                scabbard.enabled = sheathed;
                if (sheathed)
                {
                    var mount = H + Rot(new Vector2(data.sheathMountX, data.sheathMountY) - pivot, lean);
                    Put(scabbard.transform, mount, 90f - data.sheathAngle);
                    scabbard.color = Color.white;
                }
            }
            if (bowString != null) DrawBow(pose, bowGrip, bowTv, pulling, pullPoint);
            if (capeRoot != null)
            {
                var cp = data.Part("cape"); Put(capeRoot, capeMount, lean);
                float drag = Mathf.Abs(Mathf.Clamp(reqSpeed, 0, 6f)) * 7f; float amp = 7f; float time = Time.time;
                for (int i = 0; i < Strips; i++)
                {
                    float q = i / (float)(Strips - 1);
                    float dx = amp * Mathf.Sin(time * 3.2f - i * .9f) * Mathf.Pow(q, 1.3f) * (i > 0 ? 1 : 0) - drag * Mathf.Pow(q, 1.2f) * 3f;
                    float top = Mathf.Round(i * capeHeight / Strips);
                    cape[i].transform.localPosition = new Vector3((dx - cp.px) / ppu, -(top - cp.py) / ppu, 0);
                    float shade = 1f; cape[i].color = new Color(shade, shade * (1f - hurtTint), shade * (1f - hurtTint), 1f - Mathf.Clamp01(pose.dissolve));
                }
            }
        }

        void EnsureGlow(Slot s)
        {
            if (s.glow != null) { var gs = SpriteOf(s.part + "_glow"); if (gs != null) s.glow.sprite = gs; return; }
            var go = new GameObject("glow"); go.transform.SetParent(s.r.transform, false);
            s.glow = go.AddComponent<SpriteRenderer>(); s.glow.sharedMaterial = Additive(); s.glow.sortingOrder = s.r.sortingOrder + 1; s.glow.sprite = SpriteOf(s.part + "_glow");
        }

        void Leg(Slot t, Slot s, Slot b, float fx, float fy, float fp, Vector2 H, float rootY, float L1, float L2, float off, RigPart thigh, RigPart shin)
        {
            var A = new Vector2(fx * ppu, -(fy * ppu + off) - rootY); var delta = A - H; float d = Mathf.Max(1f, delta.magnitude); var T = A;
            if (d > L1 + L2 - 1f) { T = H + delta * ((L1 + L2 - 1f) / d); d = L1 + L2 - 1f; }
            float baseAngle = Mathf.Atan2(T.y - H.y, T.x - H.x); float an = Mathf.Acos(Mathf.Clamp((L1 * L1 + d * d - L2 * L2) / (2f * L1 * d), -1f, 1f));
            var k1 = H + new Vector2(Mathf.Cos(baseAngle + an), Mathf.Sin(baseAngle + an)) * L1; var k2 = H + new Vector2(Mathf.Cos(baseAngle - an), Mathf.Sin(baseAngle - an)) * L1;
            var knee = k1.x > k2.x ? k1 : k2; float a1 = AOf(knee - H), a2 = AOf(T - knee);
            Put(t.r.transform, H, (90f - a1) - thigh.axisAngle); Put(s.r.transform, knee, (90f - a2) - shin.axisAngle); Put(b.r.transform, T, fp);
        }

        void Arm(Slot u, Slot f, Slot h, float au, float af, bool isFar, Vector2 sho, RigPart upper, RigPart fore, RigPart fist, RigPart sw, RigPose pose, bool sheathed, ref Vector2 bowGrip, ref Vector2 bowTv)
        {
            var el = sho + Dir(au) * upper.axisLen * ArmScale; var wr = el + Dir(af) * fore.axisLen * ArmScale;
            Put(u.r.transform, sho, (90f - au) - upper.axisAngle); Put(f.r.transform, el, (90f - af) - fore.axisAngle);
            float fr = 90f - af; var grip = wr + Rot(new Vector2(fist.gx - fist.px, fist.gy - fist.py), fr);
            if (!isFar)
            {
                Slot swordSlot; slots.TryGetValue("sword", out swordSlot);
                float sl = sw.tx - sw.px; float sa = pose.swordNum;
                if (pose.swordG > 0f) { float gy = Mathf.Clamp((-grip.y - 4f) / sl, -.999f, .999f); float ga = Mathf.Acos(gy) * Mathf.Rad2Deg; sa = Mathf.Lerp(pose.swordNum, ga, pose.swordG); }
                if (swordSlot != null) { swordSlot.r.enabled = !sheathed; Put(swordSlot.r.transform, grip, 90f - sa); }
                bowGrip = grip; bowTv = new Vector2(Mathf.Sin(sa * Mathf.Deg2Rad) * sl, Mathf.Cos(sa * Mathf.Deg2Rad) * sl);
            }
            Put(h.r.transform, wr, fr);
        }

        void DrawBow(RigPose pose, Vector2 bowGrip, Vector2 bowTv, bool pulling, Vector2 pullPoint)
        {
            var a = bowGrip - bowTv; var b = bowGrip + bowTv; bowString.enabled = true;
            Color stringColor = pose.tell > .5f ? new Color(.894f, .722f, .396f) : new Color(.93f, .9f, .82f, .95f); bowString.startColor = bowString.endColor = stringColor;
            if (pulling) { bowString.positionCount = 3; bowString.SetPosition(0, Local(a)); bowString.SetPosition(1, Local(pullPoint)); bowString.SetPosition(2, Local(b)); }
            else { bowString.positionCount = 2; bowString.SetPosition(0, Local(a)); bowString.SetPosition(1, Local(b)); }
            bool nocked = pulling && pose.nock > .5f; arrowShaft.enabled = arrowHead.enabled = nocked;
            if (nocked)
            {
                float length = (bowGrip.x - pullPoint.x) + .16f * ppu; var tail = pullPoint; var tip = pullPoint + new Vector2(length, 0);
                arrowShaft.positionCount = 2; arrowShaft.SetPosition(0, Local(tail)); arrowShaft.SetPosition(1, Local(tip));
                arrowHead.positionCount = 2; arrowHead.SetPosition(0, Local(tip - new Vector2(5, 0))); arrowHead.SetPosition(1, Local(tip + new Vector2(8, 0)));
                arrowHead.startColor = arrowHead.endColor = pose.tell > .5f ? new Color(.647f, .545f, .886f) : new Color(.72f, .78f, .8f);
            }
        }
    }
}
