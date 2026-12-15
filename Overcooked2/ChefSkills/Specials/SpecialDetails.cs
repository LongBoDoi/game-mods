using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ChefSkills
{
    /// <summary>
    /// The skill details: for each chef played on this machine, a narrow, see-through card docked to
    /// the side of the screen (so the kitchen in the middle stays in view) listing its active,
    /// passives and quirk: icon, name, slot (cooldown, points, team-wide) and what it does. Each
    /// player opens and closes their own card with their own skill info key (see SpecialInput).
    /// Player 1 docks left, 2 right, 3 left under 1, 4 right under 2; open cards on a side stack. It slides and fades in and out, and
    /// hides with the skill bar (skill screen, pause menu). With ChefCam's views, each card docks the same
    /// way inside the view of its player (the skill bar gives where), among the players in that view.
    /// </summary>
    internal sealed class SpecialDetails
    {
        private const float CardWidth = 400f;
        private const float EdgeMargin = 22f;
        private const float StackGap = 16f;
        private const float Pad = 16f;
        private const float IconSize = 46f;
        private const float TextX = Pad + IconSize + 12f;
        private const float FadeSeconds = 0.18f;
        private const float SlideDistance = 60f;
        // Keep clear of the order bar (top) and the score / timer (bottom).
        private const float CentreY = -30f;

        private static readonly Color PanelColour = new Color(0.05f, 0.07f, 0.12f, 0.8f);
        private static readonly Color HeaderColour = new Color(0.66f, 0.72f, 0.82f, 1f);
        private static readonly Color DescColour = new Color(0.93f, 0.95f, 0.98f, 1f);
        private static readonly Color TagColour = new Color(0.6f, 0.66f, 0.76f, 1f);
        private static readonly Color QuirkColour = new Color(1f, 0.58f, 0.54f, 1f);
        private static readonly Color DividerColour = new Color(1f, 1f, 1f, 0.08f);
        private static readonly Color ShadowColour = new Color(0f, 0f, 0f, 0.55f);

        private readonly RectTransform _root;
        private readonly int _layer;
        // One card per local chef, in player order, each with its own fade.
        private readonly List<RectTransform> _cards = new List<RectTransform>();
        private readonly List<CanvasGroup> _cardGroups = new List<CanvasGroup>();
        private readonly List<bool> _cardRight = new List<bool>();
        private readonly List<float> _cardHeights = new List<float>();
        private readonly List<PlayerInputLookup.Player> _cardPlayers = new List<PlayerInputLookup.Player>();
        // 0 = closed, 1 = open; each eases toward its player's wanted state.
        private readonly List<float> _cardShown = new List<float>();
        private string _builtFor;
        // The players whose card is open (each player's own info key opens and closes theirs).
        private readonly HashSet<PlayerInputLookup.Player> _open = new HashSet<PlayerInputLookup.Player>();
        private Canvas _sorting;

        internal SpecialDetails(RectTransform canvas)
        {
            _layer = canvas.gameObject.layer;
            _root = Rect("Details", canvas, Vector2.zero, Vector2.one);
            _root.offsetMin = _root.offsetMax = Vector2.zero;
            CanvasGroup group = _root.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            _root.gameObject.SetActive(false);
        }

        /// <summary>Is this player's card open?</summary>
        internal bool IsOpen(PlayerInputLookup.Player player)
        {
            return _open.Contains(player);
        }

        /// <summary>Opens or closes this player's card.</summary>
        internal void Toggle(PlayerInputLookup.Player player)
        {
            bool open = !_open.Remove(player);
            if (open) _open.Add(player);
            try
            {
                GameUtils.TriggerAudio(open ? GameOneShotAudioTag.UISelect : GameOneShotAudioTag.UIBack, LayerMask.NameToLayer("UI"));
            }
            catch (System.Exception)
            {
            }
        }

        /// <summary>
        /// Every frame while the skill bar shows: (re)builds the cards and runs each one's
        /// transition. <paramref name="players"/>: the players on this machine in order (player 1
        /// docks left, 2 right, 3 left under 1, 4 right under 2). <paramref name="holders"/>: where a
        /// chef's card goes instead of the screen (its player's ChefCam view).
        /// </summary>
        internal void Update(IList<ChefState> chefs, IList<PlayerInputLookup.Player> players, Dictionary<ChefState, RectTransform> holders)
        {
            if (_root == null) return;
            // While every card is closed (and faded out), a change (a SWITCH press flips the slots)
            // waits for one to open.
            bool any = _open.Count > 0 || _root.gameObject.activeSelf;
            // A card gone with its view's canvas (a new scene) is made again.
            for (int i = 0; i < _cards.Count; i++)
                if (_cards[i] == null)
                {
                    any = true;
                    _builtFor = null;
                }
            if (any)
            {
                string key = Signature(chefs, players, holders);
                if (key != _builtFor)
                {
                    Build(chefs, players, holders);
                    _builtFor = key;
                }
            }

            float step = Time.unscaledDeltaTime / FadeSeconds;
            any = false;
            for (int i = 0; i < _cards.Count; i++)
            {
                bool want = _open.Contains(_cardPlayers[i]);
                _cardShown[i] = Mathf.Clamp01(_cardShown[i] + (want ? step : -step));
                if (_cardShown[i] > 0f) any = true;
            }
            if (_root.gameObject.activeSelf != any) _root.gameObject.SetActive(any);
            if (!any)
            {
                // A card in a view is outside _root, so hiding _root doesn't hide it.
                foreach (RectTransform card in _cards)
                    if (card != null && card.gameObject.activeSelf) card.gameObject.SetActive(false);
                return;
            }
            // The cards are read, so they go over the kitchen's words (which go over the skill bar).
            if (_sorting == null) _sorting = _root.gameObject.AddComponent<Canvas>();
            if (!_sorting.overrideSorting) _sorting.overrideSorting = true;
            int order = FxLabels.SortingOrder + 10;
            if (_sorting.sortingOrder != order) _sorting.sortingOrder = order;

            // The open cards on each side of each place (the screen, or a view) stack, centred
            // together; a closed one leaves no gap.
            for (int first = 0; first < _cards.Count; first++)
            {
                Transform place = _cards[first].parent;
                bool right = _cardRight[first];
                bool done = false;
                for (int i = 0; i < first && !done; i++) done = _cards[i].parent == place && _cardRight[i] == right;
                if (done) continue;
                float total = 0f;
                int count = 0;
                for (int i = 0; i < _cards.Count; i++)
                {
                    if (_cardRight[i] != right || _cards[i].parent != place || _cardShown[i] <= 0f) continue;
                    total += _cardHeights[i];
                    count++;
                }
                total += Mathf.Max(0, count - 1) * StackGap;
                float top = CentreY + total * 0.5f;
                for (int i = 0; i < _cards.Count; i++)
                {
                    if (_cardRight[i] != right || _cards[i].parent != place) continue;
                    RectTransform card = _cards[i];
                    bool on = _cardShown[i] > 0f;
                    if (card.gameObject.activeSelf != on) card.gameObject.SetActive(on);
                    if (!on) continue;
                    // Eased: slides in from its edge and fades in; the same way back out.
                    float s = _cardShown[i];
                    float t = s * s * (3f - 2f * s);
                    _cardGroups[i].alpha = t;
                    float slide = (1f - t) * SlideDistance;
                    card.anchoredPosition = new Vector2(_cardRight[i] ? -EdgeMargin + slide : EdgeMargin - slide, top);
                    top -= _cardHeights[i] + StackGap;
                }
            }
        }

        private static string Signature(IList<ChefState> chefs, IList<PlayerInputLookup.Player> players, Dictionary<ChefState, RectTransform> holders)
        {
            var text = new StringBuilder();
            foreach (ChefState state in chefs)
            {
                RectTransform holder = HolderOf(state, holders);
                text.Append(state.GetHashCode()).Append(':').Append(holder != null ? holder.GetInstanceID() : 0).Append(':');
                for (int i = 0; i < SpecialCatalog.SlotCount; i++) text.Append(state.Loadout[i]).Append(',');
                PlayerInputLookup.Player player = PlayerOf(state);
                text.Append(players.IndexOf(player)).Append(SpecialInput.DetailsNameFor(player));
                // Which slot and key each active is on (the SWITCH KEY trades them).
                text.Append(state.Swapped ? 'S' : '-').Append(SpecialInput.NameFor(player)).Append(SpecialInput.Skill2NameFor(player)).Append('|');
            }
            text.Append(players.Count).Append('|').Append(Lang.Code);
            return text.ToString();
        }

        private static PlayerInputLookup.Player PlayerOf(ChefState state)
        {
            return state.Provider != null ? state.Provider.GetID() : PlayerInputLookup.Player.One;
        }

        // --- building ---------------------------------------------------------------------------

        /// <summary>A chef's card's place: its player's view, else the screen (null: the screen-wide layer).</summary>
        private static RectTransform HolderOf(ChefState state, Dictionary<ChefState, RectTransform> holders)
        {
            RectTransform holder;
            return holders.TryGetValue(state, out holder) && holder != null ? holder : null;
        }

        /// <summary>Takes every card back onto the screen-wide layer (the view canvases they sit on are going).</summary>
        internal void Reclaim()
        {
            foreach (RectTransform card in _cards)
                if (card != null && card.parent != _root) card.SetParent(_root, false);
        }

        /// <summary>Which of the players docking in <paramref name="holder"/> this one is (in player order).</summary>
        private static int RankIn(IList<ChefState> chefs, IList<PlayerInputLookup.Player> players, PlayerInputLookup.Player player,
            RectTransform holder, Dictionary<ChefState, RectTransform> holders)
        {
            int rank = 0;
            foreach (PlayerInputLookup.Player other in players)
            {
                if (other == player) return rank;
                foreach (ChefState state in chefs)
                    if (PlayerOf(state) == other && HolderOf(state, holders) == holder)
                    {
                        rank++;
                        break;
                    }
            }
            return 0;
        }

        private void Build(IList<ChefState> chefs, IList<PlayerInputLookup.Player> players, Dictionary<ChefState, RectTransform> holders)
        {
            // Keep how far each player's card had faded, so a rebuild doesn't restart it.
            var shownBefore = new Dictionary<PlayerInputLookup.Player, float>();
            for (int i = 0; i < _cards.Count; i++) shownBefore[_cardPlayers[i]] = _cardShown[i];
            foreach (RectTransform old in _cards)
                if (old != null) Object.Destroy(old.gameObject);
            _cards.Clear();

            _cardGroups.Clear();
            _cardRight.Clear();
            _cardHeights.Clear();
            _cardPlayers.Clear();
            _cardShown.Clear();

            foreach (ChefState state in chefs)
            {
                PlayerInputLookup.Player player = PlayerOf(state);
                RectTransform holder = HolderOf(state, holders);
                // On the screen every local player keeps a side; in a view only its own players count.
                int rank = holder == null ? Mathf.Max(0, players.IndexOf(player)) : RankIn(chefs, players, player, holder, holders);
                bool right = rank % 2 == 1;
                float height;
                RectTransform card = BuildCard(state, right, players.Count > 1, out height);
                if (holder != null) card.SetParent(holder, false);
                CanvasGroup group = card.gameObject.AddComponent<CanvasGroup>();
                group.interactable = false;
                group.blocksRaycasts = false;
                group.alpha = 0f;
                card.gameObject.SetActive(false);
                float shown;
                shownBefore.TryGetValue(player, out shown);
                _cards.Add(card);
                _cardGroups.Add(group);
                _cardRight.Add(right);
                _cardHeights.Add(height);
                _cardPlayers.Add(player);
                _cardShown.Add(shown);
            }
        }

        private RectTransform BuildCard(ChefState state, bool right, bool several, out float height)
        {
            var anchor = new Vector2(right ? 1f : 0f, 0.5f);
            RectTransform card = Rect("Card", _root, anchor, anchor);
            card.pivot = new Vector2(right ? 1f : 0f, 1f);
            Image back = card.gameObject.AddComponent<Image>();
            back.raycastTarget = false;
            back.sprite = SpecialFx.RoundBox;
            back.type = Image.Type.Sliced;
            back.color = PanelColour;

            float y = Pad;

            // Header: whose skills, and the key that closes it.
            string title = Lang.T("YOUR SKILLS", "KỸ NĂNG CỦA BẠN");
            if (several && state.Provider != null) title = Lang.F("PLAYER {0}", "NGƯỜI CHƠI {0}", (int)state.Provider.GetID() + 1);
            Text header = MakeText(card, SpecialFx.Font, 17, TextAnchor.UpperLeft, CardWidth - 2f * Pad);
            header.text = title;
            header.color = HeaderColour;
            Place(header.rectTransform, Pad, y);
            string keyName = SpecialInput.DetailsNameFor(PlayerOf(state));
            if (keyName != null)
            {
                Text close = MakeText(card, SpecialFx.Font, 15, TextAnchor.UpperRight, CardWidth - 2f * Pad);
                close.text = Lang.F("{0} TO CLOSE", "{0} ĐỂ ĐÓNG", keyName);
                close.color = TagColour;
                Place(close.rectTransform, Pad, y + 2f);
            }
            y += 26f;

            bool first = true;
            foreach (int slot in SpecialCatalog.RowOrder)
            {
                var special = (Special)state.Loadout[slot];
                if (special == Special.None) continue;
                SpecialInfo info = SpecialCatalog.Info(special);
                if (info == null) continue;

                // A thin line between picks.
                if (!first)
                {
                    RectTransform line = Rect("Divider", card, new Vector2(0f, 1f), new Vector2(0f, 1f));
                    Image divider = line.gameObject.AddComponent<Image>();
                    divider.raycastTarget = false;
                    divider.color = DividerColour;
                    Place(line, Pad, y + 8f);
                    line.sizeDelta = new Vector2(CardWidth - 2f * Pad, 1f);
                    y += 17f;
                }
                else y += 6f;
                first = false;

                float rowTop = y;
                Color colour = SpecialFx.ColourOf(special);

                RectTransform icon = Rect("Icon", card, new Vector2(0f, 1f), new Vector2(0f, 1f));
                Image disc = icon.gameObject.AddComponent<Image>();
                disc.raycastTarget = false;
                disc.sprite = SpecialFx.Disc;
                disc.color = colour;
                Place(icon, Pad, rowTop);
                icon.sizeDelta = new Vector2(IconSize, IconSize);
                Text glyph = MakeText(icon, SpecialFx.Font, 18, TextAnchor.MiddleCenter, IconSize);
                glyph.rectTransform.anchorMin = glyph.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                glyph.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                glyph.rectTransform.anchoredPosition = Vector2.zero;
                AddShadow(glyph);
                RectTransform pictureRect = Rect("Picture", icon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                pictureRect.sizeDelta = new Vector2(IconSize * 0.9f, IconSize * 0.9f);
                Image picture = pictureRect.gameObject.AddComponent<Image>();
                picture.raycastTarget = false;
                picture.preserveAspect = true;
                SpecialFx.ShowIcon(picture, glyph, special);

                float textWidth = CardWidth - TextX - Pad;
                Text name = MakeText(card, SpecialFx.Font, 21, TextAnchor.UpperLeft, textWidth);
                name.text = info.Name;
                name.color = Color.Lerp(colour, Color.white, 0.6f);
                AddShadow(name);
                Place(name.rectTransform, TextX, rowTop);

                // An active: its skill bar slot and key, at the right end of its name's line.
                string slotKey = SlotKeyTag(state, slot);
                if (slotKey != null)
                {
                    Text keyText = MakeText(card, SpecialFx.Font, 15, TextAnchor.UpperRight, textWidth);
                    keyText.text = slotKey;
                    keyText.color = Color.Lerp(colour, Color.white, 0.75f);
                    AddShadow(keyText);
                    Place(keyText.rectTransform, TextX, rowTop + 4f);
                }

                Text tag = MakeText(card, SpecialFx.Font, 14, TextAnchor.UpperLeft, textWidth);
                tag.text = TagFor(slot, info, state.Loadout);
                tag.color = slot == 3 ? QuirkColour : TagColour;
                Place(tag.rectTransform, TextX, rowTop + 24f);

                Text desc = MakeText(card, SpecialFx.BodyFont, 18, TextAnchor.UpperLeft, textWidth);
                desc.horizontalOverflow = HorizontalWrapMode.Wrap;
                desc.lineSpacing = 1.05f;
                // Why this level changes the quirk's points, on its own line (the tag line can't wrap).
                string reason = slot == 3 ? LevelQuirks.Reason(info.Id) : null;
                desc.text = reason != null ? info.Description + "\n" + reason : info.Description;
                desc.color = DescColour;
                AddShadow(desc);
                float descHeight = Mathf.Max(20f, desc.preferredHeight);
                desc.rectTransform.sizeDelta = new Vector2(textWidth, descHeight);
                Place(desc.rectTransform, TextX, rowTop + 44f);

                y = Mathf.Max(rowTop + IconSize, rowTop + 44f + descHeight);
            }

            height = y + Pad;
            card.sizeDelta = new Vector2(CardWidth, height);
            return card;
        }

        private static string TagFor(int slot, SpecialInfo info, int[] loadout)
        {
            string tag = SpecialCatalog.SlotNames[slot];
            bool active = info.Kind == SpecialKind.Active;
            // With two actives the host's tax lengthens it: shown as the cooldown actually used.
            float cooldown = active ? SpecialRuntime.CooldownFor(loadout, info.Id) : 0f;
            if (active && cooldown > 0f && cooldown < 999f) tag += "  -  " + Lang.F("{0} S COOLDOWN", "HỒI CHIÊU {0} S", cooldown.ToString("0.#"));
            if (active && info.Cooldown >= 999f) tag += "  -  " + Lang.T("ONCE PER LEVEL", "MỖI MÀN MỘT LẦN");
            if (slot == 3) tag += "  -  " + Lang.F("+{0} POINTS", "+{0} ĐIỂM", info.Refund);
            if (info.Kind == SpecialKind.Passive && info.Level > 0) tag += "  -  " + Lang.F("LEVEL {0}", "CẤP {0}", info.Level);
            if (info.TeamWide) tag += "  -  " + Lang.T("WHOLE TEAM", "CẢ ĐỘI");
            return tag;
        }

        /// <summary>
        /// For an active: the skill bar slot it sits in now and the key that fires it ("SLOT 2: LB");
        /// null for the other picks.
        /// </summary>
        private static string SlotKeyTag(ChefState state, int slot)
        {
            int key = state.KeyOf(System.Array.IndexOf(SpecialCatalog.ActiveSlots, slot));
            if (key < 0) return null;
            PlayerInputLookup.Player player = PlayerOf(state);
            string name = key == 0 ? SpecialInput.NameFor(player) : SpecialInput.Skill2NameFor(player);
            return name != null ? Lang.F("SLOT {0}: {1}", "Ô {0}: {1}", key + 1, name) : Lang.F("SLOT {0}", "Ô {0}", key + 1);
        }

        private static void Place(RectTransform rect, float x, float y)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
        }

        private RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = _layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.sizeDelta = Vector2.zero;
            return rect;
        }

        private Text MakeText(RectTransform parent, Font font, int size, TextAnchor alignment, float width)
        {
            RectTransform rect = Rect("Text", parent, new Vector2(0f, 1f), new Vector2(0f, 1f));
            rect.sizeDelta = new Vector2(width, size + 8f);
            rect.pivot = new Vector2(0f, 1f);
            Text text = rect.gameObject.AddComponent<Text>();
            text.raycastTarget = false;
            text.supportRichText = false;
            text.font = font;
            text.fontSize = size;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = Color.white;
            return text;
        }

        private static void AddShadow(Text text)
        {
            Shadow shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = ShadowColour;
            shadow.effectDistance = new Vector2(1f, -1.5f);
        }
    }
}
