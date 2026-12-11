using UnityEngine;

namespace ShadowEscape
{
    // Plays a sheet on a SpriteRenderer. Loops or plays once; optional destroy at the end.
    public sealed class AnimSprite : MonoBehaviour
    {
        public string Sheet; public float Fps; public bool Loop = true, DestroyAtEnd, Unscaled, Additive; public float Speed = 1f;
        SpriteRenderer r; Sprite[] frames; float t; public bool Finished { get; private set; }
        public int FrameIndex { get; private set; }
        void Awake() { r = GetComponent<SpriteRenderer>(); if (r == null) r = gameObject.AddComponent<SpriteRenderer>(); }
        void Start() { Init(); }
        void Init() { if (frames != null) return; if (Additive) r.sharedMaterial = Art.Additive(); frames = Art.Frames(Sheet); var e = Art.Info(Sheet); if (Fps <= 0f && e != null) Fps = e.fps; if (frames != null && frames.Length > 0) r.sprite = frames[0]; }
        public void SetSheet(string sheet, bool restart = true) { Sheet = sheet; frames = null; Init(); if (restart) { t = 0; Finished = false; } }
        void Update()
        {
            Init(); if (frames == null || frames.Length == 0 || Finished) return;
            t += (Unscaled ? Time.unscaledDeltaTime : Time.deltaTime) * Speed; int i = Mathf.FloorToInt(t * Mathf.Max(1f, Fps));
            if (i >= frames.Length) { if (Loop) i %= frames.Length; else { i = frames.Length - 1; Finished = true; if (DestroyAtEnd) Destroy(gameObject); } }
            FrameIndex = i; r.sprite = frames[i];
        }
    }
}
