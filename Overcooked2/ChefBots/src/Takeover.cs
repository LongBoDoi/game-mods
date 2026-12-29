using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Team17.Online;
using Team17.Online.Multiplayer.Messaging;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ChefBots
{
    /// <summary>
    /// A bot plays for a player who is busy ("away"), until that player presses any key. The player keeps their
    /// place in the game and their chef; only the chef's controller changes (<see cref="BotPad"/>), so it works in
    /// the middle of a level. Every bot is planned on the host's machine: a guest's chef is lent to the host
    /// (<see cref="Handover"/>). Players leave from the pause menu (<see cref="PauseKey"/>) or SlotPicker's spot
    /// screen, for that level only: after a restart, or in another level, everyone plays again. SlotPicker and ChefSkills find <see cref="CanLeave"/>,
    /// <see cref="IsAway"/> and <see cref="Leave"/> by name.
    /// </summary>
    internal static class Takeover
    {
        /// <summary>A player's chef that a bot has, on the host's machine; Guest is the player's Steam ID, 0 for a player here.</summary>
        private sealed class Seat
        {
            internal Bot Bot;
            internal ulong Guest;
        }

        private static readonly HashSet<PlayerInputLookup.Player> s_away = new HashSet<PlayerInputLookup.Player>();   // this machine's
        private static readonly HashSet<PlayerInputLookup.Player> s_armed = new HashSet<PlayerInputLookup.Player>();
        private static int s_players;   // this machine's players, a bit each
        private static readonly List<Seat> s_seats = new List<Seat>();
        private static readonly Dictionary<PlayerControls, ulong> s_wanted = new Dictionary<PlayerControls, ulong>();
        private static readonly List<PlayerControls> s_waiting = new List<PlayerControls>();   // to be taken once they stand on their feet

        // --- who is away -----------------------------------------------------------------------------------

        /// <summary>This machine's players (not bots): the game numbers them by their place among its local users.</summary>
        internal static List<PlayerInputLookup.Player> Players()
        {
            var players = new List<PlayerInputLookup.Player>();
            FastList<User> users = ClientUserSystem.m_Users;
            int n = 0;
            for (int i = 0; i < users.Count; i++)
            {
                User user = users._items[i];
                if (!user.IsLocal) continue;
                if (!Team.IsBot(user)) players.Add((PlayerInputLookup.Player)n);
                n++;
            }
            return players;
        }

        /// <summary>A bot can play for this player here: a kitchen bots can work, on the host's machine or with its Chef Bots.</summary>
        internal static bool CanLeave(PlayerInputLookup.Player player)
        {
            return Team.KitchenScene(null) && (Team.Hosting() || Handover.HostHasMod()) && Players().Contains(player);
        }

        internal static bool IsAway(PlayerInputLookup.Player player)
        {
            return s_away.Contains(player) && CanLeave(player);
        }

        internal static void Leave(PlayerInputLookup.Player player)
        {
            if (!CanLeave(player) || !s_away.Add(player)) return;
            s_armed.Remove(player);
            s_played = false;
            s_scene = SceneManager.GetActiveScene().name;
            Plugin.Log.LogInfo("Người chơi " + ((int)player + 1) + " bận: máy chơi thay.");
        }

        internal static void Back(PlayerInputLookup.Player player)
        {
            if (s_away.Remove(player)) Plugin.Log.LogInfo("Người chơi " + ((int)player + 1) + " chơi lại.");
        }

        /// <summary>Every frame, before the bots move.</summary>
        internal static void Update()
        {
            try
            {
                if (s_away.Count > 0)
                {
                    s_played |= InLevel();
                    int players = 0;
                    foreach (PlayerInputLookup.Player p in Players()) players |= 1 << (int)p;
                    if (players != s_players) s_away.Clear();   // someone joined or left: the numbers mean other people now
                    s_players = players;
                    foreach (PlayerInputLookup.Player p in Players()) if (s_away.Contains(p)) Watch(p);
                }
                else
                {
                    s_players = 0;
                    foreach (PlayerInputLookup.Player p in Players()) s_players |= 1 << (int)p;
                }
                PauseKey.Poll();
                if (Team.Hosting()) Share();
                Handover.Tick();
            }
            catch (Exception error) { Plugin.Fail("Takeover", error); }
        }

        private static bool s_played;   // the level the players left in has started
        private static string s_scene;

        /// <summary>The bots play for the players until the level ends or restarts. One loaded again before it started
        /// (<see cref="Team.LoadForAll"/>) is still the same level.</summary>
        internal static void SceneChanged(string scene)
        {
            if (s_played || (scene != "Loading" && scene != s_scene)) s_away.Clear();
            s_seats.Clear();
            s_waiting.Clear();
            Handover.SceneChanged();
        }

        /// <summary>The game keeps this for this machine's players, on the host's machine and a guest's.</summary>
        private static bool InLevel()
        {
            FastList<User> users = ClientUserSystem.m_Users;
            for (int i = 0; i < users.Count; i++) if (users._items[i].IsLocal && !Team.IsBot(users._items[i])) return users._items[i].GameState == GameState.InLevel;
            return false;
        }

        // --- any key ---------------------------------------------------------------------------------------

        private static readonly ControlPadInput.Button[] LeftButtons =
        {
            ControlPadInput.Button.LB, ControlPadInput.Button.LTrigger, ControlPadInput.Button.Back, ControlPadInput.Button.LeftAnalog,
            ControlPadInput.Button.DPadLeft, ControlPadInput.Button.DPadRight, ControlPadInput.Button.DPadUp, ControlPadInput.Button.DPadDown
        };
        private static readonly ControlPadInput.Button[] RightButtons =
        {
            ControlPadInput.Button.RB, ControlPadInput.Button.RTrigger, ControlPadInput.Button.A, ControlPadInput.Button.B,
            ControlPadInput.Button.X, ControlPadInput.Button.Y, ControlPadInput.Button.Start, ControlPadInput.Button.RightAnalog
        };
        private static readonly ControlPadInput.Value[] LeftSticks =
        {
            // Not the d-pad's values: its buttons are in LeftButtons, and a split keyboard has the right half's Up and Down there.
            ControlPadInput.Value.LStickX, ControlPadInput.Value.LStickY
        };
        private static readonly ControlPadInput.Value[] RightSticks = { ControlPadInput.Value.RStickX, ControlPadInput.Value.RStickY };

        /// <summary>A press counts once everything was let go after leaving, so the press that chose the bot doesn't undo it.</summary>
        private static void Watch(PlayerInputLookup.Player player)
        {
            bool down;
            if (!Listening(player, out down)) s_armed.Remove(player);
            else if (!down) s_armed.Add(player);
            else if (s_armed.Contains(player)) Back(player);
        }

        /// <summary>False when this player's presses are for something else: another window, or a menu or dialog.</summary>
        private static bool Listening(PlayerInputLookup.Player player, out bool down)
        {
            down = false;
            if (!Application.isFocused || BotPad.MenuOpen()) return false;
            GameInputConfig config = PlayerInputLookup.GetInputConfig();
            PlayerGameInput input = config != null ? config.GetInputData(player) : null;
            if (input == null) return false;
            if (PCPadInputProvider.IsKeyboard(input.Pad))
            {
                // Alt, Cmd, Windows and Tab switch windows: a busy player going to another one isn't coming back.
                if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) || Input.GetKey(KeyCode.AltGr) || Input.GetKey(KeyCode.Tab)
                    || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand)
                    || Input.GetKey(KeyCode.LeftWindows) || Input.GetKey(KeyCode.RightWindows)) return false;
            }
            down = Pressing(player);
            return true;
        }

        /// <summary>Any of this player's own keys or buttons is down.</summary>
        internal static bool Pressing(PlayerInputLookup.Player player)
        {
            PlayerGameInput input = PlayerInputLookup.GetInputConfig().GetInputData(player);
            if (input == null) return false;
            if (input.Side == PadSide.Both && PCPadInputProvider.IsKeyboard(input.Pad)) return AnyKey();
            return (input.Side != PadSide.Right && Any(input.Pad, LeftButtons, LeftSticks)) || (input.Side != PadSide.Left && Any(input.Pad, RightButtons, RightSticks));
        }

        private static bool AnyKey()
        {
            if (!Input.anyKey) return false;
            for (int key = (int)KeyCode.Backspace; key < (int)KeyCode.Mouse0; key++)
            {
                if (key >= (int)KeyCode.Numlock && key <= (int)KeyCode.ScrollLock) continue;   // locks read as held while on
                if (Input.GetKey((KeyCode)key)) return true;
            }
            return false;
        }

        private static bool Any(ControlPadInput.PadNum pad, ControlPadInput.Button[] buttons, ControlPadInput.Value[] sticks)
        {
            PCPadInputProvider provider = Singleton<PCPadInputProvider>.Get();
            foreach (ControlPadInput.Button b in buttons) if (provider.IsDown(pad, b)) return true;
            foreach (ControlPadInput.Value v in sticks) if (Mathf.Abs(provider.GetValue(pad, v)) > 0.5f) return true;
            return false;
        }

        // --- the chefs (the host's machine, or offline) ----------------------------------------------------

        /// <summary>Gives bots the chefs of the players who are away, and players theirs back.</summary>
        private static void Share()
        {
            if (!MultiplayerController.IsSynchronisationActive()) return;   // loading, or the level is being taken down
            s_wanted.Clear();
            if ((s_away.Count > 0 || Handover.Asked) && Team.KitchenScene(null))
            {
                for (int i = 0; i < PlayerIDProvider.s_AllProviders.Count; i++)
                {
                    PlayerIDProvider p = PlayerIDProvider.s_AllProviders._items[i];
                    PlayerControls chef = s_away.Contains(p.GetID()) ? p.GetComponent<PlayerControls>() : null;
                    if (chef != null && chef.CompareTag("Player")) s_wanted[chef] = 0;   // untagged: a chef SlotPicker keeps hidden
                }
                Handover.Want(s_wanted);
            }
            for (int i = s_waiting.Count - 1; i >= 0; i--)
            {
                PlayerControls chef = s_waiting[i];
                if (chef != null && s_wanted.ContainsKey(chef)) continue;
                s_waiting.RemoveAt(i);
                if (chef != null) chef.SetDirectlyUnderPlayerControl(Selected(chef));
            }
            for (int i = s_seats.Count - 1; i >= 0; i--)
            {
                Seat seat = s_seats[i];
                PlayerControls chef = seat.Bot.Chef;
                if (chef == null || !Team.Bots.Contains(seat.Bot)) s_seats.RemoveAt(i);
                else if (s_wanted.Remove(chef)) chef.SetDirectlyUnderPlayerControl(true);   // a lone player's two chefs: the game keeps only one of them on
                else if (Free(chef))
                {
                    s_seats.RemoveAt(i);
                    GiveBack(seat);
                }
            }
            foreach (KeyValuePair<PlayerControls, ulong> w in s_wanted)
            {
                if (Free(w.Key))
                {
                    s_waiting.Remove(w.Key);
                    Take(w.Key, w.Value);
                }
                else if (!s_waiting.Contains(w.Key)) s_waiting.Add(w.Key);
            }
        }

        /// <summary>The chef stands on its feet. One at a platform's controls or in a cannon is let out first (the game ends
        /// both when nobody controls the chef); one that fell is waited for.</summary>
        private static bool Free(PlayerControls chef)
        {
            if (chef.enabled && !chef.m_bRespawning) return true;
            chef.SetDirectlyUnderPlayerControl(false);
            return false;
        }

        /// <summary>Whether the chef's player controls it: of a lone player's two chefs, only the one switched to.</summary>
        private static bool Selected(PlayerControls chef)
        {
            PlayerIDProvider id = chef.PlayerIDProvider;
            PlayerSwitchingManager switching = GameUtils.RequestManager<PlayerSwitchingManager>();
            return !id.IsLocallyControlled() || switching == null || switching.SelectedAvatar(id.GetID()) == chef;
        }

        private static void Take(PlayerControls chef, ulong guest)
        {
            EndWork(chef);
            int index = Team.FreeIndex();
            if (guest != 0)   // a chef of this machine now; a player here keeps the number their camera and skills go by
            {
                chef.PlayerIDProvider.OverridePlayerId((PlayerInputLookup.Player)((int)Team.FirstBot + index));
                chef.SetServerControlled(false);
            }
            var bot = new Bot(chef, index);
            bot.Pad.Install();
            Team.Bots.Add(bot);
            Kitchen.Humans.Remove(chef);   // that list is read again only with the next think: till then the bot would step aside for itself
            if (Team.Bots.Count == 1) Brain.LevelLoaded();
            else if (Brain.Nav != null) bot.Field = Brain.Nav.NewField();
            s_seats.Add(new Seat { Bot = bot, Guest = guest });
            Handover.Changed();
            Plugin.Log.LogInfo("Máy " + (index + 1) + " chơi thay ở " + chef.name + (guest != 0 ? " (khách)." : "."));
        }

        private static void GiveBack(Seat seat)
        {
            PlayerControls chef = seat.Bot.Chef;
            seat.Bot.Stop();
            Team.Bots.Remove(seat.Bot);
            if (Team.Bots.Count == 0) Brain.LevelLoaded();
            else Brain.Poke();
            EndWork(chef);
            if (seat.Guest != 0) Handover.Return(chef, seat.Guest);
            else
            {
                chef.SetDirectlyUnderPlayerControl(Selected(chef));
                chef.GetComponent<ClientInputTransmitter>().Setup();
                chef.ControlScheme.ClearEvents();   // the press that took the chef back does nothing else
                Handover.Changed();
            }
            Plugin.Log.LogInfo("Trả " + chef.name + " cho người chơi.");
        }

        /// <summary>Stops chopping, washing or spraying, on every machine.</summary>
        private static void EndWork(PlayerControls chef)
        {
            ServerPlayerControlsImpl_Default server = chef.GetComponent<ServerPlayerControlsImpl_Default>();
            if (server != null) server.ReceiveInteractEvent(null);
        }

        /// <summary>Host or offline: every chef a bot plays for someone.</summary>
        internal static void Played(List<PlayerControls> chefs)
        {
            foreach (Seat s in s_seats) if (s.Bot.Chef != null) chefs.Add(s.Bot.Chef);
        }

        /// <summary>The host's bot has this guest's chef, or waits to take it: what the guest's pad does no longer counts.</summary>
        internal static bool Holds(GameObject chef)
        {
            foreach (Seat s in s_seats) if (s.Guest != 0 && s.Bot.Chef != null && s.Bot.Chef.gameObject == chef) return true;
            foreach (PlayerControls c in s_waiting) if (c != null && c.gameObject == chef) return true;
            return false;
        }

        // --- the tag over the chef -------------------------------------------------------------------------

        private static readonly Dictionary<PlayerControls, TextMesh> s_tags = new Dictionary<PlayerControls, TextMesh>();
        private static readonly List<PlayerControls> s_tagged = new List<PlayerControls>(), s_untag = new List<PlayerControls>();
        private static readonly Color TagColour = new Color(0.45f, 0.95f, 1f);

        /// <summary>Every frame after the chefs moved: BOT over each chef a bot plays for someone, and how to take back your own.</summary>
        internal static void LateUpdate()
        {
            try
            {
                s_tagged.Clear();
                Played(s_tagged);
                Handover.Taken(s_tagged);
                if (s_tagged.Count == 0 && s_tags.Count == 0) return;
                s_untag.Clear();
                foreach (KeyValuePair<PlayerControls, TextMesh> t in s_tags) if (t.Key == null || t.Value == null || !s_tagged.Contains(t.Key)) s_untag.Add(t.Key);
                foreach (PlayerControls chef in s_untag)
                {
                    if (s_tags[chef] != null) UnityEngine.Object.Destroy(s_tags[chef].gameObject);
                    s_tags.Remove(chef);
                }
                Camera camera = Camera.main;
                if (camera == null) return;
                foreach (PlayerControls chef in s_tagged)
                {
                    TextMesh tag;
                    if (!s_tags.TryGetValue(chef, out tag)) s_tags[chef] = tag = NewTag(chef);
                    tag.transform.position = chef.transform.position + Vector3.up * 2f;
                    tag.transform.rotation = camera.transform.rotation;
                }
            }
            catch (Exception error) { Plugin.Fail("Tag", error); }
        }

        private static TextMesh NewTag(PlayerControls chef)
        {
            string text = Lang.T("BOT", "MÁY");
            if (s_away.Contains(chef.PlayerIDProvider.GetID())) text += "\n<size=30>" + Lang.T("Press any key to play", "Bấm phím bất kỳ để chơi") + "</size>";
            // The game's own menu font (its menus are loaded with every level).
            InGamePauseMenu menu = Resources.FindObjectsOfTypeAll<InGamePauseMenu>().FirstOrDefault(m => m.m_header != null && m.m_header.font != null && m.m_header.font.dynamic);
            Font font = menu != null ? menu.m_header.font : Resources.GetBuiltinResource<Font>("Arial.ttf");
            TextMesh front = TagText("ChefBots_Tag", font, TagColour, text);
            TextMesh shadow = TagText("Shadow", font, Color.black, text);
            shadow.transform.SetParent(front.transform, false);
            shadow.transform.localPosition = new Vector3(0.03f, -0.03f, 0.01f);
            shadow.GetComponent<MeshRenderer>().sortingOrder = -1;
            return front;
        }

        private static TextMesh TagText(string name, Font font, Color colour, string text)
        {
            TextMesh mesh = new GameObject(name).AddComponent<TextMesh>();
            mesh.font = font;
            mesh.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            mesh.fontSize = 48;
            mesh.characterSize = 0.08f;
            mesh.anchor = TextAnchor.LowerCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = colour;
            mesh.text = text;
            return mesh;
        }
    }

    /// <summary>In the pause menu of a level, each player's emote button (as on SlotPicker's spot screen) lets a bot play for
    /// them at once, whoever opened the menu; a line at the bottom right shows it, for each kind of device in use.</summary>
    [HarmonyPatch(typeof(InGamePauseMenu), "Show")]
    internal static class PauseKey
    {
        private static readonly Dictionary<PlayerInputLookup.Player, ILogicalButton> s_buttons = new Dictionary<PlayerInputLookup.Player, ILogicalButton>();
        private static readonly HashSet<PlayerInputLookup.Player> s_pressed = new HashSet<PlayerInputLookup.Player>();
        private static GameObject s_hint;

        private static void Postfix(InGamePauseMenu __instance, bool __result)
        {
            if (!__result) return;
            try { Show(__instance); }
            catch (Exception error) { Plugin.Fail("PauseKey", error); }
        }

        private static void Show(InGamePauseMenu menu)
        {
            Clear();
            foreach (PlayerInputLookup.Player p in Takeover.Players())
            {
                if (Takeover.Pressing(p)) Takeover.Back(p);   // opening the menu is a key press too
                if (!Takeover.CanLeave(p) || Takeover.IsAway(p)) continue;
                ILogicalButton button = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.Curse, p);
                button.JustPressed();   // held already: not a press here
                s_buttons[p] = button;
            }
            if (s_buttons.Count > 0) s_hint = Hint(menu);
        }

        private static void Clear()
        {
            s_buttons.Clear();
            s_pressed.Clear();
            if (s_hint != null) UnityEngine.Object.Destroy(s_hint);
            s_hint = null;
        }

        /// <summary>Every frame. Acts as the button is let go: still held as the menu closes, it would open the emote wheel.</summary>
        internal static void Poll()
        {
            if (s_buttons.Count == 0) return;
            T17InGameFlow flow = T17InGameFlow.Instance;
            if (flow == null || flow.m_Rootmenu.GetCurrentOpenMenu() == null) { Clear(); return; }
            bool here = flow.IsPauseMenuOpen() && !T17DialogBoxManager.HasAnyOpenDialogs();   // not in Controls or "Quit?"
            if (s_hint != null && s_hint.activeSelf != here) s_hint.SetActive(here);
            foreach (KeyValuePair<PlayerInputLookup.Player, ILogicalButton> b in s_buttons)
            {
                if (b.Value.JustPressed() && here) s_pressed.Add(b.Key);
                if (!s_pressed.Contains(b.Key) || b.Value.IsDown()) continue;
                s_pressed.Remove(b.Key);
                if (!here) continue;
                Takeover.Leave(b.Key);
                Clear();
                flow.RequestClosePauseMenu();
                return;
            }
        }

        private static GameObject Hint(InGamePauseMenu menu)
        {
            var hint = new GameObject("ChefBots_Hint", typeof(RectTransform));
            var rect = (RectTransform)hint.transform;
            rect.SetParent(menu.GetComponentInParent<Canvas>().transform, false);   // the menu's own canvas: it is drawn over the root one, and black bars cover the root's edges
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(0f, 48f);   // level with the game's own strip of buttons at the bottom left
            hint.AddComponent<Image>().color = new Color(0.2f, 0.42f, 0.55f, 1f);
            HorizontalLayoutGroup row = hint.AddComponent<HorizontalLayoutGroup>();
            row.padding = new RectOffset(24, 40, 4, 4);
            row.spacing = 12f;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            ContentSizeFitter fit = hint.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var shown = new HashSet<string>();   // two pads have the same button
            foreach (PlayerInputLookup.Player p in s_buttons.Keys) AddButton(rect, menu.m_header.font, p, shown);
            AddText(rect, menu.m_header.font, Lang.T("LET A BOT PLAY FOR ME", "ĐỂ MÁY CHƠI THAY"));
            foreach (Graphic g in hint.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
            return hint;
        }

        /// <summary>This player's emote button: the game's picture of it on a pad, the bound key's name on the keyboard.</summary>
        private static void AddButton(Transform row, Font font, PlayerInputLookup.Player player, HashSet<string> shown)
        {
            PlayerGameInput input = PlayerInputLookup.GetInputConfig().GetInputData(player);
            if (input == null) return;
            bool keyboard = KeyboardUtils.IsKeyboard(input);
            foreach (ControlPadInput.Button button in PlayerInputLookup.GetRealButtons(PlayerInputLookup.LogicalButtonID.Curse, input.Side))
            {
                List<InControl.Key> keys = keyboard ? PCPadInputProvider.GetBindings(button, input.Side != PadSide.Both) : null;
                if (keyboard && (keys == null || keys.Count == 0)) continue;
                if (keyboard)
                {
                    string key = keys[0].ToString();
                    if (key.Length > 1) key = Localization.Get("Text.ControlsMenu." + key.ToUpperInvariant(), new LocToken[0]);
                    if (shown.Add(key)) AddText(row, font, "[" + key + "]");
                    return;
                }
                Sprite icon = GameUtils.RequireManager<ControllerIconLookup>().GetIcon(button, ControllerIconLookup.IconContext.Bordered, ControllerIconLookup.DeviceContext.Pad);
                if (icon == null) continue;
                if (!shown.Add(icon.name)) return;
                Image image = new GameObject("Icon", typeof(RectTransform)).AddComponent<Image>();
                image.transform.SetParent(row, false);
                image.sprite = icon;
                image.preserveAspect = true;
                LayoutElement size = image.gameObject.AddComponent<LayoutElement>();
                size.preferredWidth = size.preferredHeight = 42f;
                return;
            }
        }

        private static void AddText(Transform row, Font font, string value)
        {
            Text text = new GameObject("Text", typeof(RectTransform)).AddComponent<Text>();
            text.transform.SetParent(row, false);
            text.font = font;
            text.fontSize = 32;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.text = value;
        }
    }
}
