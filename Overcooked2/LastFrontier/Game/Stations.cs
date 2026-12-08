using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using LastFrontier.Art;
using LastFrontier.Core;
using LastFrontier.Net;
using LastFrontier.UI;
using Team17.Online.Multiplayer.Messaging;
using UnityEngine;

namespace LastFrontier.Game
{
    /// <summary>
    /// The rules of the bound stations: crates gated by stock, intakes and own crates that store goods,
    /// plots, forage nodes, fishing spots, the wagon, the sell counter, and the sign and travel posts.
    /// Physical items change only on the host through the game's own calls; every machine vetoes
    /// placements and crate pickups from its copy of the world, so a client never predicts a refusal.
    /// </summary>
    public static class Stations
    {
        private const float UseReach = 1.5f;
        private const float SpawnRetrySeconds = 5f;

        private sealed class Slot
        {
            internal Marker m;
            internal string kind = "", loc = "", good = "", state = "";
            internal bool rare;
            internal ServerAttachStation srv;
            internal ClientAttachStation cli;
            internal Generic<bool, GameObject, PlacementContext> allowS, allowC;
            internal Generic<bool> allowPick;
            internal ServerAttachStation.OnItemAdded added;
            internal ServerAttachStation.OnItemRemoved removed;
            internal GameObject spawned;        // host: the item the reconcile put on this counter
            internal string spawnedGood = "";
            internal GameObject pending;        // host: already counted in the state, destroyed next frame
            internal bool bite;                 // host: the fish bite was on at the last reconcile
            internal float retryAt;
        }

        private static readonly List<Slot> s_slots = new List<Slot>();
        private static readonly List<Slot> s_use = new List<Slot>();
        private static readonly List<Slot> s_pending = new List<Slot>();
        private static readonly Dictionary<GameObject, Slot> s_crates = new Dictionary<GameObject, Slot>();
        private static readonly HashSet<string> s_noSpawn = new HashSet<string>();
        private static readonly HashSet<string> s_warned = new HashSet<string>();
        // Our own AddItem/TakeItem: vetoes allow it and the item callbacks ignore it.
        private static bool s_ours;

        public static void Init()
        {
            Shutdown();
            World w = Frontier.W;
            bool host = FrontierSync.IsHost;
            bool created = false;
            foreach (Marker m in Bind.All)
            {
                if (m == null) continue;
                Slot s = Make(m);
                if (s == null) continue;
                s_slots.Add(s);
                if (s.kind == "sign" || s.kind == "travel") s_use.Add(s);
                if (host && w != null)
                {
                    if (s.kind == "forage") { Nodes.Get(w, s.state, "forage", s.good, s.rare); created = true; }
                    else if (s.kind == "fish") { Nodes.Get(w, s.state, "fish", s.good, s.rare); created = true; }
                }
                try
                {
                    Hook(s);
                }
                catch (Exception e)
                {
                    Plugin.Fail("Stations.Hook", e);
                }
            }
            if (created) FrontierSync.Commit();
            Plugin.Log.LogInfo("Last Frontier: gắn " + s_slots.Count + " trạm, " + s_crates.Count + " thùng.");
        }

        private static Slot Make(Marker m)
        {
            string id = m.id ?? "";
            var s = new Slot { m = m, kind = m.kind ?? "" };
            string scene = Frontier.SceneKey;
            int dot = id.IndexOf('.');
            switch (s.kind)
            {
                case "crate":
                    if (dot <= 0) return null;
                    s.loc = id.Substring(0, dot);
                    s.good = id.Substring(dot + 1);
                    break;
                case "intake":
                case "unload":
                    s.loc = id;
                    break;
                case "plot":
                    s.state = scene + "." + id;
                    break;
                case "forage":
                    if (dot <= 0) return null;
                    s.good = id.Substring(0, dot);
                    s.rare = id.Substring(dot + 1).StartsWith("r", StringComparison.Ordinal);
                    s.state = scene + "." + id;
                    break;
                case "fish":
                    s.good = "fish";
                    // Every spot can hook a rare fish (Defs: rare 0.06 per bite); Core rolls it only on rare nodes.
                    s.rare = true;
                    s.state = scene + ".fish." + id;
                    break;
                case "sell":
                case "sign":
                case "travel":
                    break;
                default:
                    return null;
            }
            return s;
        }

        private static void Hook(Slot s)
        {
            GameObject st = s.m.station;
            if (st == null) return;
            if (s.kind == "crate")
            {
                PickupItemSpawner spawner = st.GetComponentInChildren<PickupItemSpawner>(true);
                s_crates[spawner != null ? spawner.gameObject : st] = s;
                if (s.loc == "supply")
                    foreach (Renderer r in st.GetComponentsInChildren<Renderer>(true))
                        if (r != null) r.enabled = false;
            }
            s.cli = Find<ClientAttachStation>(st);
            if (s.cli != null)
            {
                s.allowC = (item, ctx) => Allow(s, item);
                s.cli.RegisterAllowItemPlacement(s.allowC);
            }
            s.srv = Find<ServerAttachStation>(st);
            if (s.srv != null)
            {
                s.allowS = (item, ctx) => Allow(s, item);
                s.srv.RegisterAllowItemPlacement(s.allowS);
                s.allowPick = () => s.pending == null;
                s.srv.RegisterAllowItemPickup(s.allowPick);
                s.added = a => Added(s, a);
                s.srv.RegisterOnItemAdded(s.added);
                s.removed = a => Removed(s, a);
                s.srv.RegisterOnItemRemoved(s.removed);
            }
        }

        private static T Find<T>(GameObject go) where T : Component
        {
            T c = go.GetComponent<T>();
            return c != null ? c : go.GetComponentInChildren<T>(true);
        }

        public static void Shutdown()
        {
            foreach (Slot s in s_slots)
            {
                try
                {
                    if (s.srv != null)
                    {
                        if (s.allowS != null) s.srv.UnregisterAllowItemPlacement(s.allowS);
                        if (s.allowPick != null) s.srv.UnregisterAllowItemPickup(s.allowPick);
                        if (s.added != null) s.srv.UnregisterOnItemAdded(s.added);
                        if (s.removed != null) s.srv.UnregisterOnItemRemoved(s.removed);
                    }
                    if (s.cli != null && s.allowC != null) s.cli.UnregisterAllowItemPlacement(s.allowC);
                }
                catch (Exception e)
                {
                    Plugin.Fail("Stations.Unhook", e);
                }
            }
            s_slots.Clear();
            s_use.Clear();
            s_pending.Clear();
            s_crates.Clear();
            s_noSpawn.Clear();
            s_ours = false;
            try
            {
                Labels.Clear();
            }
            catch (Exception e)
            {
                Plugin.Fail("Stations.Labels", e);
            }
        }

        private static bool Allow(Slot s, GameObject item)
        {
            if (s_ours || !Frontier.Active) return true;
            if (!FrontierSync.HasSnapshot) return false;   // client before the host's first snapshot
            try
            {
                World w = Frontier.W;
                switch (s.kind)
                {
                    case "crate":
                        return s.loc != "supply";
                    case "intake":
                        if (Goods.Of(item) == "") return false;
                        return s.loc != "cargo" || w == null || Stocks.Total(w, "cargo") < w.cargoCap;
                    case "plot":
                        string good = Goods.Of(item);
                        return good != "" && w != null && Farm.CanPlant(w, s.state, good);
                    case "sell":
                        return Goods.Of(item) != "";
                    default:
                        return false;   // forage, fish, unload, sign, travel: only the host's own items
                }
            }
            catch (Exception e)
            {
                Plugin.Fail("Stations.Allow", e);
                return true;
            }
        }

        // Host, after the vanilla placement: the state takes the good now, the item goes next frame.
        private static void Added(Slot s, IAttachment a)
        {
            if (s_ours || !Frontier.Active || !FrontierSync.IsHost) return;
            try
            {
                GameObject item = a != null ? a.AccessGameObject() : null;
                World w = Frontier.W;
                if (item == null || w == null) return;
                string good = Goods.Of(item);
                if (good == "") return;
                switch (s.kind)
                {
                    case "crate":
                        if (s.loc == "supply" || good != s.good) return;
                        Stocks.Deposit(w, s.loc, good, Goods.MetaOf(item));
                        break;
                    case "intake":
                        Stocks.Deposit(w, s.loc, good, Goods.MetaOf(item));
                        break;
                    case "plot":
                        if (!Farm.Plant(w, s.state, good, Goods.MetaOf(item), "")) return;
                        break;
                    case "sell":
                        Market.Sell(w, good, Goods.MetaOf(item), "");
                        break;
                    default:
                        return;
                }
                s.pending = item;
                if (!s_pending.Contains(s)) s_pending.Add(s);
                FrontierSync.Commit();
            }
            catch (Exception e)
            {
                Plugin.Fail("Stations.Added", e);
            }
        }

        // Host: a chef took the item the reconcile put out, so the state gives up that unit.
        private static void Removed(Slot s, IAttachment a)
        {
            if (s_ours || !Frontier.Active || !FrontierSync.IsHost) return;
            try
            {
                GameObject item = a != null ? a.AccessGameObject() : null;
                World w = Frontier.W;
                if (item == null || w == null || item != s.spawned) return;
                s.spawned = null;
                Lot lot = null;
                bool ok = false;
                switch (s.kind)
                {
                    case "plot":
                        ok = Farm.TakeYield(w, s.state, "", out lot);
                        break;
                    case "forage":
                    case "fish":
                        ok = Nodes.Take(w, s.state, "", out lot);
                        s.bite = false;
                        break;
                    case "unload":
                        ok = Stocks.Withdraw(w, "cargo", s.spawnedGood, out lot);
                        break;
                }
                if (ok && lot != null) Goods.Meta(item, lot);
                FrontierSync.Commit();
            }
            catch (Exception e)
            {
                Plugin.Fail("Stations.Removed", e);
            }
        }

        private static void Flush()
        {
            if (s_pending.Count == 0) return;
            for (int i = 0; i < s_pending.Count; i++)
            {
                Slot s = s_pending[i];
                GameObject item = s.pending;
                s.pending = null;
                if (item == null || s.srv == null) continue;
                if (s.srv.InspectItem() != item)
                {
                    Warn("gone:" + s.kind, "Last Frontier: món đã tính vào kho nhưng không còn trên trạm " + s.kind + "|" + s.m.id + ".");
                    continue;
                }
                s_ours = true;
                try
                {
                    s.srv.TakeItem();
                }
                finally
                {
                    s_ours = false;
                }
                NetworkUtils.DestroyObject(item);
            }
            s_pending.Clear();
        }


        private static Slot CrateOf(GameObject go)
        {
            Transform t = go != null ? go.transform : null;
            for (int depth = 0; t != null && depth < 4; depth++, t = t.parent)
            {
                Slot s;
                if (s_crates.TryGetValue(t.gameObject, out s)) return s;
            }
            return null;
        }

        /// <summary>Any machine: this crate gives nothing (supply crate, or no stock in its copy of the world).</summary>
        internal static bool CrateBlocked(Component spawner)
        {
            Slot s = spawner != null ? CrateOf(spawner.gameObject) : null;
            if (s == null) return false;
            if (s.loc == "supply" || !FrontierSync.HasSnapshot) return true;
            World w = Frontier.W;
            return w != null && Stocks.Count(w, s.loc, s.good) <= 0;
        }

        /// <summary>Host, after a crate put a new item in a chef's hands.</summary>
        internal static void CrateTaken(Component spawner, ICarrier carrier)
        {
            if (!FrontierSync.IsHost) return;
            Slot s = spawner != null ? CrateOf(spawner.gameObject) : null;
            World w = Frontier.W;
            if (s == null || w == null) return;
            Lot lot;
            if (!Stocks.Withdraw(w, s.loc, s.good, out lot)) return;
            var hands = carrier as ICarrierPlacement;
            GameObject item = hands != null ? hands.InspectCarriedItem() : null;
            if (item != null && lot != null) Goods.Meta(item, lot);
            FrontierSync.Commit();
        }

        public static void Reconcile()
        {
            if (!Frontier.Active || !FrontierSync.IsHost) return;
            try
            {
                World w = Frontier.W;
                if (w == null) return;
                Orders.Apply();
                bool changed = false;
                foreach (Slot s in s_slots)
                {
                    if (s.srv == null) continue;
                    switch (s.kind)
                    {
                        case "plot":
                            Keep(s, Farm.Ripe(w, s.state) ? CropOf(w, s.state) : null);
                            break;
                        case "forage":
                            Keep(s, Nodes.Available(w, s.state) ? s.good : null);
                            break;
                        case "fish":
                            if (Nodes.Available(w, s.state))
                            {
                                s.bite = true;
                                Keep(s, s.good);
                            }
                            else
                            {
                                Keep(s, null);
                                if (s.bite)
                                {
                                    s.bite = false;
                                    Nodes.Missed(w, s.state);
                                    changed = true;
                                }
                            }
                            break;
                        case "unload":
                            Keep(s, FirstCargo(w, s));
                            break;
                    }
                }
                if (changed) FrontierSync.Commit();
            }
            catch (Exception e)
            {
                Plugin.Fail("Stations.Reconcile", e);
            }
        }

        // The counter shows one item of this good, or nothing when good is null.
        private static void Keep(Slot s, string good)
        {
            GameObject cur = s.spawned;
            if (cur != null && (!cur.activeInHierarchy || s.srv.InspectItem() != cur))
            {
                s.spawned = null;
                cur = null;
            }
            if (cur != null && good == s.spawnedGood) return;
            if (cur != null)
            {
                s_ours = true;
                try
                {
                    s.srv.TakeItem();
                }
                finally
                {
                    s_ours = false;
                }
                NetworkUtils.DestroyObject(cur);
                s.spawned = null;
            }
            if (string.IsNullOrEmpty(good) || s.pending != null || s.srv.HasItem() || Time.time < s.retryAt) return;

            GameObject item = Goods.Spawn(good, s.srv.transform.position + Vector3.up);
            if (item == null)
            {
                s.retryAt = Time.time + SpawnRetrySeconds;
                if (s.kind == "unload") s_noSpawn.Add(good);
                Warn("spawn:" + good, "Last Frontier: không tạo được " + good + " (cảnh thiếu thùng của món này).");
                return;
            }
            var ctx = new PlacementContext(PlacementContext.Source.Game);
            s_ours = true;
            try
            {
                if (!s.srv.CanAttachToSelf(item, ctx))
                {
                    NetworkUtils.DestroyObject(item);
                    s.retryAt = Time.time + SpawnRetrySeconds;
                    Warn("attach:" + s.kind + s.m.id, "Last Frontier: trạm " + s.kind + "|" + s.m.id + " không nhận " + good + ".");
                    return;
                }
                s.srv.AddItem(item, new Vector2(0f, 1f), ctx);
            }
            finally
            {
                s_ours = false;
            }
            s.spawned = item;
            s.spawnedGood = good;
        }

        private static string CropOf(World w, string plotId)
        {
            Plot p = FindPlot(w, plotId);
            return p != null && !string.IsNullOrEmpty(p.crop) ? p.crop : null;
        }

        // The wagon keeps showing the same good while any is left, then the next one that can spawn here.
        private static string FirstCargo(World w, Slot s)
        {
            if (!string.IsNullOrEmpty(s.spawnedGood) && s.spawned != null && Stocks.Count(w, "cargo", s.spawnedGood) > 0)
                return s.spawnedGood;
            foreach (Stock st in w.stock)
                if (st != null && st.loc == "cargo" && !s_noSpawn.Contains(st.good) && Stocks.Count(w, "cargo", st.good) > 0)
                    return st.good;
            return null;
        }

        private static Plot FindPlot(World w, string id)
        {
            foreach (Plot p in w.plots)
                if (p != null && p.id == id) return p;
            return null;
        }

        private static Node FindNode(World w, string id)
        {
            foreach (Node n in w.nodes)
                if (n != null && n.id == id) return n;
            return null;
        }

        public static void Refresh()
        {
            if (!Frontier.Active) return;
            World w = Frontier.W;
            if (w == null) return;
            foreach (Slot s in s_slots)
            {
                try
                {
                    RefreshSlot(w, s);
                }
                catch (Exception e)
                {
                    Plugin.Fail("Stations.Refresh." + s.kind, e);
                }
            }
        }

        private static void RefreshSlot(World w, Slot s)
        {
            Color plain = Color.white, good = new Color(0.55f, 1f, 0.45f), dim = new Color(0.75f, 0.75f, 0.75f);
            string text = null;
            float progress = -1f;
            Color tint = plain;
            GameObject look = s.m.station != null ? s.m.station : (s.m.t != null ? s.m.t.gameObject : null);
            switch (s.kind)
            {
                case "crate":
                {
                    if (s.loc == "supply") return;
                    int n = Stocks.Count(w, s.loc, s.good);
                    text = "×" + Num(n);  // neighbouring crates: a name overlaps the next one; the lid shows the good
                    if (n == 0) tint = dim;
                    break;
                }
                case "intake":
                {
                    int total = Stocks.Total(w, s.loc);
                    if (s.loc == "cargo")
                    {
                        text = Lang.F("Wagon {0}/{1}", "Xe hàng {0}/{1}", Num(total), Num(w.cargoCap));
                        if (total >= w.cargoCap) tint = dim;
                    }
                    else text = Lang.F("{0}: put goods here ({1})", "{0}: đặt hàng vào đây ({1})", LocName(s.loc), Num(total));
                    break;
                }
                case "unload":
                {
                    int total = Stocks.Total(w, "cargo");
                    text = Lang.F("From the wagon ×{0}", "Hàng từ xe ×{0}", Num(total));
                    if (total == 0) tint = dim;
                    break;
                }
                case "plot":
                {
                    Plot p = FindPlot(w, s.state);
                    int stage = p != null ? Farm.Stage(w, s.state) : 0;
                    if (p == null || string.IsNullOrEmpty(p.crop))
                    {
                        text = null;  // eight beds sit side by side: a hint over each overlaps; the bare soil says empty
                        tint = dim;
                    }
                    else if (Farm.Ripe(w, s.state))
                    {
                        text = "×" + Num(p.yieldLeft);  // green tint marks ripe; the crop model shows what
                        tint = good;
                    }
                    else
                    {
                        double g = Math.Max(0.0, Math.Min(1.0, p.growth));
                        text = "";  // the progress bar shows growth
                        progress = (float)g;
                    }
                    if (look != null) Crops.SetPlot(look, p != null ? p.crop ?? "" : "", stage, p != null ? p.water : 1.0);
                    break;
                }
                case "forage":
                {
                    Node n = FindNode(w, s.state);
                    bool available = n != null && Nodes.Available(w, s.state);
                    if (available) text = Goods.Name(s.good) + " ×" + Num(n.left);
                    else if (n != null && n.regrowAt > 0)
                    {
                        text = Lang.F("{0} — back at {1}", "{0} — mọc lại lúc {1}", Goods.Name(s.good), ClockText(n.regrowAt));
                        tint = dim;
                    }
                    else
                    {
                        text = Goods.Name(s.good);
                        tint = dim;
                    }
                    if (available) tint = good;
                    if (look != null) Crops.SetForage(look, s.good, available, s.rare);
                    break;
                }
                case "fish":
                    if (Nodes.Available(w, s.state))
                    {
                        text = Lang.T("Bite!", "Cá cắn câu!");
                        tint = good;
                    }
                    else
                    {
                        text = "…";
                        tint = dim;
                    }
                    break;
                case "sell":
                    text = Lang.T("Sell here", "Bán tại đây");
                    break;
                case "sign":
                    text = w.restaurantOpen
                        ? Lang.T("Restaurant: open", "Nhà hàng: đang mở cửa")
                        : Lang.T("Restaurant: closed", "Nhà hàng: đã đóng cửa");
                    tint = w.restaurantOpen ? good : dim;
                    break;
                case "travel":
                    text = "→ " + SceneName(s.m.id);
                    break;
            }
            if (text == null) Labels.Remove(s);
            else if (s.m.t != null) Labels.Put(s, s.m.t, text, progress, tint);
        }

        private static string Num(int n)
        {
            return n.ToString(CultureInfo.InvariantCulture);
        }

        private static string ClockText(double minutes)
        {
            int total = (int)Math.Floor(minutes);
            int h = (total / 60) % 24, m = total % 60;
            return h.ToString("00", CultureInfo.InvariantCulture) + ":" + m.ToString("00", CultureInfo.InvariantCulture);
        }

        private static string LocName(string loc)
        {
            switch (loc)
            {
                case "pantry": return Lang.T("Pantry", "Kho thực phẩm");
                case "cold": return Lang.T("Cold room", "Kho lạnh");
                case "seed": return Lang.T("Seed shed", "Kho hạt giống");
                case "cargo": return Lang.T("Wagon", "Xe hàng");
                default: return loc ?? "";
            }
        }

        private static string SceneName(string key)
        {
            switch (key)
            {
                case "homestead": return Lang.T("Homestead", "Trang trại");
                case "greenvale": return Lang.T("Greenvale Forest", "Rừng Greenvale");
                default: return key ?? "";
            }
        }

        public static void PollUse()
        {
            if (!Frontier.Active) return;
            try
            {
                if (FrontierSync.IsHost) Flush();
                if (s_use.Count == 0) return;
                FastList<PlayerIDProvider> all = PlayerIDProvider.s_AllProviders;
                if (all == null) return;
                for (int i = 0; i < all.Count; i++)
                {
                    PlayerIDProvider p = all._items[i];
                    if (p == null || !p.IsLocallyControlled() || p.GetComponent<PlayerControls>() == null) continue;
                    Slot near = NearestUse(p.transform.position);
                    if (near == null) continue;
                    int seat;
                    if (Use.Pressed(p.gameObject, out seat)) Ask(near, seat);
                }
            }
            catch (Exception e)
            {
                Plugin.Fail("Stations.PollUse", e);
            }
        }

        private static Slot NearestUse(Vector3 at)
        {
            Slot best = null;
            float bestSq = UseReach * UseReach;
            foreach (Slot s in s_use)
            {
                if (s.m.t == null) continue;
                Vector3 d = s.m.t.position - at;
                float sq = d.x * d.x + d.z * d.z;
                if (sq <= bestSq)
                {
                    bestSq = sq;
                    best = s;
                }
            }
            return best;
        }

        private static void Ask(Slot s, int seat)
        {
            World w = Frontier.W;
            if (w == null) return;
            string who = Players.LocalKey(seat) ?? "";
            string yes = Lang.T("Yes", "Có"), no = Lang.T("No", "Không");
            if (s.kind == "sign")
            {
                bool open = !w.restaurantOpen;
                string question = open
                    ? Lang.T("Open the restaurant?", "Mở cửa nhà hàng?")
                    : Lang.T("Close the restaurant?", "Đóng cửa nhà hàng?");
                Prompt.Ask(seat, question, yes, no, delegate(bool ok)
                {
                    Answer(ok, new Op { kind = "open", n = open ? 1 : 0, who = who });
                });
                return;
            }
            string key = s.m.id ?? "";
            if (!Travel.CanGo(w, key))
            {
                Toasts.Push(Lang.F("You are already in {0}.", "Cả đội đang ở {0} rồi.", SceneName(key)));
                return;
            }
            Prompt.Ask(seat, Lang.F("Travel to {0}? The whole team goes.", "Đi đến {0}? Cả đội sẽ cùng đi.", SceneName(key)),
                yes, no, delegate(bool ok)
                {
                    Answer(ok, new Op { kind = "travel", a = key, who = who });
                });
        }

        private static void Answer(bool ok, Op op)
        {
            try
            {
                if (ok && Frontier.Active) FrontierSync.Request(op);
            }
            catch (Exception e)
            {
                Plugin.Fail("Stations.Answer", e);
            }
        }

        /// <summary>Host: a validated request from any machine (sign or travel).</summary>
        public static bool HandleOp(Op op)
        {
            try
            {
                World w = Frontier.W;
                if (op == null || w == null || !FrontierSync.IsHost || !Frontier.Active) return false;
                switch (op.kind)
                {
                    case "open":
                        bool open = op.n != 0;
                        if (w.restaurantOpen != open)
                        {
                            Restaurant.SetOpen(w, open, op.who ?? "");
                            FrontierSync.Commit();
                        }
                        Orders.Apply();
                        return true;
                    case "travel":
                        return Journey.Go(op.a);
                    default:
                        return false;
                }
            }
            catch (Exception e)
            {
                Plugin.Fail("Stations.HandleOp", e);
                return false;
            }
        }

        private static void Warn(string key, string text)
        {
            if (s_warned.Add(key)) Plugin.Log.LogWarning(text);
        }
    }

    /// <summary>Host: a crate gives nothing while its stock is 0, and a supply crate never does.</summary>
    [HarmonyPatch(typeof(ServerPickupItemSpawner), "CanHandlePickup")]
    internal static class StationsCrateGatePatch
    {
        private static bool Prefix(ServerPickupItemSpawner __instance, ref bool __result)
        {
            if (!Frontier.Active) return true;
            try
            {
                if (Stations.CrateBlocked(__instance))
                {
                    __result = false;
                    return false;
                }
            }
            catch (Exception e)
            {
                Plugin.Fail("Stations.CrateGate", e);
            }
            return true;
        }
    }

    /// <summary>Every machine: the same gate from the client's copy, so the chef does not reach for nothing.</summary>
    [HarmonyPatch(typeof(ClientPickupItemSpawner), "CanHandlePickup")]
    internal static class StationsCrateGateClientPatch
    {
        private static bool Prefix(ClientPickupItemSpawner __instance, ref bool __result)
        {
            if (!Frontier.Active) return true;
            try
            {
                if (Stations.CrateBlocked(__instance))
                {
                    __result = false;
                    return false;
                }
            }
            catch (Exception e)
            {
                Plugin.Fail("Stations.CrateGateClient", e);
            }
            return true;
        }
    }

    /// <summary>Host: taking from a crate withdraws one unit and tags the new item with its lot.</summary>
    [HarmonyPatch(typeof(ServerPickupItemSpawner), "HandlePickup")]
    internal static class StationsCratePickupPatch
    {
        // Direct callers (the probe) skip CanHandlePickup, so the gate is checked here too.
        private static bool Prefix(ServerPickupItemSpawner __instance, out bool __state)
        {
            __state = false;
            if (!Frontier.Active) return true;
            try
            {
                if (Stations.CrateBlocked(__instance)) return false;
                __state = true;
            }
            catch (Exception e)
            {
                Plugin.Fail("Stations.CratePickup", e);
            }
            return true;
        }

        private static void Postfix(ServerPickupItemSpawner __instance, ICarrier _carrier, bool __state)
        {
            if (!__state || !Frontier.Active) return;
            try
            {
                Stations.CrateTaken(__instance, _carrier);
            }
            catch (Exception e)
            {
                Plugin.Fail("Stations.CrateTaken", e);
            }
        }
    }
}
