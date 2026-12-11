using UnityEngine;
using UnityEngine.UI;

namespace ShadowEscape
{
    // In-game HUD: hearts, coins, the three required items, boss bar, hurt vignette, toasts and the level title card.
    public sealed class Hud : MonoBehaviour
    {
        public static Hud Instance;
        public static string LastToast;
        public static void Toast(string key) { LastToast = key; if (Instance != null) Instance.ShowToast(key); }
        public static void Flash() { if (Instance != null) Instance.vignette = 1f; }

        Canvas canvas; Image[] hearts = new Image[GameSession.MaxHearts]; Text coinText; Image[] items = new Image[3]; Sprite heartFull, heartEmpty;
        GameObject bossRoot; Image bossFill, bossGhost; Text bossName, toastText, titleNumber, titleName; Image vignetteImg; float vignette, toastT, titleT; int lastHearts = -1; float pulseT;
        string toastKey;

        public static Hud Create()
        {
            var go = new GameObject("HUD"); DontDestroyOnLoad(go); var h = go.AddComponent<Hud>(); Instance = h; h.Build(); return h;
        }
        void Build()
        {
            canvas = UiKit.Canvas("HUD canvas", 10); canvas.transform.SetParent(transform, false);
            heartFull = Art.Get("hud_heart_full"); heartEmpty = Art.Get("hud_heart_empty");
            UiKit.Img(canvas.transform, "strip", Art.Get("hud_strip"), new Vector2(.5f, 1f), new Vector2(0, -44), new Vector2(1856, 80), null, true);
            for (int i = 0; i < hearts.Length; i++) hearts[i] = UiKit.Img(canvas.transform, "heart" + i, heartFull, new Vector2(0, 1), new Vector2(78 + i * 62, -44), new Vector2(60, 60));
            var coin = UiKit.Img(canvas.transform, "coin", Art.Get("coin"), new Vector2(0, 1), new Vector2(330, -44), new Vector2(56, 56));
            coinText = UiKit.Label(canvas.transform, null, new Vector2(0, 1), new Vector2(430, -44), new Vector2(120, 60), 34, TextAnchor.MiddleLeft);
            string[] itemSprites = { "key_dungeon", "key_courtyard", "seal_tower" };
            for (int i = 0; i < 3; i++)
            {
                UiKit.Img(canvas.transform, "slot" + i, Art.Get("hud_keyslot_empty"), new Vector2(1, 1), new Vector2(-64 - i * 84, -44), new Vector2(72, 72));
                items[i] = UiKit.Img(canvas.transform, "item" + i, Art.Get(itemSprites[i]), new Vector2(1, 1), new Vector2(-64 - i * 84, -44), new Vector2(54, 54));
            }
            // boss bar
            bossRoot = new GameObject("Boss bar", typeof(RectTransform)); bossRoot.transform.SetParent(canvas.transform, false); var br = (RectTransform)bossRoot.transform; br.anchorMin = br.anchorMax = new Vector2(.5f, 1f); br.anchoredPosition = new Vector2(0, -150); br.sizeDelta = new Vector2(1024, 72);
            UiKit.Img(bossRoot.transform, "frame", Art.Get("hud_bossbar_frame"), new Vector2(.5f, .5f), Vector2.zero, new Vector2(1024, 72));
            bossGhost = FillBar("ghost", "hud_bossbar_fill_ghost"); bossFill = FillBar("fill", "hud_bossbar_fill");
            bossName = UiKit.Label(bossRoot.transform, "boss.name", new Vector2(.5f, .5f), new Vector2(0, 52), new Vector2(700, 40), 30, TextAnchor.MiddleCenter, null, true);
            bossRoot.SetActive(false);
            toastText = UiKit.Label(canvas.transform, null, new Vector2(.5f, 0f), new Vector2(0, 150), new Vector2(1400, 70), 40); toastText.gameObject.SetActive(false);
            titleNumber = UiKit.Label(canvas.transform, null, new Vector2(.5f, .5f), new Vector2(0, 150), new Vector2(1200, 60), 36); titleName = UiKit.Label(canvas.transform, null, new Vector2(.5f, .5f), new Vector2(0, 90), new Vector2(1400, 110), 78, TextAnchor.MiddleCenter, null, true);
            titleNumber.gameObject.SetActive(false); titleName.gameObject.SetActive(false);
            vignetteImg = UiKit.Full(canvas.transform, "vignette", Art.Get("ui_damage_vignette"), new Color(1, 1, 1, 0));
            GameSession.Current.Changed += Refresh; Refresh();
        }
        Image FillBar(string name, string sprite)
        {
            var r = UiKit.Rect(bossRoot.transform, name, new Vector2(.5f, .5f), new Vector2(-466, 0), new Vector2(932, 32), new Vector2(0, .5f)); var i = r.gameObject.AddComponent<Image>();
            i.sprite = Art.Get(sprite); i.type = Image.Type.Filled; i.fillMethod = Image.FillMethod.Horizontal; i.fillOrigin = 0; i.raycastTarget = false; return i;
        }
        void OnDestroy() { GameSession.Current.Changed -= Refresh; if (Instance == this) Instance = null; }

        public void SetVisible(bool v) { canvas.enabled = v; }
        void Refresh()
        {
            var s = GameSession.Current;
            for (int i = 0; i < hearts.Length; i++) { hearts[i].sprite = i < s.Hearts ? heartFull : heartEmpty; }
            lastHearts = s.Hearts;
            coinText.GetComponent<UiKit.LocText>().Dynamic = () => "x " + GameSession.Current.Coins; coinText.GetComponent<UiKit.LocText>().Refresh();
            items[0].color = s.DungeonKey ? Color.white : new Color(1, 1, 1, .15f); items[1].color = s.CourtyardKey ? Color.white : new Color(1, 1, 1, .15f); items[2].color = s.TowerSeal ? Color.white : new Color(1, 1, 1, .15f);
        }
        public void ShowToast(string key) { toastKey = key; toastT = 2.2f; toastText.gameObject.SetActive(true); var lt = toastText.GetComponent<UiKit.LocText>(); lt.Key = key; lt.Dynamic = null; lt.Refresh(); }
        public void ShowTitle(string number, string name) { titleT = 3.4f; var n = titleNumber.GetComponent<UiKit.LocText>(); n.Key = number; n.Refresh(); var t = titleName.GetComponent<UiKit.LocText>(); t.Key = name; t.Title = true; t.Refresh(); titleNumber.gameObject.SetActive(true); titleName.gameObject.SetActive(true); }

        void Update()
        {
            vignette = Mathf.MoveTowards(vignette, 0f, Time.unscaledDeltaTime * 1.6f); vignetteImg.color = new Color(1, 1, 1, vignette * .9f);
            if (toastT > 0f) { toastT -= Time.unscaledDeltaTime; var c = toastText.color; c.a = Mathf.Clamp01(toastT * 2f); toastText.color = c; if (toastT <= 0f) toastText.gameObject.SetActive(false); }
            if (titleT > 0f)
            {
                titleT -= Time.unscaledDeltaTime; float a = Mathf.Clamp01(Mathf.Min(titleT, 3.4f - titleT) * 1.5f);
                var c1 = titleNumber.color; c1.a = a; titleNumber.color = c1; var c2 = titleName.color; c2.a = a; titleName.color = c2;
                if (titleT <= 0f) { titleNumber.gameObject.SetActive(false); titleName.gameObject.SetActive(false); }
            }
            var boss = BossAI.Current;
            if (boss != null && boss.Engaged && !boss.IsDead) { bossRoot.SetActive(true); float f = Mathf.Clamp01((float)boss.Health / boss.MaxHealth); bossFill.fillAmount = f; bossGhost.fillAmount = Mathf.MoveTowards(bossGhost.fillAmount, f, Time.unscaledDeltaTime * .4f); }
            else if (bossRoot.activeSelf) bossRoot.SetActive(false);
            // low health: pulse the last heart
            var s = GameSession.Current; if (s.Hearts == 1 && s.Hearts > 0) { pulseT += Time.unscaledDeltaTime; hearts[0].transform.localScale = Vector3.one * (1f + .12f * Mathf.Sin(pulseT * 8f)); } else hearts[0].transform.localScale = Vector3.one;
        }
    }
}
