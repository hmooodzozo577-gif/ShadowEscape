using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ShadowEscape
{
    // Small helpers to build the UI from code with the pack's art (reference resolution 1920 x 1080).
    public static class UiKit
    {
        public static readonly Vector2 Ref = new Vector2(1920f, 1080f);
        static bool eventSystemMade;
        public static bool UseCameraCanvas; // tests: render the UI through the main camera so it can be captured to a texture

        public static Canvas Canvas(string name, int order)
        {
            var go = new GameObject(name); UnityEngine.Object.DontDestroyOnLoad(go);
            var c = go.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order;
            if (UseCameraCanvas && Camera.main != null) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = Camera.main; c.planeDistance = 1f; }
            var s = go.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = Ref; s.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; s.matchWidthOrHeight = .5f;
            go.AddComponent<GraphicRaycaster>();
            if (!eventSystemMade)
            {
                eventSystemMade = true;
                if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() == null) { var es = new GameObject("EventSystem"); UnityEngine.Object.DontDestroyOnLoad(es); es.AddComponent<EventSystem>(); es.AddComponent<StandaloneInputModule>(); }
            }
            return c;
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            var go = new GameObject(name, typeof(RectTransform)); var r = (RectTransform)go.transform; r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = anchor; r.pivot = pivot ?? anchor; r.anchoredPosition = pos; r.sizeDelta = size; return r;
        }
        public static Image Img(Transform parent, string name, Sprite sprite, Vector2 anchor, Vector2 pos, Vector2 size, Color? color = null, bool sliced = false)
        {
            var r = Rect(parent, name, anchor, pos, size, new Vector2(.5f, .5f)); var i = r.gameObject.AddComponent<Image>(); i.sprite = sprite; i.color = color ?? Color.white; i.raycastTarget = false;
            if (sliced && sprite != null && sprite.border != Vector4.zero) { i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = 1f; }
            return i;
        }
        public static Image Full(Transform parent, string name, Sprite sprite, Color? color = null)
        {
            var r = Rect(parent, name, new Vector2(.5f, .5f), Vector2.zero, Ref, new Vector2(.5f, .5f)); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            var i = r.gameObject.AddComponent<Image>(); i.sprite = sprite; i.color = color ?? Color.white; i.raycastTarget = false; i.preserveAspect = false; return i;
        }

        // Text that re-localizes itself when the language changes.
        public sealed class LocText : MonoBehaviour
        {
            public string Key; public object[] Args; public bool Title; public Func<string> Dynamic; Text t;
            void Awake() { t = GetComponent<Text>(); }
            void OnEnable() { Loc.Changed += Refresh; Refresh(); }
            void OnDisable() { Loc.Changed -= Refresh; }
            public void Set(string key, params object[] args) { Key = key; Args = args; Refresh(); }
            public void Refresh()
            {
                if (t == null) t = GetComponent<Text>(); if (t == null) return;
                t.font = Title ? Loc.TitleFont : Loc.BodyFont;
                string s = Dynamic != null ? Dynamic() : (string.IsNullOrEmpty(Key) ? t.text : Loc.Get(Key, Args));
                t.text = s;
                if (t.alignment == TextAnchor.MiddleLeft && Loc.Arabic) t.alignment = TextAnchor.MiddleRight; else if (t.alignment == TextAnchor.MiddleRight && !Loc.Arabic && leftAligned) t.alignment = TextAnchor.MiddleLeft;
            }
            public bool leftAligned;
        }

        public static Text Label(Transform parent, string key, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, TextAnchor align = TextAnchor.MiddleCenter, Color? color = null, bool title = false, params object[] args)
        {
            var r = Rect(parent, "Text " + key, anchor, pos, size, new Vector2(.5f, .5f)); var t = r.gameObject.AddComponent<Text>();
            t.font = title ? Loc.TitleFont : Loc.BodyFont; t.fontSize = fontSize; t.alignment = align; t.color = color ?? new Color(.92f, .88f, .78f); t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            var lt = r.gameObject.AddComponent<LocText>(); lt.Key = key; lt.Args = args; lt.Title = title; lt.leftAligned = align == TextAnchor.MiddleLeft; lt.Refresh();
            var shadow = r.gameObject.AddComponent<Shadow>(); shadow.effectColor = new Color(0, 0, 0, .8f); shadow.effectDistance = new Vector2(2f, -2f);
            return t;
        }
        public static Text DynamicLabel(Transform parent, Func<string> text, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, TextAnchor align = TextAnchor.MiddleCenter, Color? color = null)
        {
            var t = Label(parent, null, anchor, pos, size, fontSize, align, color); var lt = t.GetComponent<LocText>(); lt.Dynamic = text; lt.Refresh(); return t;
        }

        public static Button Button(Transform parent, Func<string> label, Vector2 anchor, Vector2 pos, Vector2 size, Action onClick, int fontSize = 40)
        {
            var normal = Art.Get("button_normal_9slice"); var hover = Art.Get("button_hover_9slice"); var disabled = Art.Get("button_disabled_9slice");
            var r = Rect(parent, "Button", anchor, pos, size, new Vector2(.5f, .5f)); var img = r.gameObject.AddComponent<Image>(); img.sprite = normal; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = .6f;
            var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.transition = Selectable.Transition.SpriteSwap;
            var ss = b.spriteState; ss.highlightedSprite = hover; ss.selectedSprite = hover; ss.pressedSprite = hover; ss.disabledSprite = disabled; b.spriteState = ss;
            var t = Label(r, null, new Vector2(.5f, .5f), Vector2.zero, size, fontSize); var lt = t.GetComponent<LocText>(); lt.Dynamic = label; lt.Refresh();
            // refresh the label right after the click, so a setting shows its new value at once (settings looked dead before)
            b.onClick.AddListener(() => { Audio.Play("Click"); onClick(); if (lt != null) lt.Refresh(); });
            return b;
        }
        public static Image Panel(Transform parent, Vector2 pos, Vector2 size)
        {
            var i = Img(parent, "Panel", Art.Get("panel_9slice"), new Vector2(.5f, .5f), pos, size, new Color(1, 1, 1, .94f), true); i.pixelsPerUnitMultiplier = .6f; return i;
        }
    }
}
