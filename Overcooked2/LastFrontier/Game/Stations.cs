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
            internal GameObject flood;          // bridge: the barrier and water shown while it is flooded
        }

        private static readonly List<Slot> s_slots = new List<Slot>();
        private static readonly List<Slot> s_use = new List<Slot>();
        private static readonly List<Slot> s_pending = new List<Slot>();
        private static readonly Dictionary<GameObject, Slot> s_crates = new Dictionary<GameObject, Slot>();
        private static readonly HashSet<string> s_noSpawn = new HashSet<string>();
        private static readonly HashSet<string> s_warned = new HashSet<string>();
        // Our own AddItem/TakeItem: vetoes allow it and the item callbacks ignore it.
        private static bool s_ours;
        // Local chefs slowed by a bee swarm (each machine moves its own chefs), to give their speed back.
        private static readonly List<PlayerControls> s_stung = new List<PlayerControls>();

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
                if (s.kind == "sign" || s.kind == "travel" || s.kind == "upgrade" || s.kind == "plot" || s.kind == "menu"
                    || s.kind == "contract" || s.kind == "landmark" || s.kind == "goals" || s.kind == "catering" || s.kind == "map"
                    || (s.kind == "work" && s.state != "compost")) s_use.Add(s);   // works: tend the animals, repair, or read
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
                case "upgrade":
                    if (Defs.Upgrade(id) == null) return null;
                    break;
                case "menu":
                    if (Defs.Dish(id) == null) return null;
                    break;
                case "contract":
                case "landmark":
                case "goals":
                case "catering":
                case "stage":
                case "map":
                    break;
                case "zone":
                    // bridge|WxH: Greenvale's flooding bridge; tide|WxH: the coast's lower beach at high tide.
                    if (id.StartsWith("bridge|", StringComparison.Ordinal)) s.kind = "bridge";
                    else if (id.StartsWith("tide|", StringComparison.Ordinal)) s.kind = "tide";
                    else return null;
                    break;
                case "work":
                    if (Defs.Work(id) == null) return null;
                    s.state = id;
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
            foreach (Slot s in s_slots)
                if (s.flood != null) UnityEngine.Object.Destroy(s.flood);
            foreach (PlayerControls c in s_stung)
                if (c != null) c.SetMovementScale(1f);
            s_stung.Clear();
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
                        return s.loc != "supply" && s.loc != "shop";   // the shop takes nothing back
                    case "intake":
                        if (Goods.Of(item) == "") return false;
                        if (s.loc == "yard") return Goods.Of(item) == "wood";   // the woodpile
                        if (s.loc == "cargo") return w == null || Stocks.Total(w, "cargo") < w.cargoCap;
                        return HasCrate(s.loc, Goods.Of(item));   // a store keeps only what one of its crates gives back
                    case "plot":
                        string good = Goods.Of(item);
                        if (good == "compost") return w != null && Farm.CanFertilize(w, s.state);   // a sack of compost on tired soil
                        return good != "" && w != null && Farm.CanPlant(w, s.state, good);
                    case "sell":
                        return Goods.Of(item) != "";
                    case "work":
                        return w != null && Works.Accepts(w, s.state, Goods.Of(item));
                    case "contract":
                        return Contracts.Wants(w, Goods.Of(item));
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
                        if (s.loc == "supply" || s.loc == "shop" || good != s.good) return;
                        Stocks.Deposit(w, s.loc, good, Goods.MetaOf(item));
                        break;
                    case "intake":
                        if (s.loc == "yard" && good != "wood") return;
                        Stocks.Deposit(w, s.loc, good, Goods.MetaOf(item));
                        break;
                    case "plot":
                        if (good == "compost" ? !Farm.Fertilize(w, s.state, "") : !Farm.Plant(w, s.state, good, Goods.MetaOf(item), "")) return;
                        break;
                    case "sell":
                        Market.Sell(w, good, Goods.MetaOf(item), "");
                        break;
                    case "work":
                        if (!Works.Load(w, s.state, good, "")) return;
                        break;
                    case "contract":
                        if (!Contracts.Deliver(w, good, "")) return;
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
                    case "work":
                        ok = Works.Take(w, s.state, "", out lot);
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

        /// <summary>Any machine: the spawner is a seed crate (its items are drawn as seed pouches).</summary>
        internal static bool FromSeedCrate(Component spawner)
        {
            Slot s = spawner != null ? CrateOf(spawner.gameObject) : null;
            return s != null && s.loc == "seed";
        }

        /// <summary>Any machine: this crate gives nothing (supply crate, or no stock in its copy of the world).</summary>
        internal static bool CrateBlocked(Component spawner)
        {
            Slot s = spawner != null ? CrateOf(spawner.gameObject) : null;
            if (s == null) return false;
            if (s.loc == "supply" || !FrontierSync.HasSnapshot) return true;
            World w = Frontier.W;
            if (s.loc == "shop")
            {
                int price = Market.BuyPrice(w, s.good);
                return w == null || price <= 0 || w.coins < price;
            }
            return w != null && Stocks.Count(w, From(w, s), s.good) <= 0;
        }

        // The festival kitchen's crates: the wagon first, then the stock sent from home.
        private static string From(World w, Slot s)
        {
            return s.loc == "cargo" && Frontier.SceneKey == "festival" ? Stocks.FestivalLoc(w, s.good) : s.loc;
        }

        private static bool HasCrate(string loc, string good)
        {
            foreach (Slot c in s_crates.Values)
                if (c.loc == loc && c.good == good) return true;
            return false;
        }

        /// <summary>Host, after a crate put a new item in a chef's hands.</summary>
        internal static void CrateTaken(Component spawner, ICarrier carrier)
        {
            if (!FrontierSync.IsHost) return;
            Slot s = spawner != null ? CrateOf(spawner.gameObject) : null;
            World w = Frontier.W;
            if (s == null || w == null) return;
            Lot lot;
            if (s.loc == "shop" ? !Market.Buy(w, s.good, "", out lot) : !Stocks.Withdraw(w, From(w, s), s.good, out lot)) return;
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
                        case "work":
                            Keep(s, Works.Ready(w, s.state) ? Defs.Work(s.state).output : null);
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

        private static Work FindWork(World w, string id)
        {
            if (w.works != null)
                foreach (Work k in w.works)
                    if (k != null && k.id == id) return k;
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

        // Every machine: the flooded bridge is a wall and a sheet of water (each machine moves its own chefs).
        private static void Flood(Slot s, bool on)
        {
            if (s.flood == null)
            {
                if (!on) return;
                BoxCollider wall = null;
                foreach (BoxCollider c in UnityEngine.Object.FindObjectsOfType<BoxCollider>())
                    if (c != null && c.name.StartsWith("Col_Wall", StringComparison.Ordinal)) { wall = c; break; }
                if (wall == null || s.m.t == null)
                {
                    Warn("flood", "Last Frontier: không tạo được tường nước ở cầu (thiếu Col_Wall).");
                    return;
                }
                string dims = s.m.id.Substring(s.m.id.IndexOf('|') + 1);
                int x = dims.IndexOf('x'), tw = 1, th = 1;
                if (x > 0)
                {
                    int.TryParse(dims.Substring(0, x), NumberStyles.Integer, CultureInfo.InvariantCulture, out tw);
                    int.TryParse(dims.Substring(x + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out th);
                }
                Vector3 size = new Vector3(Math.Max(1, tw) * 1.2f, 3f, Math.Max(1, th) * 1.2f);
                GameObject root = UnityEngine.Object.Instantiate(wall.gameObject, s.m.t.position, Quaternion.identity);
                root.name = "LF_Flood";
                foreach (Transform child in root.transform) UnityEngine.Object.Destroy(child.gameObject);
                BoxCollider box = root.GetComponent<BoxCollider>();
                box.size = size;
                box.center = new Vector3(0f, 1.1f, 0f);
                var b = new MeshKit.Builder();
                b.Box(new Vector3(0f, 0.1f, 0f), new Vector3(size.x + 0.3f, 0.04f, size.z), Palette.Water, Palette.Foam, false);
                Props.Renderer(root.transform, "LF_FloodWater", b.Build("flood_water"), (int)MatKind.Water);
                s.flood = root;
            }
            if (s.flood.activeSelf != on) s.flood.SetActive(on);
        }

        public static void Refresh()
        {
            if (!Frontier.Active) return;
            World w = Frontier.W;
            if (w == null) return;
            Dress.Gates(w);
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
            Color plain = Color.white, good = new Color(0.55f, 1f, 0.45f), dim = Labels.Dim, warm = new Color(1f, 0.7f, 0.35f);
            // far: the badge everyone sees (icons and numbers); near: the words a chef at the station reads (null: none).
            string far = null, near = null;
            float progress = -1f;
            Color tint = plain;
            GameObject look = s.m.station != null ? s.m.station : (s.m.t != null ? s.m.t.gameObject : null);
            string coin = Labels.I("coin"), wood = Labels.I("wood");
            switch (s.kind)
            {
                case "crate":
                {
                    if (s.loc == "supply") return;
                    if (s.loc == "shop" && Events.Short(w, s.good))
                    {
                        far = Labels.I("cross");
                        near = Lang.F("{0}: sold out today", "{0}: hôm nay hết hàng", Goods.Name(s.good));
                        tint = warm;
                        break;
                    }
                    if (s.loc == "shop")
                    {
                        int price = Market.BuyPrice(w, s.good);
                        int pct = Market.Pct(w, s.good);
                        far = coin + Num(price);
                        near = Goods.Name(s.good) + " " + far;
                        // Green: cheap today; orange: dear today; grey: more than the team has.
                        tint = w.coins < price ? dim : pct <= 95 ? good : pct >= 105 ? warm : plain;
                        break;
                    }
                    int n = Stocks.Count(w, s.loc, s.good);
                    far = "×" + Num(n);  // the lid shows the good
                    near = Goods.Name(s.good) + " ×" + Num(n);
                    if (n == 0) tint = dim;
                    break;
                }
                case "intake":
                {
                    int total = Stocks.Total(w, s.loc);
                    if (s.loc == "cargo")
                    {
                        far = Num(total) + "/" + Num(w.cargoCap);
                        near = Lang.F("Wagon {0}/{1}", "Xe hàng {0}/{1}", Num(total), Num(w.cargoCap));
                        if (total >= w.cargoCap) tint = dim;
                    }
                    else if (s.loc == "yard")
                    {
                        far = wood + "×" + Num(total);
                        near = Lang.F("Woodpile ×{0}", "Đống gỗ ×{0}", Num(total));
                    }
                    else
                    {
                        far = "×" + Num(total);
                        near = Lang.F("{0}: put goods here ({1})", "{0}: đặt hàng vào đây ({1})", LocName(s.loc), Num(total));
                    }
                    break;
                }
                case "unload":
                {
                    int total = Stocks.Total(w, "cargo");
                    far = "×" + Num(total);
                    near = Lang.F("From the wagon ×{0}", "Hàng từ xe ×{0}", Num(total));
                    if (total == 0) tint = dim;
                    break;
                }
                case "plot":
                {
                    Plot p = FindPlot(w, s.state);
                    int stage = p != null ? Farm.Stage(w, s.state) : 0;
                    if (Farm.Locked(w, s.state) && (p == null || string.IsNullOrEmpty(p.crop)))
                    {
                        far = Labels.I("lock");
                        near = Lang.T("Locked", "Khóa");
                        tint = dim;
                    }
                    else if (p == null || string.IsNullOrEmpty(p.crop))
                        tint = dim;  // eight beds sit side by side: the bare soil says empty
                    else if (Farm.Ripe(w, s.state))
                    {
                        far = "×" + Num(p.yieldLeft);  // green tint marks ripe; the crop model shows what
                        tint = good;
                    }
                    else
                    {
                        bool dry = Farm.Dry(p);
                        far = dry ? Labels.I("drop") : "";  // the progress bar shows growth
                        if (dry) near = Lang.T("Dry", "Khô");
                        progress = (float)Math.Max(0.0, Math.Min(1.0, p.growth));
                    }
                    if (look != null) Crops.SetPlot(look, p != null ? p.crop ?? "" : "", stage, p != null ? p.water : 1.0);
                    break;
                }
                case "forage":
                {
                    Node n = FindNode(w, s.state);
                    bool available = n != null && Nodes.Available(w, s.state);
                    if (n != null && Hazards.Swarming(w, n))
                    {
                        far = Labels.I("bee") + ClockText(n.angryUntil);
                        near = Lang.F("Bees swarming until {0}: keep away", "Ong đang vỡ tổ đến {0}: tránh xa", ClockText(n.angryUntil));
                        tint = warm;
                    }
                    else if (s.good == "prawn" && Hazards.HighTide(w))
                    {
                        far = Labels.I("wave") + ClockText(Hazards.TideAt(w));
                        near = Lang.F("Under the tide until {0}", "Bị thủy triều phủ đến {0}", ClockText(Hazards.TideAt(w)));
                        tint = dim;
                    }
                    else if (available)
                    {
                        far = "×" + Num(n.left);  // the plant shows the good
                        near = Goods.Name(s.good) + " ×" + Num(n.left);
                        tint = good;
                    }
                    else if (n != null && n.regrowAt > 0)
                    {
                        far = Labels.I("clock") + ClockText(n.regrowAt);
                        near = Lang.F("{0} — back at {1}", "{0} — mọc lại lúc {1}", Goods.Name(s.good), ClockText(n.regrowAt));
                        tint = dim;
                    }
                    else
                    {
                        near = Goods.Name(s.good);
                        tint = dim;
                    }
                    if (look != null) Crops.SetForage(look, s.good, available, s.rare);
                    if (look != null && s.good == "honey") Crops.SetSwarm(look, n != null && Hazards.Swarming(w, n));
                    break;
                }
                case "fish":
                    if (Nodes.Available(w, s.state))
                    {
                        far = "!";
                        near = Lang.T("Bite!", "Cá cắn câu!");
                        tint = good;
                    }
                    else
                    {
                        far = "…";
                        tint = dim;
                    }
                    break;
                case "sell":
                    far = coin;
                    near = Lang.T("Sell here", "Bán tại đây");
                    break;
                case "work":
                {
                    WorkDef d = Defs.Work(s.state);
                    Work k = FindWork(w, s.state);
                    int input = k != null ? k.input : 0;
                    string output = Labels.I("good:" + d.output);
                    bool wet = w.weather == "rain" || w.weather == "storm";
                    if (!Works.Open(w, d))
                    {
                        far = Labels.I("lock");
                        near = Lang.F("{0}: opens with the {1}", "{0}: mở khi có {1}", WorkName(d.id), UpgradeName(d.needs));
                        tint = dim;
                    }
                    else if (Events.Broken(w, d.id))
                    {
                        far = Labels.I("cross") + "  " + wood + Num(Defs.RepairWood);
                        near = Lang.F("{0} broken: repair with {1} wood", "{0} hỏng: sửa bằng {1} gỗ", WorkName(d.id), Num(Defs.RepairWood));
                        tint = warm;
                    }
                    else if (d.animal && k != null && (Animals.Thirsty(k) || Animals.Dirty(k) || k.health < Defs.SickBelow))
                    {
                        // The animal's needs first (feed shows below as the usual "needs" line when it is all that is missing).
                        var needs = new List<string>();
                        if (Animals.Thirsty(k)) { far = (far ?? "") + Labels.I("drop"); needs.Add(Lang.T("thirsty", "khát nước")); }
                        if (Animals.Dirty(k)) { far = (far ?? "") + Labels.I("sack"); needs.Add(Lang.T("pen needs mucking out", "chuồng cần dọn")); }
                        if (Animals.Hungry(k, d)) { far = (far ?? "") + Labels.I("good:feed"); needs.Add(Lang.T("hungry", "đói")); }
                        far = (far ?? "") + "  " + Labels.I("heart") + Num((int)Math.Round(k.health * 100)) + "%";
                        near = Lang.F("{0}: {1}. Use to tend.", "{0}: {1}. Bấm dùng để chăm.", WorkName(d.id), string.Join(", ", needs.ToArray()));
                        tint = warm;
                    }
                    else if (k != null && k.output >= Works.OutCap(w, d))
                    {
                        far = output + Labels.I("tick");
                        near = Lang.F("{0}: full", "{0}: đầy", WorkName(d.id));
                        tint = warm;
                    }
                    else if (input < d.perOut)
                    {
                        string want = d.accepts != null && d.accepts.Length > 0 ? d.accepts[0] : "";
                        Sprite unused;
                        Color c;
                        far = (Icons.Get("good:" + want, out unused, out c) ? Labels.I("good:" + want) : WorkInput(d.id)) + "?";
                        near = Lang.F("{0}: needs {1}", "{0}: cần {1}", WorkName(d.id), WorkInput(d.id));
                        tint = warm;
                    }
                    else if (d.second != "" && (k == null || k.second < 1))
                    {
                        far = Labels.I("good:" + d.second) + "?";
                        near = Lang.F("{0}: needs {1}", "{0}: cần {1}", WorkName(d.id), Goods.Name(d.second).ToLowerInvariant());
                        tint = warm;
                    }
                    else if (d.dryOnly && wet)
                    {
                        far = output + Labels.I("rain");
                        near = Lang.F("{0}: waits for dry weather", "{0}: chờ trời khô", WorkName(d.id));
                        progress = (float)Math.Max(0.0, Math.Min(1.0, k.progress));
                        tint = dim;
                    }
                    else
                    {
                        far = output;
                        near = WorkName(d.id) + " ×" + Num(input) + (d.second != "" ? "  " + Goods.Name(d.second) + " ×" + Num(k.second) : "");
                        progress = (float)Math.Max(0.0, Math.Min(1.0, k.progress));
                    }
                    break;
                }
                case "upgrade":
                {
                    int price = Upgrades.NextPrice(w, s.m.id);
                    if (price <= 0)
                    {
                        far = Labels.I("tick");
                        near = Lang.F("{0}: done", "{0}: xong", UpgradeName(s.m.id));
                        tint = good;
                    }
                    else
                    {
                        int logs = Upgrades.NextWood(w, s.m.id);
                        far = coin + Num(price) + (logs > 0 ? "  " + wood + Num(logs) : "");
                        near = UpgradeName(s.m.id) + ": " + far;
                        if (w.coins < price || Stocks.Count(w, "yard", "wood") < logs) tint = dim;
                    }
                    break;
                }
                case "menu":
                {
                    string dish = s.m.id;
                    string name = DishName(dish);
                    string icon = Labels.I("dish:" + dish);
                    if (!Menu.Unlocked(w, dish))
                    {
                        string unlock = Defs.Dish(dish).unlock;
                        far = icon + Labels.I("lock");
                        near = name + ": " + UnlockText(unlock);
                        tint = dim;
                    }
                    else if (!Menu.On(w, dish))
                    {
                        far = icon;
                        near = Lang.F("{0}: off", "{0}: không bán", name);
                        tint = dim;
                    }
                    else
                    {
                        string missing = Menu.Short(w, dish);
                        far = icon + (missing == "" ? Labels.I("tick") : Labels.I("good:" + missing) + "?");
                        near = missing == ""
                            ? Lang.F("{0}: on", "{0}: đang bán", name)
                            : Lang.F("{0}: out of {1}", "{0}: hết {1}", name, Goods.Name(missing).ToLowerInvariant());
                        tint = missing == "" ? good : warm;
                    }
                    break;
                }
                case "contract":
                {
                    Contract c = w.contract;
                    if (c == null)
                    {
                        far = Labels.I("clock");
                        near = Lang.T("Merchant: back at dawn", "Thương lái: quay lại lúc bình minh");
                        tint = dim;
                    }
                    else if (!c.accepted)
                    {
                        far = Labels.I("good:" + c.good) + "×" + Num(c.qty) + " → " + coin + Num(c.reward);
                        near = Lang.F("Merchant wants {0} {1}: {2}c", "Thương lái cần {0} {1}: {2} xu", Num(c.qty), Goods.Name(c.good).ToLowerInvariant(), Num(c.reward));
                    }
                    else
                    {
                        far = Labels.I("good:" + c.good) + Num(c.done) + "/" + Num(c.qty);
                        near = Lang.F("Merchant: {0} {1}/{2}, by day {3}", "Thương lái: {0} {1}/{2}, hạn ngày {3}", Goods.Name(c.good), Num(c.done), Num(c.qty), Num(c.due));
                        progress = c.qty > 0 ? (float)c.done / c.qty : 0f;
                        if (Sim.Day(w) >= c.due) tint = warm;
                    }
                    break;
                }
                case "goals":
                {
                    ChapterDef ch = Defs.Chapter(w.chapter);
                    if (ch == null)
                    {
                        far = Labels.I("trophy") + Labels.I("tick");
                        near = Lang.T("The campaign is complete: the frontier is yours.", "Chiến dịch hoàn tất: miền biên cương là của bạn.");
                        tint = good;
                        break;
                    }
                    var parts = new List<string>();
                    foreach (GoalDef g in ch.goals)
                        parts.Add(Labels.I(g.icon) + (Campaign.Met(w, g) ? Labels.I("tick") : Num(Math.Min(Campaign.Have(w, g), g.need)) + "/" + Num(g.need)));
                    far = string.Join("   ", parts.ToArray());
                    near = ChapterTitle(w.chapter);
                    break;
                }
                case "catering":
                {
                    Catering c = w.catering;
                    if (c == null)
                    {
                        far = w.chapter >= Defs.CateringChapter ? Labels.I("clock") : Labels.I("lock");
                        near = w.chapter >= Defs.CateringChapter
                            ? Lang.T("Catering: no order today", "Đặt tiệc: hôm nay chưa có đơn")
                            : Lang.T("Catering opens in chapter 4", "Đặt tiệc mở từ chương 4");
                        tint = dim;
                        break;
                    }
                    var parts = new List<string>();
                    int done = 0, total = 0;
                    foreach (Part p in c.parts)
                    {
                        parts.Add(Labels.I("dish:" + p.dish) + (c.accepted ? Num(p.done) + "/" + Num(p.qty) : "×" + Num(p.qty)));
                        done += p.done;
                        total += p.qty;
                    }
                    far = string.Join("  ", parts.ToArray()) + (c.accepted ? "" : "  → " + coin + Num(c.reward));
                    near = c.accepted
                        ? Lang.F("Catering: {0}/{1} plates, by the end of day {2}", "Đặt tiệc: {0}/{1} đĩa, hạn cuối ngày {2}", Num(done), Num(total), Num(c.due))
                        : Lang.F("Catering order: {0} plates for {1}c", "Đơn đặt tiệc: {0} đĩa, trả {1} xu", Num(total), Num(c.reward));
                    if (c.accepted)
                    {
                        progress = total > 0 ? (float)done / total : 0f;
                        if (Sim.Day(w) >= c.due) tint = warm;
                    }
                    break;
                }
                case "stage":
                {
                    if (Festival.Today(w))
                    {
                        far = Labels.I("tick") + Num(w.festivalServed) + "/" + Num(w.festivalTarget) + "  " + Labels.I("clock") + ClockText(Defs.FestivalCloseHour * 60);
                        near = Festival.Open(w)
                            ? Lang.F("Festival: {0} of {1} dishes, until {2}", "Lễ hội: {0}/{1} món, đến {2}", Num(w.festivalServed), Num(w.festivalTarget), ClockText(Defs.FestivalCloseHour * 60))
                            : Lang.F("The festival opens at {0}", "Lễ hội mở lúc {0}", ClockText(Defs.FestivalOpenHour * 60));
                        progress = w.festivalTarget > 0 ? Math.Min(1f, (float)w.festivalServed / w.festivalTarget) : 0f;
                        tint = Festival.Open(w) ? good : plain;
                    }
                    else
                    {
                        far = Labels.I("trophy");
                        near = Lang.T("The festival is over", "Lễ hội đã kết thúc");
                        tint = dim;
                    }
                    break;
                }
                case "sign":
                    far = "";  // the top bar shows open or closed
                    near = w.restaurantOpen
                        ? Lang.T("Restaurant: open", "Nhà hàng: đang mở cửa")
                        : Lang.T("Restaurant: closed", "Nhà hàng: đã đóng cửa");
                    tint = w.restaurantOpen ? good : dim;
                    break;
                case "travel":
                {
                    // The place's picture behind an arrow; the name only up close.
                    string place = PlaceIcon(s.m.id);
                    string arrow = Labels.I("arrow") + (place != "" ? Labels.I(place) : SceneName(s.m.id));
                    far = arrow;
                    near = "→ " + SceneName(s.m.id);
                    if (Travel.Locked(w, s.m.id))
                    {
                        far = arrow + Labels.I("lock");
                        near = "→ " + SceneName(s.m.id) + " (" + LockedShort(w, s.m.id) + ")";
                        tint = dim;
                    }
                    break;
                }
                case "landmark":
                {
                    bool found = Defs.Found(w, s.m.id);
                    far = found ? Labels.I("tick") : "?";
                    near = LandmarkText(s.m.id, found);
                    tint = found ? good : warm;
                    break;
                }
                case "map":
                    far = Labels.I("map");
                    near = Lang.T("Map: where to go next", "Bản đồ: đi đâu tiếp");
                    break;
                case "tide":
                {
                    bool high = Hazards.HighTide(w);
                    Flood(s, high);
                    string at = ClockText(Hazards.TideAt(w));
                    far = Labels.I("wave") + at;
                    near = high ? Lang.F("High tide until {0}", "Triều cường đến {0}", at) : Lang.F("The tide comes in at {0}", "Thủy triều lên lúc {0}", at);
                    tint = high ? warm : plain;
                    break;
                }
                case "bridge":
                {
                    bool flooded = Hazards.Flooded(w);
                    Flood(s, flooded);
                    double at = Hazards.FloodAt(w);
                    if (flooded)
                    {
                        far = Labels.I("rain") + (at > 0 ? ClockText(at) : "");
                        near = at > 0 ? Lang.F("Bridge flooded until {0}", "Cầu ngập đến {0}", ClockText(at)) : Lang.T("Bridge flooded", "Cầu đang ngập");
                    }
                    else if (at > 0)
                    {
                        far = Labels.I("rain") + ClockText(at);
                        near = Lang.F("Rain at {0}: the bridge will flood", "Mưa lúc {0}: cầu sẽ ngập", ClockText(at));
                    }
                    tint = warm;
                    break;
                }
            }
            if (far == null && near == null) Labels.Remove(s);
            else if (s.m.t != null) Labels.Put(s, s.m.t, far, near, progress, tint);
        }

        private static string Num(int n)
        {
            return n.ToString(CultureInfo.InvariantCulture);
        }

        internal static string ClockText(double minutes)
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
                case "yard": return Lang.T("Woodpile", "Đống gỗ");
                default: return loc ?? "";
            }
        }

        internal static string WorkName(string id)
        {
            switch (id)
            {
                case "mill": return Lang.T("Mill", "Cối xay");
                case "dairy": return Lang.T("Dairy", "Xưởng sữa");
                case "coop": return Lang.T("Hens", "Đàn gà");
                case "barn": return Lang.T("Cow", "Bò sữa");
                case "compost": return Lang.T("Compost", "Phân ủ");
                case "bakery": return Lang.T("Bakery", "Lò bột");
                case "jam": return Lang.T("Jam pot", "Nồi mứt");
                case "pickle": return Lang.T("Pickle crock", "Hũ dưa muối");
                case "dryer": return Lang.T("Drying rack", "Giàn phơi");
                case "sty": return Lang.T("Pig", "Heo");
                case "buns": return Lang.T("Bun table", "Bàn làm bánh mì");
                default: return id ?? "";
            }
        }

        private static string WorkInput(string id)
        {
            switch (id)
            {
                case "mill": return Lang.T("wheat", "lúa mì");   // lower case: it sits mid-sentence
                case "dairy": return Lang.T("2 milk", "2 sữa");
                case "coop": return Lang.T("feed or grain", "thức ăn hoặc thóc");
                case "barn": return Lang.T("2 feed", "2 thức ăn");
                case "bakery": return Lang.T("flour", "bột mì");
                case "buns": return Lang.T("flour", "bột mì");
                case "jam": return Lang.T("2 berries", "2 quả mọng");
                case "pickle": return Lang.T("2 cucumbers and salt", "2 dưa leo và muối");
                case "dryer": return Lang.T("2 mushrooms", "2 nấm");
                case "sty": return Lang.T("2 feed or scraps", "2 thức ăn hoặc rau thừa");
                default: return "";
            }
        }

        internal static string UpgradeName(string id)
        {
            switch (id)
            {
                case "wagon": return Lang.T("Bigger wagon", "Xe hàng lớn hơn");
                case "bed2": return Lang.T("Second farm bed", "Luống đất thứ hai");
                case "sprinkler": return Lang.T("Farm sprinkler", "Vòi tưới tự động");
                case "coldroom": return Lang.T("Better cold room", "Kho lạnh tốt hơn");
                case "tables": return Lang.T("More tables", "Thêm bàn");
                case "coldbox": return Lang.T("Wagon cold box", "Thùng lạnh cho xe");
                case "rod": return Lang.T("Fishing rod", "Cần câu tốt");
                case "decor": return Lang.T("Dining decor", "Trang trí phòng ăn");
                case "oven": return Lang.T("Pizza oven", "Lò nướng pizza");
                case "mill2": return Lang.T("Better mill", "Cối xay tốt hơn");
                case "dairy2": return Lang.T("Better dairy", "Xưởng sữa tốt hơn");
                case "preserve2": return Lang.T("Bigger preserving station", "Trạm bảo quản lớn hơn");
                case "pigpen": return Lang.T("Pig pen", "Chuồng heo");
                default: return id ?? "";
            }
        }

        private static string UpgradeEffect(string id, int value)
        {
            switch (id)
            {
                case "wagon": return Lang.F("the wagon carries {0}", "xe hàng chở được {0} món", value);
                case "bed2": return Lang.T("4 more farm plots", "thêm 4 ô đất trồng");
                case "sprinkler": return Lang.T("the farm plots never dry out", "các ô đất không bao giờ bị khô");
                case "coldroom": return Lang.T("food in the cold room lasts twice as long", "đồ trong kho lạnh để được lâu gấp đôi");
                case "tables": return Lang.F("{0} orders at once and customers come sooner", "{0} đơn cùng lúc và khách đến nhanh hơn", value);
                case "decor": return Lang.T("customers wait a quarter longer", "khách chờ lâu hơn một phần tư");
                case "coldbox": return Lang.T("food in the wagon keeps about three times longer", "đồ trên xe hàng để được lâu gấp khoảng ba lần");
                case "rod": return Lang.T("fish bites last longer and rare fish bite twice as often", "cá cắn câu lâu hơn và cá hiếm cắn gấp đôi");
                case "oven": return Lang.T("cheese pizza can go on the menu", "có thể đưa pizza phô mai vào thực đơn");
                case "mill2": return Lang.T("the mill, bakery and bun tables work faster and hold more", "cối xay, lò bột và bàn làm bánh mì làm nhanh hơn và chứa nhiều hơn");
                case "dairy2": return Lang.T("the dairy works faster and holds more", "xưởng sữa làm nhanh hơn và chứa nhiều hơn");
                case "preserve2": return Lang.T("jam, pickles and drying go faster and hold more", "làm mứt, dưa muối và phơi khô nhanh hơn và chứa nhiều hơn");
                case "pigpen": return Lang.T("a pig for meat: burgers and steamed meat buns", "một con heo cho thịt: bánh burger và bánh bao thịt");
                default: return "";
            }
        }

        internal static string DishName(string id)
        {
            switch (id)
            {
                case "tomato_salad": return Lang.T("Tomato salad", "Salad cà chua");
                case "mushroom_soup": return Lang.T("Mushroom soup", "Súp nấm");
                case "pancake": return Lang.T("Pancakes", "Bánh kếp");
                case "carrot_bun": return Lang.T("Carrot buns", "Bánh bao cà rốt");
                case "steamed_fish": return Lang.T("Steamed fish", "Cá hấp");
                case "pizza": return Lang.T("Cheese pizza", "Pizza phô mai");
                case "honey_cake": return Lang.T("Honey cake", "Bánh mật ong");
                case "cucumber_salad": return Lang.T("Cucumber salad", "Salad dưa leo");
                case "onion_soup": return Lang.T("Onion soup", "Súp hành");
                case "carrot_cake": return Lang.T("Honey carrot cake", "Bánh cà rốt mật ong");
                case "steamed_prawns": return Lang.T("Steamed prawn buns", "Bánh bao tôm");
                case "cucumber_sushi": return Lang.T("Cucumber sushi", "Sushi dưa leo");
                case "steamed_meat": return Lang.T("Steamed meat buns", "Bánh bao thịt");
                case "burger": return Lang.T("Burger", "Bánh burger");
                case "cheeseburger": return Lang.T("Cheeseburger", "Burger phô mai");
                default: return id ?? "";
            }
        }

        internal static string SceneName(string key)
        {
            switch (key)
            {
                case "homestead": return Lang.T("Homestead", "Trang trại");
                case "greenvale": return Lang.T("Greenvale Forest", "Rừng Greenvale");
                case "meadow": return Lang.T("Sunridge Meadow", "Đồng cỏ Sunridge");
                case "festival": return Lang.T("the Festival Grounds", "Sân lễ hội");
                case "coast": return Lang.T("the Forgotten Coast", "Bờ biển bị lãng quên");
                default: return key ?? "";
            }
        }

        internal static string PlaceIcon(string key)
        {
            switch (key)
            {
                case "homestead": return "house";
                case "greenvale": return "pine";
                case "meadow": return "flower";
                case "festival": return "trophy";
                case "coast": return "wave";
                default: return "";
            }
        }

        /// <summary>Why a place cannot be reached yet, in a few words.</summary>
        internal static string LockedShort(World w, string key)
        {
            switch (key)
            {
                case "meadow": return Lang.T("find the old trail sign in Greenvale Forest", "tìm tấm biển đường mòn cũ trong rừng Greenvale");
                case "coast": return Lang.F("the coast road opens in chapter {0}", "đường ra biển mở ở chương {0}", Defs.CoastChapter);
                case "festival":
                    return w != null && w.festivalDay > 0
                        ? Lang.F("open on day {0}", "mở vào ngày {0}", w.festivalDay)
                        : Lang.T("open once the team is invited (chapter 5)", "mở khi cả đội được mời (chương 5)");
                default: return Lang.T("no way there yet", "chưa có đường");
            }
        }

        /// <summary>What puts a dish on the menu boards, in a few words.</summary>
        private static string UnlockText(string unlock)
        {
            if (unlock.StartsWith("chapter:", StringComparison.Ordinal))
                return Lang.F("comes with chapter {0}", "có từ chương {0}", unlock.Substring(8));
            if (Defs.Upgrade(unlock) != null) return Lang.F("needs the {0}", "cần {0}", UpgradeName(unlock));
            if (unlock == Defs.TrailDiscovery) return Lang.T("needs meadow honey: find the old trail in Greenvale Forest", "cần mật ong đồng cỏ: tìm đường mòn cũ trong rừng Greenvale");
            if (unlock == Defs.WreckDiscovery) return Lang.T("a sailor's recipe: search the wreck on the coast", "công thức của thủy thủ: tìm ở xác tàu trên bờ biển");
            return Lang.T("not yet", "chưa có");
        }

        internal static string LandmarkText(string id, bool found)
        {
            if (id == Defs.WreckDiscovery)
                return found
                    ? Lang.T("The wreck: a sailor's log with a cucumber sushi recipe", "Xác tàu: nhật ký thủy thủ có công thức sushi dưa leo")
                    : Lang.T("An old shipwreck", "Một xác tàu cũ");
            return found
                ? Lang.T("Old trail: to Sunridge Meadow", "Đường mòn cũ: tới đồng cỏ Sunridge")
                : Lang.T("An old trail sign", "Tấm biển đường mòn cũ");
        }

        private static int CateringPlates(Catering c)
        {
            int n = 0;
            foreach (Part p in c.parts) n += p.qty;
            return n;
        }

        internal static string ChapterTitle(int n)
        {
            switch (n)
            {
                case 1: return Lang.T("Chapter 1: A New Beginning", "Chương 1: Khởi đầu mới");
                case 2: return Lang.T("Chapter 2: Growing Roots", "Chương 2: Bén rễ");
                case 3: return Lang.T("Chapter 3: Beyond the Borders", "Chương 3: Vượt khỏi biên giới");
                case 4: return Lang.T("Chapter 4: The Golden Age", "Chương 4: Thời hoàng kim");
                case 5: return Lang.T("Chapter 5: The Grand Culinary Festival", "Chương 5: Đại hội ẩm thực");
                case 6: return Lang.T("Legend of the Frontier", "Huyền thoại miền biên cương");
                default: return Lang.T("The frontier is yours", "Miền biên cương là của bạn");
            }
        }

        // One goal in words, for the goal board's Use.
        private static string GoalText(World w, GoalDef g)
        {
            string have = Num(Math.Min(Campaign.Have(w, g), g.need)) + "/" + Num(g.need);
            switch (g.kind)
            {
                case "profit": return Lang.F("days with a profit {0}", "ngày có lãi {0}", have);
                case "upgrades": return Lang.F("upgrades bought {0}", "nâng cấp đã mua {0}", have);
                case "rep": return Lang.F("reputation {0}", "danh tiếng {0}", have);
                case "found": return Lang.T("find the old trail in Greenvale", "tìm đường mòn cũ trong rừng Greenvale");
                case "finds": return Lang.F("rare finds {0}", "phát hiện hiếm {0}", have);
                case "dishes": return Lang.F("every dish served once {0}", "phục vụ mỗi món một lần {0}", have);
            }
            switch (g.key)
            {
                case "served": return Lang.F("dishes served {0}", "món đã phục vụ {0}", have);
                case "harvested": return Lang.F("crops harvested {0}", "lần thu hoạch {0}", have);
                case "made.": return Lang.F("goods made at the workshop {0}", "hàng làm ở xưởng {0}", have);
                case "dish.honey_cake": return Lang.F("honey cake served {0}", "bánh mật ong đã phục vụ {0}", have);
                case "contracts": return Lang.F("merchant contracts filled {0}", "hợp đồng thương lái đã xong {0}", have);
                case "catering": return Lang.F("catering orders filled {0}", "đơn đặt tiệc đã xong {0}", have);
                case "festival": return Lang.T("win the Grand Culinary Festival", "thắng Đại hội ẩm thực");
                default: return have;
            }
        }

        public static void PollUse()
        {
            if (!Frontier.Active) return;
            try
            {
                if (FrontierSync.IsHost) Flush();
                FastList<PlayerIDProvider> all = PlayerIDProvider.s_AllProviders;
                if (all == null) return;
                Swarm(all);
                if (s_use.Count == 0) return;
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

        // Every machine, its own chefs: inside an angry hive's swarm they move at half speed (the game's own movement scale).
        private static void Swarm(FastList<PlayerIDProvider> all)
        {
            World w = Frontier.W;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerIDProvider p = all._items[i];
                PlayerControls c = p != null && p.IsLocallyControlled() ? p.GetComponent<PlayerControls>() : null;
                if (c == null) continue;
                bool inside = false;
                if (w != null)
                    foreach (Slot s in s_slots)
                    {
                        if (s.kind != "forage" || s.good != "honey" || s.m.t == null || !Hazards.Swarming(w, FindNode(w, s.state))) continue;
                        Vector3 d = s.m.t.position - p.transform.position;
                        if (d.x * d.x + d.z * d.z <= Defs.BeeRadius * Defs.BeeRadius) { inside = true; break; }
                    }
                bool slowed = s_stung.Contains(c);
                if (inside && !slowed)
                {
                    c.SetMovementScale(Defs.BeeSlow);
                    s_stung.Add(c);
                }
                else if (!inside && slowed)
                {
                    c.SetMovementScale(1f);
                    s_stung.Remove(c);
                }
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
            if (s.kind == "plot")
            {
                Plot p = FindPlot(w, s.state);
                if (Farm.Locked(w, s.state))
                    Toasts.Push(Lang.F("This plot opens with the {0} upgrade.", "Ô đất này mở khi mua nâng cấp {0}.", UpgradeName("bed2")));
                else if (p == null || p.water < 1)
                    Answer(true, new Op { kind = "water", a = s.state, who = who });   // no question: watering is quick and harmless
                return;
            }
            if (s.kind == "goals")
            {
                ChapterDef ch = Defs.Chapter(w.chapter);
                if (ch == null)
                {
                    Toasts.Push(Lang.T("Every chapter is done. Festivals still come each week, and harder each time.",
                        "Mọi chương đã xong. Lễ hội vẫn đến mỗi tuần, mỗi lần một khó hơn."));
                    return;
                }
                var goals = new List<string>();
                foreach (GoalDef g in ch.goals) goals.Add("- " + GoalText(w, g));
                Toasts.Push(ChapterTitle(w.chapter) + "\n" + string.Join("\n", goals.ToArray()), 8f);
                return;
            }
            if (s.kind == "catering")
            {
                Catering c = w.catering;
                if (c == null)
                    Toasts.Push(w.chapter >= Defs.CateringChapter
                        ? Lang.T("No catering order today. Orders come at dawn now and then.", "Hôm nay chưa có đơn đặt tiệc. Đơn thỉnh thoảng đến lúc bình minh.")
                        : Lang.T("Catering orders come once the restaurant is known (chapter 4).", "Đơn đặt tiệc đến khi nhà hàng đã có tiếng (chương 4)."));
                else if (c.accepted)
                    Toasts.Push(Lang.F("Catering plates come in as tickets while the restaurant is open. Due by the end of day {0}.",
                        "Các đĩa đặt tiệc đến dưới dạng phiếu khi nhà hàng mở cửa. Hạn chót cuối ngày {0}.", c.due));
                else
                    Prompt.Ask(seat, Lang.F("A catering order: {0} plates within {1} days, {2} coins in all: each plate pays its price at the pass, the last one the rest. Missing it costs reputation. Accept?",
                        "Một đơn đặt tiệc: {0} đĩa trong {1} ngày, tổng {2} xu: mỗi đĩa trả giá món khi ra quầy, đĩa cuối trả phần còn lại. Trễ hạn sẽ mất danh tiếng. Nhận đơn?",
                        CateringPlates(c), Defs.CateringDays + 1, c.reward), yes, no, delegate(bool ok)
                    {
                        Answer(ok, new Op { kind = "catering", who = who });
                    });
                return;
            }
            if (s.kind == "work")
            {
                WorkDef d = Defs.Work(s.state);
                Work k = FindWork(w, s.state);
                if (!Works.Open(w, d))
                    Toasts.Push(Lang.F("{0} opens with the {1}.", "{0} mở khi có {1}.", WorkName(d.id), UpgradeName(d.needs)));
                else if (Events.Broken(w, d.id))
                {
                    if (Stocks.Count(w, "yard", "wood") < Defs.RepairWood)
                        Toasts.Push(Lang.F("The {0} needs {1} wood from the woodpile to be repaired.", "{0} cần {1} gỗ từ đống gỗ để sửa.", WorkName(d.id).ToLowerInvariant(), Defs.RepairWood));
                    else
                        Prompt.Ask(seat, Lang.F("Repair the {0} with {1} wood?", "Sửa {0} bằng {1} gỗ?", WorkName(d.id).ToLowerInvariant(), Defs.RepairWood), yes, no, delegate(bool ok)
                        {
                            Answer(ok, new Op { kind = "repair", a = d.id, who = who });
                        });
                }
                else if (d.animal && k != null && (k.water < 1 || k.mess > 0))
                    Answer(true, new Op { kind = "tend", a = d.id, who = who });   // no question: fill the trough, muck out
                else if (d.animal)
                    Toasts.Push(Lang.F("{0}: water and pen are fine, health {1}%. Feed: {2}.", "{0}: nước và chuồng ổn, sức khỏe {1}%. Thức ăn: {2}.",
                        WorkName(d.id), k != null ? (int)Math.Round(k.health * 100) : 100, WorkInput(d.id)));
                else
                    Toasts.Push(Lang.F("{0}: put {1} here; each takes {2} min{3}.", "{0}: đặt {1} vào đây; mỗi mẻ {2} phút{3}.",
                        WorkName(d.id), WorkInput(d.id), (int)Math.Round(Works.Minutes(w, d)),
                        d.dryOnly ? Lang.T(", only while the sky is dry", ", chỉ khi trời khô") : ""));
                return;
            }
            if (s.kind == "landmark")
            {
                if (Defs.Found(w, s.m.id))
                    Toasts.Push(LandmarkText(s.m.id, true));
                else
                    Answer(true, new Op { kind = "discover", a = s.m.id, who = who });   // reading a sign needs no question
                return;
            }
            if (s.kind == "map")
            {
                Map.Open(seat, who);
                return;
            }
            if (s.kind == "menu")
            {
                string dish = s.m.id;
                if (!Menu.Unlocked(w, dish))
                    Toasts.Push(DishName(dish) + ": " + UnlockText(Defs.Dish(dish).unlock));
                else if (Menu.On(w, dish) && Menu.Count(w) <= 1)
                    Toasts.Push(Lang.T("The menu needs at least one dish.", "Thực đơn cần ít nhất một món."));
                else
                    Answer(true, new Op { kind = "menu", a = dish, who = who });   // no question: a board flips back as easily
                return;
            }
            if (s.kind == "contract")
            {
                Contract c = w.contract;
                if (c == null)
                    Toasts.Push(Lang.T("The merchant comes back at dawn with a new offer.", "Thương lái sẽ quay lại lúc bình minh với lời mời mới."));
                else if (c.accepted)
                    Toasts.Push(Lang.F("Put {0} on this board: {1} of {2} delivered. Due by the end of day {3}.",
                        "Đặt {0} lên bảng này: đã giao {1}/{2}. Hạn chót cuối ngày {3}.", Goods.Name(c.good).ToLowerInvariant(), c.done, c.qty, c.due));
                else
                    Prompt.Ask(seat, Lang.F("A merchant wants {0} {1} within {2} days and pays {3} coins. Missing the deadline costs reputation. Accept?",
                        "Một thương lái cần {0} {1} trong {2} ngày và trả {3} xu. Trễ hạn sẽ mất danh tiếng. Nhận hợp đồng?",
                        c.qty, Goods.Name(c.good).ToLowerInvariant(), Defs.ContractDays + 1, c.reward), yes, no, delegate(bool ok)
                    {
                        Answer(ok, new Op { kind = "contract", who = who });
                    });
                return;
            }
            if (s.kind == "upgrade")
            {
                string id = s.m.id;
                int price = Upgrades.NextPrice(w, id);
                if (price <= 0)
                    Toasts.Push(Lang.F("{0}: already fully upgraded.", "{0}: đã nâng cấp tối đa.", UpgradeName(id)));
                else if (w.coins < price)
                    Toasts.Push(Lang.F("{0} needs {1} coins; the team has {2}.", "{0} cần {1} xu; cả đội đang có {2}.", UpgradeName(id), price, w.coins));
                else if (Stocks.Count(w, "yard", "wood") < Upgrades.NextWood(w, id))
                    Toasts.Push(Lang.F("{0} needs {1} wood on the woodpile; it has {2}. Wood comes from the forest and the meadow.",
                        "{0} cần {1} gỗ trên đống gỗ; hiện có {2}. Gỗ lấy từ rừng và đồng cỏ.", UpgradeName(id), Upgrades.NextWood(w, id), Stocks.Count(w, "yard", "wood")));
                else
                {
                    int wood = Upgrades.NextWood(w, id);
                    string q = wood > 0
                        ? Lang.F("{0}: {1}. Buy it for {2} coins and {3} wood?", "{0}: {1}. Mua với giá {2} xu và {3} gỗ?", UpgradeName(id), UpgradeEffect(id, Upgrades.NextValue(w, id)), price, wood)
                        : Lang.F("{0}: {1}. Buy it for {2} coins?", "{0}: {1}. Mua với giá {2} xu?", UpgradeName(id), UpgradeEffect(id, Upgrades.NextValue(w, id)), price);
                    Prompt.Ask(seat, q, yes, no, delegate(bool ok)
                    {
                        Answer(ok, new Op { kind = "upgrade", a = id, who = who });
                    });
                }
                return;
            }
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
            if (key == "festival" && Travel.Locked(w, key))
            {
                Toasts.Push(w.festivalDay > 0
                    ? Lang.F("The festival grounds open on day {0}.", "Sân lễ hội mở vào ngày {0}.", w.festivalDay)
                    : Lang.T("The festival grounds open once the team is invited (chapter 5).", "Sân lễ hội mở khi cả đội được mời (chương 5)."));
                return;
            }
            if (Travel.Locked(w, key))
            {
                Toasts.Push(SceneName(key) + ": " + LockedShort(w, key));
                return;
            }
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
                    case "water":
                        // Only plots of this scene: a request carries the plot's full id.
                        if (op.a == null || !op.a.StartsWith(Frontier.SceneKey + ".", StringComparison.Ordinal)) return false;
                        if (!Farm.Water(w, op.a, op.who ?? "")) return false;
                        FrontierSync.Commit();
                        return true;
                    case "upgrade":
                        if (!Upgrades.Buy(w, op.a, op.who ?? "")) return false;
                        FrontierSync.Commit();
                        return true;
                    case "tend":
                        // The animals all live at home.
                        if (Frontier.SceneKey != "homestead" || !Animals.Tend(w, op.a, op.who ?? "")) return false;
                        FrontierSync.Commit();
                        return true;
                    case "menu":
                        if (!Menu.Toggle(w, op.a, op.who ?? "")) return false;
                        FrontierSync.Commit();
                        return true;
                    case "contract":
                        if (!Contracts.Accept(w, op.who ?? "")) return false;
                        FrontierSync.Commit();
                        return true;
                    case "catering":
                        if (!Caterings.Accept(w, op.who ?? "")) return false;
                        FrontierSync.Commit();
                        return true;
                    case "repair":
                        if (Bind.Find("work", op.a) == null || !Events.Repair(w, op.a, op.who ?? "")) return false;
                        FrontierSync.Commit();
                        return true;
                    case "discover":
                        // Only a landmark of this scene can be read.
                        if (Bind.Find("landmark", op.a) == null || !Discoveries.Add(w, op.a, op.who ?? "")) return false;
                        FrontierSync.Commit();
                        return true;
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
