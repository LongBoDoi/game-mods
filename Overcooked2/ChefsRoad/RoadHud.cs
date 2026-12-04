using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

using ChefSkills;

namespace ChefsRoad
{
    /// <summary>
    /// The strip at the top of the screen during a Road or Heat level, under the order tickets:
    /// the team's score against the target, the Heat, the twists in play, Reputation and relics,
    /// and under it the boss and its rule. Every machine reads its own score; the rest comes from
    /// the host's snapshot. Hidden while a menu, the skill screen or a Road screen is over the level.
    /// Found and registered by SpecialRuntime.RegisterModules like the special modules.
    /// </summary>
    internal sealed class RoadHud : ISpecialModule
    {
        private const float RefreshSeconds = 0.25f;
        // Below the order tickets (and their ingredient rows) along the top edge.
        private const float TopOffset = 214f;

        private static readonly Color PanelColour = new Color(0.05f, 0.07f, 0.12f, 0.78f);
        private static readonly Color TextColour = new Color(0.95f, 0.92f, 0.93f, 1f);
        private static readonly Color DimText = new Color(0.72f, 0.78f, 0.88f, 1f);
        private static readonly Color Reached = new Color(0.55f, 1f, 0.5f, 1f);
        private static readonly Color HeatColour = new Color(1f, 0.62f, 0.3f, 1f);
        private static readonly Color HeartColour = new Color(1f, 0.36f, 0.42f, 1f);
        private static readonly Color EmptyPip = new Color(0.2f, 0.24f, 0.32f, 0.9f);
        private static readonly Color BossColour = new Color(1f, 0.55f, 0.5f, 1f);
        private static readonly Color ShadowColour = new Color(0.03f, 0.05f, 0.09f, 0.6f);

        private static GameObject s_root;
        private static Canvas s_canvas;
        private static GameArt s_art;
        private static Text s_targetLabel, s_score, s_heat, s_twists, s_boss;
        private static RectTransform s_twistGap, s_road, s_pips, s_relics;
        private static ClientKitchenFlowControllerBase s_flow;
        private static float s_next;
        private static string s_signature;

        public void Register()
        {
            SpecialRuntime.Frame += Frame;
            SpecialRuntime.LevelEnded += LevelEnded;
        }

        private static void Frame()
        {
            try
            {
                bool shown = RoadMode.LevelActive && !SkillSelectScreen.IsOpen && !RoadScreen.IsOpen &&
                    !SpecialHud.GameMenuOpen() && !SpecialHud.KitchenUiHidden();
                if (!shown)
                {
                    if (s_canvas != null && s_canvas.enabled) s_canvas.enabled = false;
                    return;
                }
                if (s_root == null) Build();
                if (!s_canvas.enabled)
                {
                    s_canvas.enabled = true;
                    s_next = 0f;
                }
                if (Time.unscaledTime < s_next) return;
                s_next = Time.unscaledTime + RefreshSeconds;
                Refresh();
            }
            catch (Exception error)
            {
                SpecialRuntime.Fail("Road.Hud", error);
            }
        }

        private static void LevelEnded()
        {
            s_flow = null;
            s_signature = null;
            if (s_canvas != null) s_canvas.enabled = false;
        }

        private static void Refresh()
        {
            RoadLevel level = RoadMode.Level;
            RoadSave save = RoadSync.Save;
            int score = Score();
            bool target = level.target > 0;
            SetText(s_targetLabel, target ? RoadText.HudTarget() : "");
            s_targetLabel.gameObject.SetActive(target);
            SetText(s_score, RoadText.HudScore(score, level.target));
            s_score.color = target && score >= level.target ? Reached : TextColour;
            SetText(s_heat, RoadText.HudHeat(level.heat));

            var twists = new List<int>(level.twists);
            List<int> extra = RoadBosses.ExtraTwists;
            if (extra != null)
                foreach (int twist in extra)
                    if (!twists.Contains(twist)) twists.Add(twist);
            string names = RoadText.TwistSummary(twists);
            SetText(s_twists, names);
            Show(s_twists.rectTransform, names.Length > 0);
            Show(s_twistGap, names.Length > 0);

            // The boss line has its countdowns, so it is redrawn every refresh.
            string boss = "";
            if (level.boss > 0)
            {
                boss = Lang.F("{0}: {1}", "{0}: {1}", RoadText.BossName(level.boss), RoadText.BossRule(level.boss));
                float half = RoadBosses.HalfwayIn, next = RoadBosses.NextEventIn;
                if (half >= 0f && level.target > 0)
                    boss += Lang.F("  |  Halfway check in {0} s: {1}/{2}", "  |  Kiểm tra giữa trận sau {0} giây: {1}/{2}",
                        RoadText.N(Mathf.CeilToInt(half)), RoadText.N(score), RoadText.N(Mathf.CeilToInt(level.target * RoadTuning.GauntletHalfway)));
                else if (next >= 0f) boss += "  |  " + RoadText.BossTimer(level.boss, Mathf.CeilToInt(next));
            }
            SetText(s_boss, boss);
            Show(s_boss.rectTransform, boss.Length > 0);

            bool road = RoadSync.Session != null && RoadSync.Session.mode == (int)RoadModeKind.Road;
            // Reputation lost during the level (a critic's order, a fire) shows at once, not only at Settle.
            RoadResult last = RoadSync.Session != null ? RoadSync.Session.last : null;
            int rep = road ? Mathf.Clamp(save.run.reputation + (last != null && last.serial == level.serial ? last.repDelta : 0), 0, RoadText.RepCap(save)) : 0;
            var signature = new StringBuilder();
            signature.Append(road).Append('|').Append(Lang.Code).Append('|').Append(level.boss).Append('|');
            if (road)
            {
                signature.Append(rep).Append('/').Append(RoadText.RepCap(save)).Append('|');
                foreach (int relic in save.run.relics) signature.Append(relic).Append(',');
            }
            string value = signature.ToString();
            if (value == s_signature) return;
            s_signature = value;

            Show(s_road, road);
            Clear(s_pips);
            Clear(s_relics);
            if (road)
            {
                int cap = RoadText.RepCap(save);
                for (int i = 0; i < cap; i++) RoadView.AddPip(s_pips, 20f, i < rep ? HeartColour : EmptyPip);
                foreach (int relic in save.run.relics) RoadView.AddSpecial(s_relics, relic, 34f, s_art.Header);
            }
            Show(s_relics, road && save.run.relics.Count > 0);
        }

        /// <summary>The team's score as this machine's own score counter shows it.</summary>
        private static int Score()
        {
            if (s_flow == null) s_flow = Object.FindObjectOfType<ClientKitchenFlowControllerBase>();
            if (s_flow == null) return 0;
            ClientTeamMonitor monitor = s_flow.GetMonitorForTeam(TeamID.One);
            return monitor != null && monitor.Score != null ? monitor.Score.GetTotalScore() : 0;
        }

        private static void Build()
        {
            s_art = GameArt.Load();
            s_signature = null;
            // A scene object: it goes with the kitchen, and is built again in the next one.
            s_root = new GameObject("ChefSkills_RoadHud", typeof(RectTransform));
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0) s_root.layer = uiLayer;
            s_canvas = s_root.AddComponent<Canvas>();
            s_canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            s_canvas.sortingOrder = 3900;
            CanvasScaler scaler = s_root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
            scaler.matchWidthOrHeight = aspect >= 16f / 9f ? 1f : 0f;

            RectTransform panel = TopChild("Strip", s_root.transform, -TopOffset, new Vector2(400f, 46f));
            Image back = panel.gameObject.AddComponent<Image>();
            back.raycastTarget = false;
            back.sprite = SpecialFx.RoundBox;
            back.type = Image.Type.Sliced;
            back.color = PanelColour;
            HorizontalLayoutGroup row = Row(panel, 10f);
            row.padding = new RectOffset(18, 18, 6, 6);
            ContentSizeFitter fit = panel.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            s_targetLabel = Label(panel, s_art.Header, 22, DimText);
            s_score = Label(panel, s_art.Header, 30, TextColour);
            Gap(panel, 16f);
            s_heat = Label(panel, s_art.Header, 28, HeatColour);
            s_twistGap = Gap(panel, 16f);
            s_twists = Label(panel, s_art.Body, 24, TextColour);

            s_road = Child("Road", panel);
            Row(s_road, 8f);
            Gap(s_road, 8f);
            s_pips = Child("Reputation", s_road);
            Row(s_pips, 4f);
            Gap(s_road, 8f);
            s_relics = Child("Relics", s_road);
            Row(s_relics, 4f);

            RectTransform boss = TopChild("Boss", s_root.transform, -TopOffset - 50f, new Vector2(1100f, 30f));
            s_boss = boss.gameObject.AddComponent<Text>();
            s_boss.raycastTarget = false;
            s_boss.supportRichText = false;
            s_boss.font = s_art.Body;
            s_boss.fontSize = 22;
            s_boss.color = BossColour;
            s_boss.alignment = TextAnchor.MiddleCenter;
            s_boss.resizeTextForBestFit = true;
            s_boss.resizeTextMaxSize = 22;
            s_boss.resizeTextMinSize = 12;
            AddShadow(s_boss.gameObject);
        }

        // ---- helpers ----------------------------------------------------------------------------

        private static RectTransform Child(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        /// <summary>Hangs from the top centre of the screen, <paramref name="y"/> below it.</summary>
        private static RectTransform TopChild(string name, Transform parent, float y, Vector2 size)
        {
            RectTransform rect = Child(name, parent);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = size;
            return rect;
        }

        private static HorizontalLayoutGroup Row(RectTransform rect, float spacing)
        {
            HorizontalLayoutGroup row = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = TextAnchor.MiddleCenter;
            row.spacing = spacing;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            return row;
        }

        private static Text Label(Transform row, Font font, int size, Color colour)
        {
            Text text = Child("Label", row).gameObject.AddComponent<Text>();
            text.raycastTarget = false;
            text.supportRichText = false;
            text.font = font;
            text.fontSize = size;
            text.color = colour;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            AddShadow(text.gameObject);
            return text;
        }

        private static RectTransform Gap(Transform row, float width)
        {
            RectTransform rect = Child("Gap", row);
            LayoutElement layout = rect.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = width;
            layout.preferredHeight = 1f;
            return rect;
        }

        private static void AddShadow(GameObject target)
        {
            Shadow shadow = target.AddComponent<Shadow>();
            shadow.effectColor = ShadowColour;
            shadow.effectDistance = new Vector2(1.5f, -2f);
        }

        private static void Show(Component part, bool shown)
        {
            if (part != null && part.gameObject.activeSelf != shown) part.gameObject.SetActive(shown);
        }

        private static void SetText(Text text, string value)
        {
            if (text.text != value) text.text = value;
        }

        private static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                child.SetParent(null, false);
                Object.Destroy(child.gameObject);
            }
        }
    }
}
