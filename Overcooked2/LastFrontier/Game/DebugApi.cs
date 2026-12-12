using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using LastFrontier.Core;
using LastFrontier.Net;
using Team17.Online.Multiplayer.Messaging;
using UnityEngine;

namespace LastFrontier.Game
{
    /// <summary>
    /// Hooks for the in-game probe (called by reflection). Every method returns a short string,
    /// "ok ..." or "error: ...", and never throws. Chef numbers count the scene's chefs sorted by
    /// player ID, from 0.
    /// </summary>
    public static class DebugApi
    {
        public static string State()
        {
            return Safe("State", delegate
            {
                World w = Frontier.W;
                if (w == null) return "error: no world";
                return Json.Write(w) + "|rev=" + FrontierSync.Revision.ToString(CultureInfo.InvariantCulture) +
                    "|host=" + (FrontierSync.IsHost ? "true" : "false");
            });
        }

        /// <summary>
        /// The receive path online play depends on, checked on one machine: the live World is cut into real
        /// packets, and each is handed to the game's OnDataEvent through a delegate in the game's 1024-byte
        /// receive buffer, exactly as RelayNet delivers relayed data. Our prefix must take every packet and
        /// rebuild the identical World.
        /// </summary>
        public static string NetLoopback()
        {
            return Safe("NetLoopback", delegate
            {
                World w = Frontier.W;
                if (w == null) return "error: no world";
                if (!FrontierNet.Listening) return "error: not listening";
                string json = Json.Write(w);
                List<byte[]> packets = Pieces.Cut(Pieces.Snapshot, 0x7E57u, Encoding.UTF8.GetBytes(json));
                if (packets == null) return "error: world too big to send";
                foreach (byte[] p in packets)
                    if (p.Length > Pieces.MaxPacket) return "error: packet of " + p.Length + " bytes";

                var type = typeof(Team17.Online.SteamOnlineMultiplayerSessionTransportCoordinator);
                var transport = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(type);
                var method = HarmonyLib.AccessTools.Method(type, "OnDataEvent");
                var deliver = (Action<Steamworks.CSteamID, byte[], int>)Delegate.CreateDelegate(
                    typeof(Action<Steamworks.CSteamID, byte[], int>), transport, method);
                var sender = new Steamworks.CSteamID(0x0110000100000001UL);
                var buffer = new byte[Pieces.MaxPacket];
                FrontierNet.Drain();
                foreach (byte[] p in packets)
                {
                    Buffer.BlockCopy(p, 0, buffer, 0, p.Length);
                    deliver(sender, buffer, p.Length);
                }
                foreach (FrontierNet.Message m in FrontierNet.Drain())
                {
                    if (m.from != sender.m_SteamID || m.kind != Pieces.Snapshot) continue;
                    string back = Json.Write(Json.Read<World>(Encoding.UTF8.GetString(m.payload)));
                    return back == json
                        ? "ok loopback " + packets.Count + " packets, " + json.Length + " bytes"
                        : "error: rebuilt world differs";
                }
                return "error: the OnDataEvent prefix did not take the packets";
            });
        }

        private static object s_savedLanguage;
        private static bool s_languageSaved;

        /// <summary>Shows the mod in one of Lang.Codes ("restore" puts the player's choice back) and
        /// returns two sample texts in it.</summary>
        public static string Language(string code)
        {
            return Safe("Language", delegate
            {
                if (!s_languageSaved)
                {
                    s_savedLanguage = AppDomain.CurrentDomain.GetData(UI.Lang.Slot);
                    s_languageSaved = true;
                }
                if (code == "restore") AppDomain.CurrentDomain.SetData(UI.Lang.Slot, s_savedLanguage);
                else if (Array.IndexOf(UI.Lang.Codes, code) < 0) return "error: unknown language " + code;
                else AppDomain.CurrentDomain.SetData(UI.Lang.Slot, code);
                return "ok " + UI.Lang.Code + " " + UI.Lang.F("Day {0}", "Ngày {0}", 1) + " / " + Goods.Name("tomato");
            });
        }

        public static string Stations()
        {
            return Safe("Stations", delegate
            {
                var text = new StringBuilder();
                foreach (Marker m in Bind.All)
                {
                    if (m.station == null) continue;
                    Vector3 p = m.t.position;
                    if (text.Length > 0) text.Append(';');
                    text.Append(m.kind).Append(':').Append(m.id).Append('@')
                        .Append(p.x.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                        .Append(p.z.ToString("0.00", CultureInfo.InvariantCulture));
                }
                return text.Length > 0 ? text.ToString() : "error: no stations bound";
            });
        }

        public static string Give(int chef, string good)
        {
            return Safe("Give", delegate
            {
                string error = HostReady();
                if (error != null) return error;
                PlayerControls controls = Chef(chef);
                ServerPlayerAttachmentCarrier carrier = controls != null ? controls.GetComponent<ServerPlayerAttachmentCarrier>() : null;
                if (carrier == null) return "error: no chef " + chef;
                if (carrier.InspectCarriedItem() != null) return "error: hands full";
                GameObject item = Goods.Spawn(good, controls.transform.position + Vector3.up);
                if (item == null) return "error: no crate for " + good;
                carrier.CarryItem(item);
                Goods.Meta(item, new Lot { qty = 1, born = Frontier.W.minutes, quality = 1 });
                return "ok gave " + good;
            });
        }

        /// <summary>The held item's good and the mesh it is drawn with ("item_jar", "wheat_sheaf"... when restyled).</summary>
        public static string Held(int chef)
        {
            return Safe("Held", delegate
            {
                PlayerControls controls = Chef(chef);
                ServerPlayerAttachmentCarrier carrier = controls != null ? controls.GetComponent<ServerPlayerAttachmentCarrier>() : null;
                if (carrier == null) return "error: no chef " + chef;
                GameObject held = carrier.InspectCarriedItem();
                if (held == null) return "error: empty hands";
                string mesh = "-";   // the first filter that draws something (some items carry empty ones)
                foreach (MeshFilter f in held.GetComponentsInChildren<MeshFilter>(true))
                    if (f.sharedMesh != null) { mesh = f.sharedMesh.name; break; }
                return "ok held " + Goods.Of(held) + " mesh " + mesh;
            });
        }

        /// <summary>Every renderer of the held item: on/off, mesh, and each material with its shader and main texture.</summary>
        public static string HeldLook(int chef)
        {
            return Safe("HeldLook", delegate
            {
                PlayerControls controls = Chef(chef);
                ServerPlayerAttachmentCarrier carrier = controls != null ? controls.GetComponent<ServerPlayerAttachmentCarrier>() : null;
                if (carrier == null) return "error: no chef " + chef;
                GameObject held = carrier.InspectCarriedItem();
                if (held == null) return "error: empty hands";
                var text = new StringBuilder("ok " + held.name);
                foreach (Renderer r in held.GetComponentsInChildren<Renderer>(true))
                {
                    Mesh mesh = r is SkinnedMeshRenderer ? ((SkinnedMeshRenderer)r).sharedMesh : null;
                    if (mesh == null) { MeshFilter f = r.GetComponent<MeshFilter>(); if (f != null) mesh = f.sharedMesh; }
                    text.Append(" | ").Append(r.GetType().Name).Append(' ').Append(r.name).Append(r.enabled && r.gameObject.activeInHierarchy ? " on" : " off")
                        .Append(" mesh=").Append(mesh != null ? mesh.name + (mesh.colors32 != null && mesh.colors32.Length > 0 ? "+vc" : "") : "-");
                    foreach (Material m in r.sharedMaterials)
                    {
                        if (m == null) { text.Append(" mat=null"); continue; }
                        Texture tex = m.HasProperty("_DiffuseMap") ? m.GetTexture("_DiffuseMap") : m.HasProperty("_MainTex") ? m.mainTexture : null;
                        text.Append(" mat=").Append(m.name).Append('/').Append(m.shader != null ? m.shader.name : "?")
                            .Append(" tex=").Append(tex != null ? tex.name : "-");
                    }
                }
                return text.ToString();
            });
        }

        /// <summary>Chops per slice for the held item and the game's shared count (base game: 5 for a lone co-op player).</summary>
        public static string Chops(int chef)
        {
            return Safe("Chops", delegate
            {
                PlayerControls controls = Chef(chef);
                ServerPlayerAttachmentCarrier carrier = controls != null ? controls.GetComponent<ServerPlayerAttachmentCarrier>() : null;
                if (carrier == null) return "error: no chef " + chef;
                GameObject held = carrier.InspectCarriedItem();
                WorkableItem work = held != null ? held.GetComponent<WorkableItem>() : null;
                if (work == null) return "error: not holding a choppable item";
                return "ok users=" + Team17.Online.ServerUserSystem.m_Users.Count + " item=" + work.GetChopTimeMultiplier(Team17.Online.ServerUserSystem.m_Users.Count)
                    + " shared=" + GameUtils.GetWorkableChopsPerSlice();
            });
        }

        public static string PlaceOn(int chef, string kind, string id)
        {
            return Safe("PlaceOn", delegate
            {
                string error = HostReady();
                if (error != null) return error;
                PlayerControls controls = Chef(chef);
                ServerPlayerAttachmentCarrier carrier = controls != null ? controls.GetComponent<ServerPlayerAttachmentCarrier>() : null;
                if (carrier == null) return "error: no chef " + chef;
                GameObject held = carrier.InspectCarriedItem();
                if (held == null) return "error: empty hands";
                Marker m = Bind.Find(kind, id);
                if (m == null || m.station == null) return "error: no station " + kind + "|" + id;
                GameObject target = PlacementTarget(m.station);
                if (target == null) return "error: " + kind + "|" + id + " takes nothing";
                string what = Describe(held);
                PlayerControlsHelper.PlaceHeldItem_Server(controls, target);
                return carrier.InspectCarriedItem() == held ? "refused " + what : "ok placed " + what;
            });
        }

        public static string PickFrom(int chef, string kind, string id)
        {
            return Safe("PickFrom", delegate
            {
                string error = HostReady();
                if (error != null) return error;
                PlayerControls controls = Chef(chef);
                ServerPlayerAttachmentCarrier carrier = controls != null ? controls.GetComponent<ServerPlayerAttachmentCarrier>() : null;
                if (carrier == null) return "error: no chef " + chef;
                if (carrier.InspectCarriedItem() != null) return "error: hands full";
                Marker m = Bind.Find(kind, id);
                if (m == null || m.station == null) return "error: no station " + kind + "|" + id;
                IHandlePickup handler = PickupHandler(m.station);
                if (handler == null) return "error: " + kind + "|" + id + " gives nothing";
                if (!handler.CanHandlePickup(carrier)) return "refused";
                handler.HandlePickup(carrier, Vector2.zero);
                GameObject got = carrier.InspectCarriedItem();
                return got != null ? "ok took " + Describe(got) : "error: nothing taken";
            });
        }

        public static string Advance(double minutes)
        {
            return Safe("Advance", delegate
            {
                string error = HostReady();
                if (error != null) return error;
                if (double.IsNaN(minutes) || minutes <= 0 || minutes > 100000) return "error: minutes out of range";
                World w = Frontier.W;
                double rate = Frontier.RealSecondsPerMinute;
                for (double left = minutes; left > 0; left -= 5)
                    Sim.Tick(w, Math.Min(5, left), rate);
                LastFrontier.Game.Stations.Reconcile();
                FrontierSync.Commit();
                return "ok day=" + Sim.Day(w).ToString(CultureInfo.InvariantCulture) + " " +
                    Sim.Hour(w).ToString("00", CultureInfo.InvariantCulture) + ":" + Sim.Minute(w).ToString("00", CultureInfo.InvariantCulture);
            });
        }

        /// <summary>Main menu: writes a fresh campaign into slot 1, so its slot asks Continue or New campaign.</summary>
        public static string MenuSave()
        {
            return Safe("MenuSave", delegate
            {
                FrontierStore.Slot = 1;
                return FrontierStore.Save(Sim.New("menu-probe", 1)) && FrontierStore.Exists() ? "ok saved" : "error: not saved";
            });
        }

        /// <summary>Main menu: what the save-slot screen shows, and whether it is ours.</summary>
        public static string MenuScreen()
        {
            return Safe("MenuScreen", delegate
            {
                SelectSaveDialog shown = null;
                foreach (SelectSaveDialog d in UnityEngine.Object.FindObjectsOfType<SelectSaveDialog>()) if (d.gameObject.activeInHierarchy) shown = d;
                var sb = new StringBuilder("ok slotScreen=" + (shown != null) + " ours=" + SlotScreen.Active + " new=" + SlotScreen.NewCampaign);
                SaveSlotElement[] all = SlotScreen.Elements(shown);
                if (all == null) return sb.ToString();
                var header = HarmonyLib.Traverse.Create(shown).Field("m_header").GetValue<T17Text>();
                if (header != null) sb.Append(" header=\"").Append(header.text).Append('"');
                for (int i = 0; i < all.Length; i++)
                {
                    var t = HarmonyLib.Traverse.Create(all[i]);
                    var valid = t.Field("m_validSaveSlot").GetValue<GameObject>();
                    var corrupt = t.Field("m_corruptSaveSlot").GetValue<GameObject>();
                    sb.Append(" | ").Append(i + 1).Append(':');
                    if (valid != null && valid.activeSelf)
                        sb.Append("used \"").Append(t.Field("m_levelName").GetValue<T17Text>().text).Append("\" ")
                            .Append(t.Field("m_starCount").GetValue<T17Text>().text);
                    else sb.Append(corrupt != null && corrupt.activeSelf ? "corrupt" : "empty");
                    if (valid != null)
                        foreach (UnityEngine.UI.Image image in valid.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                            if (image.name == "Star") sb.Append(" star=").Append(image.sprite != null ? image.sprite.name : "none");
                }
                return sb.ToString();
            });
        }

        /// <summary>Main menu: presses slot n (1-3) on the save-slot screen, as its button would.</summary>
        public static string MenuPick(int n)
        {
            return Safe("MenuPick", delegate
            {
                SelectSaveDialog shown = null;
                foreach (SelectSaveDialog d in UnityEngine.Object.FindObjectsOfType<SelectSaveDialog>()) if (d.gameObject.activeInHierarchy) shown = d;
                SaveSlotElement[] all = SlotScreen.Elements(shown);
                if (all == null || n < 1 || n > all.Length) return "error: no slot " + n + " on screen";
                all[n - 1].OnSlotClicked();
                return "ok slot=" + FrontierStore.Slot + " exists=" + FrontierStore.Exists() + " anyDialog=" + T17DialogBoxManager.HasAnyOpenDialogs();
            });
        }

        /// <summary>Main menu: Story's own Load Game (the game's slots must look as the game draws them).</summary>
        public static string MenuStoryLoad()
        {
            return Safe("MenuStoryLoad", delegate
            {
                foreach (FrontendCampaignTabOptions tab in UnityEngine.Object.FindObjectsOfType<FrontendCampaignTabOptions>())
                    if (tab.gameObject.activeInHierarchy) { tab.OnLoadGameClicked(null); return "ok ours=" + SlotScreen.Active; }
                return "error: no Story tab on screen";
            });
        }

        /// <summary>Main menu: Back on the save-slot screen.</summary>
        public static string MenuBack()
        {
            return Safe("MenuBack", delegate
            {
                foreach (SelectSaveDialog d in UnityEngine.Object.FindObjectsOfType<SelectSaveDialog>())
                    if (d.gameObject.activeInHierarchy) d.Close();
                return "ok ours=" + SlotScreen.Active;
            });
        }

        /// <summary>Main menu: the campaign in the current slot and how many campaigns New campaign has put aside.</summary>
        public static string MenuStore()
        {
            return Safe("MenuStore", delegate
            {
                string dir = System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "lastfrontier");
                int old = System.IO.Directory.Exists(dir) ? System.IO.Directory.GetDirectories(dir, "old-*").Length : 0;
                return "ok saveLeft=" + FrontierStore.Exists() + " oldFolders=" + old + " slot=" + FrontierStore.Slot;
            });
        }

        /// <summary>Main menu: presses LAST FRONTIER in the Story list (as a pad would) and reports what opened.</summary>
        public static string MenuClick()
        {
            return Safe("MenuClick", delegate
            {
                GameObject entry = null;
                foreach (UnityEngine.UI.Button b in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Button>())
                    if (b.name == "LastFrontier_Mode" && b.gameObject.activeInHierarchy) entry = b.gameObject;
                if (entry == null) return "error: no LAST FRONTIER entry on screen";
                entry.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                bool slots = false;
                foreach (SelectSaveDialog d in UnityEngine.Object.FindObjectsOfType<SelectSaveDialog>()) slots |= d.gameObject.activeInHierarchy;
                return "ok gameSlotDialog=" + slots + " anyDialog=" + T17DialogBoxManager.HasAnyOpenDialogs();
            });
        }

        /// <summary>Main menu: presses button n of the open dialog: 1 = Continue (or New campaign when it is alone) /
        /// Confirm, 2 = New campaign, 3 = Back / Cancel.</summary>
        public static string MenuSlot(int n)
        {
            return Safe("MenuSlot", delegate
            {
                T17DialogBox open = null;
                foreach (T17DialogBox d in UnityEngine.Object.FindObjectsOfType<T17DialogBox>()) if (d.IsActive) open = d;
                if (open == null) return "error: no open dialog";
                if (n == 1) open.Confirm();
                else if (n == 2) open.Decline();
                else if (n == 3) open.Cancel();
                else return "error: no button " + n;
                return "ok slot=" + FrontierStore.Slot + " exists=" + FrontierStore.Exists() + " anyDialog=" + T17DialogBoxManager.HasAnyOpenDialogs()
                    + " slotScreen=" + SlotScreen.Active;
            });
        }

        /// <summary>Advances to the next hh:00 (the probe cannot know the clock ahead).</summary>
        public static string AdvanceTo(int hour)
        {
            World w = Frontier.W;
            if (w == null || hour < 0 || hour > 23) return "error: bad hour";
            int left = ((hour * 60 - Sim.Hour(w) * 60 - Sim.Minute(w)) % 1440 + 1440) % 1440;
            return left == 0 ? "ok already" : Advance(left);
        }

        /// <summary>Adds coins (the probe's shortcut to the upgrades).</summary>
        public static string Coins(int n)
        {
            return Safe("Coins", delegate
            {
                string error = HostReady();
                if (error != null) return error;
                if (n < 0 || n > 100000) return "error: out of range";
                Frontier.W.coins += n;
                FrontierSync.Commit();
                return "ok coins=" + Frontier.W.coins.ToString(CultureInfo.InvariantCulture);
            });
        }

        /// <summary>Fixes the weather for the rest of the run (probe steps must not depend on a rain roll).</summary>
        public static string Weather(string kind)
        {
            return Safe("Weather", delegate
            {
                string error = HostReady();
                if (error != null) return error;
                if (kind != "sun" && kind != "cloud" && kind != "rain" && kind != "storm") return "error: unknown weather " + kind;
                World w = Frontier.W;
                w.weather = w.forecast = kind;
                w.weatherUntil = w.minutes + 1e7;
                FrontierSync.Commit();
                return "ok weather=" + kind;
            });
        }

        public static string TravelTo(string place) { return TravelTo(place, 0); }

        /// <summary>Chef n uses a road sign to a place: alone with ChefCam on every PC, else with the team.</summary>
        public static string TravelTo(string place, int chef)
        {
            return Safe("TravelTo", delegate
            {
                string error = HostReady();
                if (error != null) return error;
                PlayerControls controls = Chef(chef);
                if (controls == null) return "error: no chef " + chef;
                return Journey.Go(place, EntitySerialisationRegistry.GetId(controls.gameObject), Who(controls))
                    ? "ok travelling to " + place + (Split.Allowed ? " alone" : " with the team") : "refused " + Journey.Refusal;
            });
        }

        /// <summary>Host: drops chef n into the nearest water of its place (to test where it respawns).</summary>
        public static string Drown(int chef)
        {
            return Safe("Drown", delegate
            {
                string error = HostReady();
                if (error != null) return error;
                PlayerControls controls = Chef(chef);
                if (controls == null) return "error: no chef " + chef;
                string place = LastFrontier.Game.Where.OfChef(controls);
                Marker best = null;
                foreach (Marker m in Bind.OfKind("water"))
                    if (LastFrontier.Game.Where.Of(m.t.position) == place
                        && (best == null || (m.t.position - controls.transform.position).sqrMagnitude < (best.t.position - controls.transform.position).sqrMagnitude))
                        best = m;
                if (best == null) return "error: no water in " + place;
                Journey.Move(controls, best.t.position + Vector3.up * 0.5f);
                return "ok dropped into water in " + place;
            });
        }

        /// <summary>The place chef n stands in.</summary>
        public static string Where(int chef)
        {
            return Safe("Where", delegate
            {
                PlayerControls controls = Chef(chef);
                if (controls == null) return "error: no chef " + chef;
                return "ok place=" + LastFrontier.Game.Where.OfChef(controls);
            });
        }

        /// <summary>Chef n's ground position (x,z to 0.1 m) and its respawn point.</summary>
        public static string Pos(int chef)
        {
            return Safe("Pos", delegate
            {
                PlayerControls controls = Chef(chef);
                if (controls == null) return "error: no chef " + chef;
                PlayerRespawnBehaviour r = controls.GetComponent<PlayerRespawnBehaviour>();
                Vector3 p = controls.transform.position;
                Vector3 s = r == null ? Vector3.zero : r.m_startParent != null ? r.m_startParent.TransformPoint(r.m_startLocation) : r.m_startLocation;
                return string.Format(CultureInfo.InvariantCulture, "ok at={0:0.0},{1:0.0} spawn={2:0.0},{3:0.0}", p.x, p.z, s.x, s.z);
            });
        }

        /// <summary>Every root canvas: name, mode, sorting order; "*" marks the one holding the order tickets.</summary>
        public static string Canvases()
        {
            return Safe("Canvases", delegate
            {
                RecipeFlowGUI tickets = UnityEngine.Object.FindObjectOfType<RecipeFlowGUI>();
                Canvas ticketRoot = null;
                if (tickets != null)
                {
                    Canvas c = tickets.GetComponentInParent<Canvas>();
                    if (c != null) ticketRoot = c.rootCanvas;
                }
                var text = new StringBuilder("ok");
                foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                {
                    if (c == null || !c.isRootCanvas || !c.enabled || !c.gameObject.activeInHierarchy) continue;
                    text.Append(" | ").Append(c == ticketRoot ? "*" : "").Append(c.name).Append(' ').Append(c.renderMode)
                        .Append(' ').Append(c.sortingOrder.ToString(CultureInfo.InvariantCulture));
                }
                return text.ToString();
            });
        }

        /// <summary>The pass gets the first open order's own dish through the game's FoodDelivered, so the
        /// game's order matching, tip and our payment run; only the chopping and plating are skipped.</summary>
        public static string Serve() { return Serve("homestead"); }

        /// <summary>The same at the pass of a place (the festival kitchen has its own).</summary>
        public static string Serve(string place)
        {
            return Safe("Serve", delegate
            {
                string error = HostReady();
                if (error != null) return error;
                var flow = UnityEngine.Object.FindObjectOfType<ServerKitchenFlowControllerBase>();
                ServerPlateStation pass = null;
                foreach (ServerPlateStation p in UnityEngine.Object.FindObjectsOfType<ServerPlateStation>())
                    if (LastFrontier.Game.Where.Of(p.transform.position) == place) pass = p;
                ServerOrderControllerBase orders = Orders.Controller();
                var active = orders != null ? Orders.ActiveField.GetValue(orders) as List<OrderController.ServerOrderData> : null;
                if (flow == null || pass == null) return "error: no kitchen";
                if (active == null || active.Count == 0 || active[0].RecipeListEntry == null) return "error: no order";
                OrderDefinitionNode order = active[0].RecipeListEntry.m_order;
                int before = Frontier.W.coins;
                flow.FoodDelivered(order.Simpilfy(), order.m_platingStep, pass);
                int paid = Frontier.W.coins - before;
                return paid > 0 ? "ok served " + order.name + " +" + paid : "refused " + order.name;
            });
        }

        /// <summary>The open orders as dish:customer:lifetime, and the cap on orders at once.</summary>
        public static string Tickets()
        {
            return Safe("Tickets", delegate
            {
                string error = HostReady();
                if (error != null) return error;
                ServerOrderControllerBase orders = Orders.Controller();
                var active = orders != null ? Orders.ActiveField.GetValue(orders) as List<OrderController.ServerOrderData> : null;
                if (active == null) return "error: no orders";
                var parts = new List<string>();
                foreach (var o in active)
                {
                    DishDef d = o.RecipeListEntry != null && o.RecipeListEntry.m_order != null ? Defs.DishByRecipe(o.RecipeListEntry.m_order.name) : null;
                    parts.Add((d != null ? d.id : "?") + ":" + o.Lifetime.ToString("0", CultureInfo.InvariantCulture));
                }
                var max = HarmonyLib.AccessTools.Field(typeof(ServerOrderControllerBase), "m_maxOrdersAllowed");
                return "ok max=" + (max != null ? max.GetValue(orders) : "?") + " orders=" + string.Join(",", parts.ToArray()) + " customers=" + Orders.Seated();
            });
        }

        /// <summary>One unit of the accepted contract's good onto the contract board (one a frame: the board clears next frame).</summary>
        public static string ContractOne(int chef)
        {
            return Safe("ContractOne", delegate
            {
                string error = HostReady();
                if (error != null) return error;
                Contract c = Frontier.W.contract;
                if (c == null || !c.accepted) return "ok none";
                string good = c.good;
                string gave = Give(chef, good);
                if (!gave.StartsWith("ok")) return gave;
                string placed = PlaceOn(chef, "contract", "merchant");
                if (!placed.StartsWith("ok")) return placed;
                Contract after = Frontier.W.contract;
                return after == null || !after.accepted ? "ok done " + good : "ok delivered " + after.done + "/" + after.qty;
            });
        }

        /// <summary>Stands a chef beside a station: on the homestead the first open tile next to it (south first), elsewhere
        /// just south (the camera follows the chef: the probe's way to frame a shot).</summary>
        public static string MoveTo(int chef, string kind, string id)
        {
            return Safe("MoveTo", delegate
            {
                string error = HostReady();
                if (error != null) return error;
                PlayerControls controls = Chef(chef);
                if (controls == null) return "error: no chef " + chef;
                Marker m = Bind.Find(kind, id);
                Transform at = m != null ? (m.station != null ? m.station.transform : m.t) : null;
                if (at == null) return "error: no station " + kind + "|" + id;
                Vector3 to;
                if (!Rearrange.Beside(Frontier.W, at.position, out to)) to = at.position + new Vector3(0f, 0f, -1.2f);
                Rigidbody body = controls.GetComponent<Rigidbody>();
                if (body != null) body.position = to;
                controls.transform.position = to;
                return "ok moved";
            });
        }

        /// <summary>Puts n units of a good straight into a storage (the probe's shortcut to the woodpile).</summary>
        public static string Deposit(string loc, string good, int n)
        {
            return Safe("Deposit", delegate
            {
                string error = HostReady();
                if (error != null) return error;
                if (n < 1 || n > 1000 || Defs.Good(good) == null) return "error: bad deposit";
                Stocks.Deposit(Frontier.W, loc, good, new Lot { qty = n, born = Frontier.W.minutes });
                FrontierSync.Commit();
                return "ok " + loc + "." + good + "=" + Stocks.Count(Frontier.W, loc, good);
            });
        }

        /// <summary>The flood wall at the bridge: whether it exists and is up, and whether it blocks (a collider is on).</summary>
        public static string Bridge()
        {
            return Safe("Bridge", delegate
            {
                GameObject flood = GameObject.Find("LF_Flood");
                Collider c = flood != null ? flood.GetComponent<Collider>() : null;
                return "ok flooded=" + (Hazards.Flooded(Frontier.W) ? "true" : "false") + " wall=" + (flood != null && flood.activeInHierarchy && c != null && c.enabled ? "up" : "down");
            });
        }

        /// <summary>Sets the reputation (the probe's shortcut to the food critic).</summary>
        public static string Reputation(int n)
        {
            return Safe("Reputation", delegate
            {
                string error = HostReady();
                if (error != null) return error;
                if (n < 0 || n > Defs.ReputationMax) return "error: out of range";
                Frontier.W.reputation = n;
                FrontierSync.Commit();
                return "ok reputation=" + n.ToString(CultureInfo.InvariantCulture);
            });
        }

        /// <summary>The first open order runs out of time on the next frame (the game's own expiry runs).</summary>
        public static string Expire()
        {
            return Safe("Expire", delegate
            {
                string error = HostReady();
                if (error != null) return error;
                ServerOrderControllerBase orders = Orders.Controller();
                var active = orders != null ? Orders.ActiveField.GetValue(orders) as List<OrderController.ServerOrderData> : null;
                if (active == null || active.Count == 0) return "error: no order";
                active[0].Remaining = 0.01f;
                return "ok expiring";
            });
        }

        public static string Save()
        {
            return Safe("Save", delegate
            {
                string error = HostReady();
                if (error != null) return error;
                return Frontier.Save() ? "ok saved" : "error: save failed";
            });
        }

        /// <summary>Jumps the campaign to chapter n (5 invites to the festival as reaching it would).</summary>
        public static string Chapter(int n)
        {
            return Safe("Chapter", delegate
            {
                string error = HostReady();
                if (error != null) return error;
                if (n < 1 || n > Defs.Chapters.Count + 1) return "error: no chapter " + n;
                World w = Frontier.W;
                w.chapter = n;
                FeedLog.Push(w, "chapter", "", "", "", n);
                if (n == Defs.FestivalChapter && w.festivalDay == 0) Festival.Invite(w, Sim.Day(w) + Defs.FestivalNotice);
                FrontierSync.Commit();
                return "ok chapter=" + n;
            });
        }

        /// <summary>The chapter's goals as icon:have/need.</summary>
        public static string Goals()
        {
            return Safe("Goals", delegate
            {
                World w = Frontier.W;
                if (w == null) return "error: not running";
                ChapterDef c = Defs.Chapter(w.chapter);
                if (c == null) return "ok complete";
                var parts = new List<string>();
                foreach (GoalDef g in c.goals) parts.Add(g.icon + ":" + Campaign.Have(w, g) + "/" + g.need);
                return "ok chapter=" + w.chapter + " " + string.Join(" ", parts.ToArray());
            });
        }

        /// <summary>The tutorial on this machine: "ok step=id i/n look=topic shown=bool title=...".</summary>
        public static string Tutorial()
        {
            return Safe("Tutorial", delegate { return "ok " + LastFrontier.UI.Tutorial.State(); });
        }

        /// <summary>Marks the running tutorial step done (for steps only a real press or walk ends).</summary>
        public static string TutorialNext()
        {
            return Safe("TutorialNext", delegate
            {
                LastFrontier.UI.Tutorial.Next();
                return "ok " + LastFrontier.UI.Tutorial.State();
            });
        }

        /// <summary>Skips the tutorial, or starts it again (restart=1).</summary>
        public static string TutorialSkip(int restart)
        {
            return Safe("TutorialSkip", delegate
            {
                if (restart != 0) LastFrontier.UI.Tutorial.Restart();
                else LastFrontier.UI.Tutorial.Skip();
                return "ok " + LastFrontier.UI.Tutorial.State();
            });
        }

        /// <summary>Opens a guide topic's "show me" on this machine.</summary>
        public static string TutorialLook(string topic)
        {
            return Safe("TutorialLook", delegate
            {
                LastFrontier.UI.Tutorial.Look(topic, true);
                return "ok " + LastFrontier.UI.Tutorial.State();
            });
        }

        /// <summary>Announces an event for in-days days from today (0 = it runs now).</summary>
        public static string Event(string kind, string good, int inDays)
        {
            return Safe("Event", delegate
            {
                string error = HostReady();
                if (error != null) return error;
                if (Array.IndexOf(Defs.EventKinds, kind) < 0 || inDays < 0 || inDays > 3) return "error: bad event";
                World w = Frontier.W;
                Events.Schedule(w, kind, good == "-" ? "" : good, Sim.Day(w) + inDays);
                LastFrontier.Game.Stations.Reconcile();
                FrontierSync.Commit();
                Core.Event e = Events.Coming(w, kind);
                return e != null ? "ok event " + kind + (string.IsNullOrEmpty(e.good) ? "" : " " + e.good) + " day " + e.day : "error: not scheduled";
            });
        }

        /// <summary>A catering offer on the board now (chapter rules aside).</summary>
        public static string CateringOffer()
        {
            return Safe("CateringOffer", delegate
            {
                string error = HostReady();
                if (error != null) return error;
                World w = Frontier.W;
                w.catering = null;
                Caterings.Offer(w);
                FrontierSync.Commit();
                if (w.catering == null) return "error: no offer";
                var parts = new List<string>();
                foreach (Part p in w.catering.parts) parts.Add(p.dish + "x" + p.qty);
                return "ok offer " + string.Join(",", parts.ToArray()) + " reward=" + w.catering.reward;
            });
        }

        /// <summary>The festival is today, with this many dishes to serve.</summary>
        public static string FestivalToday(int target)
        {
            return Safe("FestivalToday", delegate
            {
                string error = HostReady();
                if (error != null) return error;
                if (target < 1 || target > 100) return "error: bad target";
                World w = Frontier.W;
                Festival.Invite(w, Sim.Day(w));
                w.festivalTarget = target;
                FrontierSync.Commit();
                return "ok festival day " + w.festivalDay + " target " + target;
            });
        }

        public static string Use(int chef, string kind, string id)
        {
            return Safe("Use", delegate
            {
                if (!Frontier.Running) return "error: not running";
                PlayerControls controls = Chef(chef);
                if (controls == null) return "error: no chef " + chef;
                // Upgrades and goods are bought at the two stores: "upgrade <id>", "buy <good>"; a dish goes on or off at the menu board: "menu <dish>".
                string at = kind == "upgrade" ? "store|upgrades" : kind == "buy" ? "store|goods" : kind == "menu" ? "menu|board" : kind + "|" + id;
                if (Bind.Find(at.Split('|')[0], at.Substring(at.IndexOf('|') + 1)) == null) return "error: no station " + at;
                var op = new Op { who = Who(controls) };
                if (kind == "sign")
                {
                    op.kind = "open";
                    op.a = id;
                    op.n = Frontier.W.restaurantOpen ? 0 : 1;
                }
                else if (kind == "travel")
                {
                    op.kind = "travel";
                    op.a = id;
                    op.n = (int)EntitySerialisationRegistry.GetId(controls.gameObject);
                }
                else if (kind == "upgrade" || kind == "buy")
                {
                    op.kind = kind;
                    op.a = id;
                }
                else if (kind == "work")
                {
                    // As the station's own prompt: a broken work is repaired, an animal's pen is tended.
                    op.kind = Events.Broken(Frontier.W, id) ? "repair" : "tend";
                    op.a = id;
                }
                else if (kind == "catering") op.kind = "catering";
                else if (kind == "menu")
                {
                    op.kind = "menu";
                    op.a = id;
                }
                else if (kind == "contract") op.kind = "contract";
                else if (kind == "landmark")
                {
                    op.kind = "discover";
                    op.a = id;
                }
                else if (kind == "plot")
                {
                    op.kind = "water";
                    op.a = LastFrontier.Game.Where.OfChef(controls) + "." + id;
                }
                else return "error: nothing to use on " + kind;
                // The host runs it as its own request would be run; a client sends it.
                if (FrontierSync.IsHost) return LastFrontier.Game.Stations.HandleOp(op) ? "ok " + op.kind : "refused " + op.kind;
                FrontierSync.Request(op);
                return "ok requested " + op.kind;
            });
        }

        /// <summary>Opens a store panel for chef's seat, as USE at it would: goods, upgrades, or an upgrade id's confirm question.</summary>
        public static string OpenStore(int chef, string which)
        {
            return Safe("OpenStore", delegate
            {
                if (!Frontier.Running) return "error: not running";
                PlayerControls controls = Chef(chef);
                PlayerIDProvider id = controls != null ? controls.GetComponent<PlayerIDProvider>() : null;
                if (id == null) return "error: no chef " + chef;
                int seat = (int)id.GetID();
                LastFrontier.UI.Prompt.Close(seat);
                string who = Players.LocalKey(seat) ?? "";
                if (which == "goods") Store.OpenGoods(seat, who, -1);
                else if (which == "upgrades") Store.OpenUpgrades(seat, who);
                else if (Defs.Upgrade(which) != null) Store.Confirm(seat, who, which);
                else return "error: unknown " + which;
                return LastFrontier.UI.Prompt.IsOpen ? "ok open " + which : "refused " + which;
            });
        }

        /// <summary>Opens the menu board's dialog for chef's seat, as USE at it would, on that dish's card ("-" = the first).</summary>
        public static string OpenMenu(int chef, string dish)
        {
            return Safe("OpenMenu", delegate
            {
                if (!Frontier.Running) return "error: not running";
                PlayerControls controls = Chef(chef);
                PlayerIDProvider id = controls != null ? controls.GetComponent<PlayerIDProvider>() : null;
                if (id == null) return "error: no chef " + chef;
                int seat = (int)id.GetID();
                LastFrontier.UI.Prompt.Close(seat);
                MenuBoard.Open(seat, Players.LocalKey(seat) ?? "", dish == "-" ? null : dish);
                return LastFrontier.UI.Prompt.IsOpen ? "ok open menu" : "refused menu";
            });
        }

        /// <summary>Layout mode on (1) or off (0), as the builder's row asks for it.</summary>
        public static string LayoutMode(int on)
        {
            return Safe("LayoutMode", delegate
            {
                string error = HostReady();
                if (error != null) return error;
                return Rearrange.HandleOp(Frontier.W, new Op { kind = "layout", n = on }) ? "ok layout=" + on : "refused layout";
            });
        }

        /// <summary>Moves the unit standing on (fc,fr) to (c,r) turned q, as a chef putting it down would: "ok" or the refusal.
        /// Units are found by tile: kitchen names hold spaces the probe would split.</summary>
        public static string MoveUnit(int fc, int fr, int c, int r, int q)
        {
            return Safe("MoveUnit", delegate
            {
                string error = HostReady();
                if (error != null) return error;
                World w = Frontier.W;
                string key = Rearrange.At(w, fc, fr);
                if (key == null) return "error: no unit at " + fc + "," + fr;
                string why = Rearrange.Why(w, key, c, r, q);
                if (why != null) return why;
                Place from = Layout.Where(w, Rearrange.Units.Find(u => u.key == key));
                var op = new Op { kind = "place", a = key, b = string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4}", from.c, from.r, c, r, q) };
                return Rearrange.HandleOp(w, op) ? "ok" : "refused";
            });
        }

        /// <summary>Every movable unit where the World has it: "key@c,r,q;..."</summary>
        public static string Units()
        {
            return Safe("Units", delegate
            {
                if (!Rearrange.On || Frontier.W == null) return "error: layout off";
                var text = new StringBuilder();
                foreach (Unit u in Rearrange.Units)
                {
                    Place p = Layout.Where(Frontier.W, u);
                    text.Append(u.key).Append('@').Append(p.c).Append(',').Append(p.r).Append(',').Append(p.q).Append(';');
                }
                return text.ToString();
            });
        }

        /// <summary>Probe.cs GRID: each station must hold the grid cell it stands on, or chefs cannot use it. "ok total=N bad=M ..."</summary>
        public static string Grid()
        {
            return Safe("Grid", delegate
            {
                int total = 0, bad = 0;
                var text = new StringBuilder();
                foreach (StaticGridLocation g in UnityEngine.Object.FindObjectsOfType<StaticGridLocation>())
                {
                    total++;
                    GridManager gm = g.AccessGridManager;
                    GridIndex reg = g.GridIndex;
                    GridIndex real = gm != null ? gm.GetUnclampedGridLocationFromPos(g.transform.position) : reg;
                    if (gm != null && g.IsGridOccupant() && reg.X == real.X && reg.Z == real.Z) continue;
                    bad++;
                    if (bad <= 5) text.Append(' ').Append(g.transform.parent != null ? g.transform.parent.name : g.name).Append(" reg=").Append(reg.X).Append(',').Append(reg.Z)
                        .Append(" real=").Append(real.X).Append(',').Append(real.Z);
                }
                return "ok total=" + total + " bad=" + bad + text;
            });
        }

        /// <summary>Live network entities (the game allows 1022), the smoothed frame time in ms, and on the host the loose
        /// items the level's cap counts (120 for every place together).</summary>
        public static string Entities()
        {
            return Safe("Entities", delegate
            {
                var cap = UnityEngine.Object.FindObjectOfType<ServerLimitedQuantityItemManager>();
                var items = cap != null ? HarmonyLib.Traverse.Create(cap).Field("m_AllObjects").GetValue() as FastList<ServerLimitedQuantityItem> : null;
                return "ok entities=" + EntitySerialisationRegistry.m_Entities.Count
                    + " ms=" + (Time.smoothDeltaTime * 1000f).ToString("0.0", CultureInfo.InvariantCulture)
                    + " items=" + (items != null ? items.Count.ToString(CultureInfo.InvariantCulture) : "?");
            });
        }

        /// <summary>The scenery ring's numbers in chef 0's place (build count, vertices, renderers, ms, budget).</summary>
        public static string Scenery()
        {
            return Safe("Scenery", delegate { return LastFrontier.Art.Scenery.Stats(LastFrontier.Game.Where.OfChef(Chef(0))); });
        }

        private static GameObject s_debugCam;

        /// <summary>Shows the map from a camera of its own at the game camera's angle and far distance (56 m), aimed at a
        /// corner or side of chef 0's place (nw n ne e se s sw w, or c for the centre). The game's follow camera keeps running underneath.</summary>
        public static string CameraFar(string where)
        {
            return Safe("CameraFar", delegate
            {
                float x0, z0, x1, z1;
                string place = LastFrontier.Game.Where.OfChef(Chef(0));
                List<LastFrontier.Art.Patch> areas = LastFrontier.Art.Ground.Areas(Bind.All)
                    .FindAll(a => LastFrontier.Game.Where.Of(new Vector3((a.x0 + a.x1) / 2f, 0f, (a.z0 + a.z1) / 2f)) == place);
                if (!LastFrontier.Art.SceneryPlan.Bounds(areas, out x0, out z0, out x1, out z1)) return "error: no map bounds";
                MultiplayerCamera game = UnityEngine.Object.FindObjectOfType<MultiplayerCamera>();
                Camera src = game != null ? game.GetComponentInChildren<Camera>() : Camera.main;
                if (src == null) return "error: no game camera";
                string w = (where ?? "").ToLowerInvariant();
                float x = w.Contains("w") ? x0 : w.Contains("e") ? x1 : (x0 + x1) * 0.5f;
                float z = w.Contains("n") ? z1 : w.Contains("s") ? z0 : (z0 + z1) * 0.5f;
                if (s_debugCam == null)
                {
                    s_debugCam = new GameObject("LF_DebugCamera");
                    Camera c = s_debugCam.AddComponent<Camera>();
                    c.CopyFrom(src);
                    c.rect = new Rect(0f, 0f, 1f, 1f);
                    c.depth = src.depth + 50f;
                }
                s_debugCam.transform.rotation = src.transform.rotation;
                s_debugCam.transform.position = new Vector3(x, 0f, z) - s_debugCam.transform.forward * 56f;
                return "ok " + w;
            });
        }

        /// <summary>CameraFar's camera looking at the world point (x, z) from <paramref name="distance"/> metres, with the game camera's angle.</summary>
        public static string CameraAt(float x, float z, float distance)
        {
            string far = CameraFar("c");
            if (!far.StartsWith("ok", StringComparison.Ordinal)) return far;
            s_debugCam.transform.position = new Vector3(x, 0f, z) - s_debugCam.transform.forward * distance;
            return "ok at " + x + "," + z;
        }

        /// <summary>Removes CameraFar's camera.</summary>
        public static string CameraFree()
        {
            return Safe("CameraFree", delegate
            {
                if (s_debugCam != null) UnityEngine.Object.Destroy(s_debugCam);
                s_debugCam = null;
                return "ok";
            });
        }

        private static string HostReady()
        {
            if (!Frontier.Running || Frontier.W == null) return "error: not running";
            return FrontierSync.IsHost ? null : "error: not host";
        }

        // The scene's chefs ordered by player ID (as SlotPicker's Spots does).
        private static PlayerControls Chef(int index)
        {
            var providers = new List<PlayerIDProvider>();
            FastList<PlayerIDProvider> all = PlayerIDProvider.s_AllProviders;
            if (all == null) return null;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerIDProvider provider = all._items[i];
                if (provider != null && provider.GetComponent<PlayerControls>() != null) providers.Add(provider);
            }
            providers.Sort(delegate(PlayerIDProvider a, PlayerIDProvider b) { return ((int)a.GetID()).CompareTo((int)b.GetID()); });
            return index >= 0 && index < providers.Count ? providers[index].GetComponent<PlayerControls>() : null;
        }

        private static string Who(PlayerControls controls)
        {
            uint entity = Goods.EntityOf(controls.gameObject);
            foreach (PlayerInfo player in Players.All())
                if (player != null && entity != 0 && player.chefEntity == (int)entity) return player.key ?? "";
            return "";
        }

        private static GameObject PlacementTarget(GameObject station)
        {
            if (PlayerControlsHelper.GetControllingPlacementHandler_Server(station) != null) return station;
            foreach (Transform t in station.GetComponentsInChildren<Transform>(true))
                if (PlayerControlsHelper.GetControllingPlacementHandler_Server(t.gameObject) != null) return t.gameObject;
            return null;
        }

        private static IHandlePickup PickupHandler(GameObject station)
        {
            IHandlePickup handler = PlayerControlsHelper.GetControllingPickupHandler_Server(station);
            if (handler != null) return handler;
            foreach (Transform t in station.GetComponentsInChildren<Transform>(true))
            {
                handler = PlayerControlsHelper.GetControllingPickupHandler_Server(t.gameObject);
                if (handler != null) return handler;
            }
            return null;
        }

        private static string Describe(GameObject item)
        {
            string good = Goods.Of(item);
            return good != "" ? good : "item:" + item.name;
        }

        private static string Safe(string name, Func<string> body)
        {
            try
            {
                return body() ?? "error: null";
            }
            catch (Exception e)
            {
                Plugin.Fail("DebugApi." + name, e);
                return "error: " + e.GetType().Name + ": " + e.Message;
            }
        }
    }
}
