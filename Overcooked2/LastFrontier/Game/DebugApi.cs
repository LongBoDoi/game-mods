using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using LastFrontier.Core;
using LastFrontier.Net;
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

        public static string TravelTo(string sceneKey)
        {
            return Safe("TravelTo", delegate
            {
                string error = HostReady();
                if (error != null) return error;
                return Journey.Go(sceneKey) ? "ok travelling to " + sceneKey : "refused";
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

        public static string Use(int chef, string kind, string id)
        {
            return Safe("Use", delegate
            {
                if (!Frontier.Running) return "error: not running";
                PlayerControls controls = Chef(chef);
                if (controls == null) return "error: no chef " + chef;
                if (Bind.Find(kind, id) == null) return "error: no station " + kind + "|" + id;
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
                }
                else return "error: nothing to use on " + kind;
                // The host runs it as its own request would be run; a client sends it.
                if (FrontierSync.IsHost) return LastFrontier.Game.Stations.HandleOp(op) ? "ok " + op.kind : "refused " + op.kind;
                FrontierSync.Request(op);
                return "ok requested " + op.kind;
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
