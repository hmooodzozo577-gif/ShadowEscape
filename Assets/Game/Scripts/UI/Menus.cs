using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ShadowEscape
{
    // Every menu screen, built once from code with the pack's panels, buttons, logos and stills. Screens are shown one at a time.
    public sealed class Menus : MonoBehaviour
    {
        public Action OnNew, OnContinue, OnQuit, OnResume, OnRetry, OnToMenu, OnAgain;
        public Func<bool> HasSave;
        Canvas canvas; GameObject current; Action backAction;
        GameObject main, settings, controls, pause, defeat, victory, story, loading, complete; Image storyImage, loadingCard, loadingFill; Text storyHint;
        readonly System.Collections.Generic.List<Image> torchGlow = new System.Collections.Generic.List<Image>();

        public static Menus Create() { var go = new GameObject("Menus"); DontDestroyOnLoad(go); var m = go.AddComponent<Menus>(); m.Build(); return m; }

        GameObject Screen(string name) { var g = new GameObject(name, typeof(RectTransform)); g.transform.SetParent(canvas.transform, false); var r = (RectTransform)g.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; g.SetActive(false); return g; }
        static readonly Vector2 C = new Vector2(.5f, .5f);

        void Build()
        {
            canvas = UiKit.Canvas("Menu canvas", 30); canvas.transform.SetParent(transform, false);
            BuildMain(); BuildSettings(); BuildControls(); BuildPause(); BuildDefeat(); BuildVictory(); BuildStory(); BuildLoading();
        }

        // ------------------------------------------------------------ main menu
        void BuildMain()
        {
            main = Screen("Main menu");
            UiKit.Full(main.transform, "bg", Art.Get("menu_bg_composite_1920x1080"));
            // torches on the dark masonry (placement from menu_torch_placement.json; ASSUMED by the asset pack)
            foreach (var p in new[] { new Vector2(250, 640), new Vector2(560, 640) })
            {
                var pos = new Vector2(p.x - 960f, 540f - p.y);
                var glow = UiKit.Img(main.transform, "glow", null, C, pos + new Vector2(0, 95), new Vector2(384, 384), new Color(1, 1, 1, .8f)); var ga = glow.gameObject.AddComponent<UiAnim>(); ga.Sheet = "menu_torch_glow"; glow.material = Additive();
                UiKit.Img(main.transform, "bracket", Art.Get("menu_torch_bracket"), C, pos + new Vector2(0, -68), new Vector2(128, 256));
                var fl = UiKit.Img(main.transform, "flame", null, C, pos + new Vector2(0, 30), new Vector2(256 * .62f, 384 * .62f)); var fa = fl.gameObject.AddComponent<UiAnim>(); fa.Sheet = "menu_torch_flame";
            }
            var logo = UiKit.Img(main.transform, "logo", Art.Get("title_en_stacked"), C, new Vector2(0, 300), new Vector2(720, 330)); logo.preserveAspect = true; logo.gameObject.AddComponent<LogoSwap>().Image = logo;
            var tint = UiKit.Img(main.transform, "tint", null, C, new Vector2(0, -120), new Vector2(520, 520), new Color(0, 0, 0, .28f));
            float y = 0f;
            UiKit.Button(main.transform, () => Loc.Get("menu.continue"), C, new Vector2(0, 70 + y), new Vector2(440, 84), () => { if (OnContinue != null) OnContinue(); }).gameObject.AddComponent<ContinueGate>().Has = () => HasSave != null && HasSave();
            UiKit.Button(main.transform, () => Loc.Get("menu.new"), C, new Vector2(0, -30), new Vector2(440, 84), () => { if (OnNew != null) OnNew(); });
            UiKit.Button(main.transform, () => Loc.Get("menu.settings"), C, new Vector2(0, -130), new Vector2(440, 84), () => ShowSettings(ShowMain));
            UiKit.Button(main.transform, () => Loc.Get("pause.controls"), C, new Vector2(0, -230), new Vector2(440, 84), () => ShowControls(ShowMain));
            UiKit.Button(main.transform, () => Loc.Get("menu.quit"), C, new Vector2(0, -330), new Vector2(440, 84), () => { if (OnQuit != null) OnQuit(); });
        }
        static Material additive; static Material Additive() { if (additive == null) additive = new Material(Resources.Load<Shader>("Shaders/AdditiveSprite")); return additive; }

        // ------------------------------------------------------------ settings / controls
        void BuildSettings()
        {
            settings = Screen("Settings"); Dim(settings); UiKit.Panel(settings.transform, Vector2.zero, new Vector2(900, 820));
            UiKit.Label(settings.transform, "settings.title", C, new Vector2(0, 330), new Vector2(800, 90), 58, TextAnchor.MiddleCenter, null, true);
            UiKit.Button(settings.transform, () => Loc.Get("settings.language"), C, new Vector2(0, 220), new Vector2(700, 84), () => { Loc.SetArabic(!Loc.Arabic); });
            UiKit.Button(settings.transform, () => Loc.Get("settings.master", Mathf.RoundToInt(Audio.MasterVolume * 100)), C, new Vector2(0, 120), new Vector2(700, 84), () => { Audio.SetVolumes(Step(Audio.MasterVolume), Audio.MusicVolume, Audio.SfxVolume); });
            UiKit.Button(settings.transform, () => Loc.Get("settings.music", Mathf.RoundToInt(Audio.MusicVolume * 100)), C, new Vector2(0, 20), new Vector2(700, 84), () => { Audio.SetVolumes(Audio.MasterVolume, Step(Audio.MusicVolume), Audio.SfxVolume); });
            UiKit.Button(settings.transform, () => Loc.Get("settings.effects", Mathf.RoundToInt(Audio.SfxVolume * 100)), C, new Vector2(0, -80), new Vector2(700, 84), () => { Audio.SetVolumes(Audio.MasterVolume, Audio.MusicVolume, Step(Audio.SfxVolume)); });
            UiKit.Button(settings.transform, () => Loc.Get(MutedNow ? "settings.mute.on" : "settings.mute"), C, new Vector2(0, -180), new Vector2(700, 84), () => { MutedNow = !MutedNow; Audio.SetMuted(MutedNow); });
            UiKit.Button(settings.transform, () => Loc.Get("ui.back"), C, new Vector2(0, -300), new Vector2(420, 84), () => { if (backAction != null) backAction(); });
        }
        bool MutedNow;
        static float Step(float v) { v += .1f; return v > 1.01f ? 0f : Mathf.Round(v * 10f) / 10f; }
        void BuildControls()
        {
            controls = Screen("Controls"); Dim(controls); UiKit.Panel(controls.transform, Vector2.zero, new Vector2(900, 820));
            UiKit.Label(controls.transform, "controls.title", C, new Vector2(0, 330), new Vector2(800, 90), 58, TextAnchor.MiddleCenter, null, true);
            // key caps (Round 7) on one side, the action on the other; mirrored for Arabic
            var rows = new[] { new[] { "key_a", "key_d", "key_left", "key_right" }, new[] { "key_shift" }, new[] { "key_space", "key_w", "key_up" }, new[] { "key_f" }, new[] { "key_e", "key_enter" }, new[] { "key_esc" } };
            string[] labels = { "controls.label.move", "controls.label.run", "controls.label.jump", "controls.label.attack", "controls.label.interact", "controls.label.pause" };
            for (int i = 0; i < rows.Length; i++)
            {
                float y = 225 - i * 80;
                for (int k = 0; k < rows[i].Length; k++) { var cap = UiKit.Img(controls.transform, "cap", Art.Get(rows[i][k]), C, new Vector2(-300 + k * 74, y), new Vector2(72, 72)); capImages.Add(new KeyValuePair<Image, float>(cap, -300 + k * 74)); }
                var lab = UiKit.Label(controls.transform, labels[i], C, new Vector2(190, y), new Vector2(420, 70), 38, TextAnchor.MiddleLeft); labelTexts.Add(lab);
            }
            MirrorControls(); Loc.Changed += MirrorControls;
            UiKit.Button(controls.transform, () => Loc.Get("ui.back"), C, new Vector2(0, -300), new Vector2(420, 84), () => { if (backAction != null) backAction(); });
        }
        readonly List<KeyValuePair<Image, float>> capImages = new List<KeyValuePair<Image, float>>(); readonly List<Text> labelTexts = new List<Text>();
        void MirrorControls()
        {
            float s = Loc.Arabic ? -1f : 1f;
            foreach (var kv in capImages) { var rt = (RectTransform)kv.Key.transform; rt.anchoredPosition = new Vector2(kv.Value * s, rt.anchoredPosition.y); }
            foreach (var t in labelTexts) { var rt = (RectTransform)t.transform; rt.anchoredPosition = new Vector2(190f * s, rt.anchoredPosition.y); t.alignment = Loc.Arabic ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft; }
        }
        void Dim(GameObject g) { UiKit.Full(g.transform, "dim", null, new Color(0, 0, 0, .6f)); }

        // ------------------------------------------------------------ pause / defeat / victory
        void BuildPause()
        {
            pause = Screen("Pause"); Dim(pause); UiKit.Panel(pause.transform, Vector2.zero, new Vector2(760, 760));
            UiKit.Label(pause.transform, "pause.title", C, new Vector2(0, 290), new Vector2(700, 90), 58, TextAnchor.MiddleCenter, null, true);
            UiKit.Button(pause.transform, () => Loc.Get("pause.resume"), C, new Vector2(0, 150), new Vector2(520, 90), () => { if (OnResume != null) OnResume(); });
            UiKit.Button(pause.transform, () => Loc.Get("menu.settings"), C, new Vector2(0, 40), new Vector2(520, 90), () => ShowSettings(ShowPause));
            UiKit.Button(pause.transform, () => Loc.Get("pause.controls"), C, new Vector2(0, -70), new Vector2(520, 90), () => ShowControls(ShowPause));
            UiKit.Button(pause.transform, () => Loc.Get("ui.mainmenu"), C, new Vector2(0, -180), new Vector2(520, 90), () => { if (OnToMenu != null) OnToMenu(); });
        }
        void BuildDefeat()
        {
            defeat = Screen("Defeat"); UiKit.Full(defeat.transform, "dim", null, new Color(.25f, 0, 0, .55f)); UiKit.Panel(defeat.transform, Vector2.zero, new Vector2(900, 560));
            UiKit.Img(defeat.transform, "banner", Art.Get("banner_defeat"), C, new Vector2(0, 150), new Vector2(1120, 264));   // Round 7 banner, text-safe plate in the middle
            complete = Screen("Level complete"); UiKit.Full(complete.transform, "dim", null, new Color(0, 0, 0, .45f));
            UiKit.Img(complete.transform, "banner", Art.Get("banner_level_complete"), C, new Vector2(0, 40), new Vector2(1400, 330));
            UiKit.Label(complete.transform, "level.complete", C, new Vector2(0, 40), new Vector2(860, 110), 64, TextAnchor.MiddleCenter, new Color(.98f, .86f, .55f), true);
            UiKit.Label(defeat.transform, "defeat.title", C, new Vector2(0, 150), new Vector2(800, 120), 80, TextAnchor.MiddleCenter, new Color(.95f, .35f, .3f), true);
            UiKit.Button(defeat.transform, () => Loc.Get("defeat.retry"), C, new Vector2(0, 0), new Vector2(720, 90), () => { if (OnRetry != null) OnRetry(); });
            UiKit.Button(defeat.transform, () => Loc.Get("ui.mainmenu"), C, new Vector2(0, -110), new Vector2(720, 90), () => { if (OnToMenu != null) OnToMenu(); });
        }
        void BuildVictory()
        {
            victory = Screen("Victory"); UiKit.Full(victory.transform, "bg", Art.Get("victory"));
            UiKit.Label(victory.transform, "victory.title", C, new Vector2(0, 280), new Vector2(1200, 150), 110, TextAnchor.MiddleCenter, new Color(.98f, .86f, .55f), true);
            UiKit.Label(victory.transform, "victory.escaped", C, new Vector2(0, 170), new Vector2(1200, 70), 44);
            UiKit.Button(victory.transform, () => Loc.Get("victory.again"), C, new Vector2(0, -380), new Vector2(520, 90), () => { if (OnAgain != null) OnAgain(); });
        }
        void BuildStory()
        {
            story = Screen("Story"); storyImage = UiKit.Full(story.transform, "still", null); storyHint = UiKit.Label(story.transform, "ui.pressEnter", new Vector2(.5f, 0f), new Vector2(0, 60), new Vector2(900, 50), 30);
        }
        void BuildLoading()
        {
            loading = Screen("Loading"); loadingCard = UiKit.Full(loading.transform, "card", null);
            // the cards carry an empty bar frame at x 560..1360, y 918..940 of 1920 x 1080 (Round 7 loading_bar_fill fits it exactly)
            var r = UiKit.Rect(loading.transform, "barfill", new Vector2(.5f, 0f), new Vector2(-400, 151), new Vector2(800, 22), new Vector2(0, .5f)); loadingFill = r.gameObject.AddComponent<Image>(); loadingFill.sprite = Art.Get("loading_bar_fill");
            loadingFill.type = Image.Type.Filled; loadingFill.fillMethod = Image.FillMethod.Horizontal; loadingFill.raycastTarget = false;
            var g = UiKit.Img(loading.transform, "barglow", null, new Vector2(.5f, 0f), new Vector2(-400, 151), new Vector2(256, 128), new Color(1, 1, 1, .9f)); g.material = Additive(); g.gameObject.AddComponent<UiAnim>().Sheet = "loading_bar_glow"; loadingGlow = g;
        }
        Image loadingGlow;
        static Sprite solid; static Sprite SolidSprite() { if (solid == null) solid = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(.5f, .5f)); return solid; }

        // ------------------------------------------------------------ show
        void Switch(GameObject g)
        {
            if (current != null) current.SetActive(false); current = g; if (g != null) g.SetActive(true);
            if (g != null) { var b = g.GetComponentInChildren<Button>(); if (b != null && EventSystem.current != null) { EventSystem.current.SetSelectedGameObject(null); EventSystem.current.SetSelectedGameObject(b.gameObject); } }
        }
        public void Hide() { Switch(null); }
        public void ShowMain() { Switch(main); }
        public void ShowSettings(Action back) { backAction = back; Switch(settings); }
        public void ShowControls(Action back) { backAction = back; Switch(controls); }
        public void ShowPause() { Switch(pause); }
        public void ShowDefeat() { Switch(defeat); }
        public void ShowVictory() { Switch(victory); }
        public void ShowStory(string sprite) { storyImage.sprite = Art.Get(sprite); Switch(story); }
        public void ShowLoading(string card, float progress)
        {
            if (current != loading) { loadingCard.sprite = Art.Get(card); Switch(loading); }
            loadingFill.fillAmount = progress; if (loadingGlow != null) ((RectTransform)loadingGlow.transform).anchoredPosition = new Vector2(-400f + 800f * progress, 151f);
        }
        public void ShowComplete() { Switch(complete); }
        public bool InSubmenu { get { return current == settings || current == controls; } }
        public void Back() { if (backAction != null) backAction(); }
    }

    // Shows the English or Arabic logo image depending on the language.
    public sealed class LogoSwap : MonoBehaviour
    {
        public Image Image;
        void OnEnable() { Loc.Changed += Apply; Apply(); } void OnDisable() { Loc.Changed -= Apply; }
        void Apply() { if (Image != null) Image.sprite = Art.Get(Loc.Arabic ? "title_ar_1_alhurub_min_alzil" : "title_en_stacked"); }
    }
    // Greys out and disables "Continue" when no save exists.
    public sealed class ContinueGate : MonoBehaviour
    {
        public Func<bool> Has;
        void OnEnable() { var b = GetComponent<Button>(); if (b != null && Has != null) b.interactable = Has(); }
    }
    // Plays a sheet on a UI Image.
    public sealed class UiAnim : MonoBehaviour
    {
        public string Sheet; Image img; Sprite[] frames; float fps = 12f, t;
        void Start() { img = GetComponent<Image>(); frames = Art.Frames(Sheet); var e = Art.Info(Sheet); if (e != null && e.fps > 0) fps = e.fps; t = UnityEngine.Random.value * 3f; }
        void Update() { if (frames == null || img == null) return; t += Time.unscaledDeltaTime; img.sprite = frames[Mathf.FloorToInt(t * fps) % frames.Length]; }
    }
}
