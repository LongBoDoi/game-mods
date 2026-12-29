using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Formatters.Binary;
using HarmonyLib;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using Recipes;            // RecipeSave / RecipeHistory (order JSON from clients)
using Recipes.Scoring;
using UnityEngine;

namespace RelayCoop
{
    // Cooking state. Every machine simulates heat, cooling and flavour itself; the owner sends a correction
    // about once a second for each object whose state changed, so the scored result is the owner's.
    public sealed partial class Movables
    {
        private const byte StateOther = 0, StatePart = 1, StateContainer = 2, StateInfinite = 3;

        private static int StateSig(IMovable m)
        {
            try
            {
                unchecked
                {
                    int h = 17;
                    void Mix(float v, float step) { h = h * 31 + Mathf.RoundToInt(v / step); }
                    // Raw values and the past-ideal flags: the game's getters show 100 until the flag is set.
                    void MixAreas(ThermalGoodness tg)
                    {
                        var areas = tg?.Areas;
                        if (areas == null) return;
                        foreach (var a in areas)
                        {
                            Mix(RawVisual(a), 0.5f);
                            Mix(a.VisualThresholdMet ? 1f : 0f, 1f);
                            foreach (var gt in GoodnessTypes.Array) { Mix(a.GetGoodnesPointValue(gt), 0.5f); Mix(a.IsPointThresholdMet(gt) ? 1f : 0f, 1f); }
                        }
                    }
                    // Summed, so a list rebuilt from JSON in another order hashes the same; log scale fires on about a 1% change.
                    void MixFlavours(Dictionary<int, float> fl)
                    {
                        if (fl == null) return;
                        int f = 0;
                        foreach (var kv in fl) f += kv.Key * 31 + Mathf.RoundToInt(Mathf.Log(1f + Mathf.Max(0f, kv.Value)) / 0.01f);
                        h = h * 31 + f;
                    }
                    void MixList(List<ProductPartStats> list)
                    {
                        if (list == null) return;
                        h = h * 31 + list.Count;
#pragma warning disable CS0618
                        foreach (var v in list) if (v != null) { Mix(v.productID, 1f); Mix(v.quantity, 0.5f); MixFlavours(v.takenFlavours); MixAreas(v.thermalGoodness); }
#pragma warning restore CS0618
                    }
                    if (m is ProductPart pp)
                    {
                        var s = pp.stats;
                        if (s == null) return 0;
                        Mix(s.temperature, 1f);
                        Mix(s.quantity, 0.1f);
                        MixAreas(s.thermalGoodness);
                        if (s.takenFlavours != null) foreach (var kv in s.takenFlavours) { Mix(kv.Key, 1f); Mix(kv.Value, 0.01f); }
                        MixList(pp.virtualProductPartStats);
                    }
                    else if (m is Container c)
                    {
                        if (c.PhysicsController != null) Mix(c.PhysicsController.Temperature, 1f);
                        Mix(c.FluidsTemperature, 1f);
                        MixList(c.virtualProductPartStats);
                    }
                    else
                    {
                        if (m.PhysicsController != null) Mix(m.PhysicsController.Temperature, 1f);
                        if (m is InfiniteProduct ip && ip.stats != null) Mix(ip.stats.quantity, 1f);
                        Mix(Lid(m), 1f);
                    }
                    return h;
                }
            }
            catch (Exception) { return 0; }
        }

        // Temperatures in real time: the full state above goes out once a second, and each machine heats and cools
        // its own copy in between, so what the thermometer shows would drift and jump. Ten times a second the owner
        // sends the temperature of every item (and the liquid in every pot) that moved by 0.1 C.
        private static bool tempTick;

        private static float TempOf(IMovable m) => m.PhysicsController != null ? m.PhysicsController.Temperature : 0f;
        private static float FluidTempOf(IMovable m) => m is Container c && c.IsAnyFluid ? c.FluidsTemperature : 0f;

        private static void SendTemps()
        {
            Writer w = null;
            int n = 0;
            foreach (var t in byId.Values)
            {
                if (t.Owner != Local || t.LocalOnly || !Alive(t.M)) continue;
                float a = TempOf(t.M), b = FluidTempOf(t.M);
                if (Mathf.Abs(a - t.SentTemp) < 0.1f && Mathf.Abs(b - t.SentFluid) < 0.1f) continue;
                t.SentTemp = a; t.SentFluid = b;
                if (w == null) { w = Wire.Begin(MovMsg.Temps).Byte(0); n = 0; }
                w.Int(t.Id).Float(a).Float(b);
                if (++n == MaxPerPacket) { SendPoses(w, n); w = null; }
            }
            if (w != null && n > 0) SendPoses(w, n);
        }

        private static void OnTemps(Reader r)
        {
            int n = r.Byte();
            for (int i = 0; i < n; i++)
            {
                int id = r.Int();
                float a = r.Float(), b = r.Float();
                // Unreliable and frequent: only objects we already track, never a rescan.
                if (!byId.TryGetValue(id, out var t) || !Alive(t.M) || r.Origin != t.Owner || t.Owner == Local) continue;
                applying++;
                try
                {
                    SetTemperature(t.M.PhysicsController, a);
                    if (t.M is Container c && c.IsAnyFluid && Mathf.Abs(c.FluidsTemperature - b) > 0.05f) c.SetFluidsTemperature(b);
                }
                catch (Exception e) { Guard.Report("Movables.Temps", e); }
                finally { applying--; }
            }
        }

        private static void SendStates()
        {
            if (Local < 0) return;
            dead.Clear();
            foreach (var t in byId.Values)
            {
                if (!Alive(t.M))
                {
                    // Tracks that never unregister (non-saveable objects, ids that never showed up) expire here.
                    if (t.DeadSince < 0f) t.DeadSince = Now;
                    else if (Now - t.DeadSince > 10f && t.Holder < 0) dead.Add(t);
                    continue;
                }
                if (t.Owner != Local || t.LocalOnly) continue;
                int sig = StateSig(t.M);
                if (sig == t.StateSig) continue;
                t.StateSig = sig;
                try { Session.SendAll(BuildState(t)); }
                catch (Exception e) { Guard.Report("Movables.SendState", e); }
            }
            foreach (var t in dead)
            {
                byId.Remove(t.Id);
                if (t.M != null) byObj.Remove(t.M);
                active.Remove(t);
                remoteGone.Remove(t.Id);
            }
        }

        private static string Json(object o) => JsonConvert.SerializeObject(o, SaveUtility.JsonSerializerSettings);

        private static List<ProductPartStats> StatsList(string json) =>
            string.IsNullOrEmpty(json) ? new List<ProductPartStats>()
                : JsonConvert.DeserializeObject<List<ProductPartStats>>(json, NetSaveBinder.JsonSettings) ?? new List<ProductPartStats>();

        private static readonly AccessTools.FieldRef<ThermalGoodness.ThermalGoodnessArea, float> visualRaw =
            AccessTools.FieldRefAccess<ThermalGoodness.ThermalGoodnessArea, float>("visualValue");

        private static float RawVisual(ThermalGoodness.ThermalGoodnessArea a) => visualRaw(a);

        private static Writer BuildState(Track t, Msg msg = MovMsg.State)
        {
            var m = t.M;
            var w = Wire.Begin(msg).Int(t.Id);
            if (m is ProductPart pp && pp.stats != null)
            {
                var s = pp.stats;
                var areas = s.thermalGoodness?.Areas;
                int n = Math.Min(areas?.Count ?? 0, 255);
                var types = GoodnessTypes.Array;
                w.Byte(StatePart).Float(s.temperature).Float(s.quantity).Byte((byte)n).Byte((byte)types.Length);
                // Raw values with their past-ideal flags: the masked getters would turn overcooked food back into perfect.
                for (int i = 0; i < n; i++)
                {
                    w.Float(RawVisual(areas[i])).Bool(areas[i].VisualThresholdMet);
                    foreach (var gt in types) w.Float(areas[i].GetGoodnesPointValue(gt)).Bool(areas[i].IsPointThresholdMet(gt));
                }
                var fl = s.takenFlavours;
                w.Short((short)(fl?.Count ?? 0));
                if (fl != null) foreach (var kv in fl) w.Int(kv.Key).Float(kv.Value);
                var vps = pp.virtualProductPartStats;
                return w.Str(vps != null && vps.Count > 0 ? Json(vps) : "");
            }
            if (m is Container c)
                return w.Byte(StateContainer).Float(c.PhysicsController != null ? c.PhysicsController.Temperature : 20f)
                    .Float(c.FluidsTemperature).Str(Json(c.virtualProductPartStats));
            float temp = m.PhysicsController != null ? m.PhysicsController.Temperature : 20f;
            if (m is InfiniteProduct ip && ip.stats != null) return w.Byte(StateInfinite).Float(temp).Float(ip.stats.quantity).Byte(Lid(m));
            return w.Byte(StateOther).Float(temp).Byte(Lid(m));
        }

        // Opened and emptied only in the game of whoever holds it: a bottle's cap (bit 0), a can's lid and its food (bits 0, 1),
        // a hand blender switched on in hand (bit 2).
        private static byte Lid(IMovable m)
        {
            if (m is Blender bl) return (byte)(bl.active ? 4 : 0);
            if (m is CannedProduct cp) return (byte)((cp.IsOpened ? 1 : 0) | (cp.IsEmpty ? 2 : 0));
            return (byte)(m is InfiniteProduct ip && ip.capGameObject != null && !ip.capGameObject.activeSelf ? 1 : 0);
        }

        private static void SetLid(IMovable m, byte lid)
        {
            bool open = (lid & 1) != 0;
            if (m is Blender bl)
            {
                // Only on a change: each call replays the switch and motor sounds.
                bool on = (lid & 4) != 0;
                if (bl.active != on) { if (on) bl.StartBlend(); else bl.StopBlend(); }
            }
            else if (m is CannedProduct cp)
            {
                if (cp.IsOpened != open || cp.IsEmpty != ((lid & 2) != 0))
                    cp.ApplySave(new CannedProductSave { isOpened = open, isEmpty = (lid & 2) != 0 });
            }
            else if (m is InfiniteProduct ip && ip.capGameObject != null && ip.capGameObject.activeSelf == open)
            {
                if (open) ip.ForceOpen(); else ip.ForceClose();
            }
        }

        private static void OnState(Reader r) => ApplyState(r, false);

        // forced: a Content message, a change made by someone who could not take the object over (MovablesItems).
        // Everyone applies it, the owner too, who then goes on from it.
        private static void ApplyState(Reader r, bool forced)
        {
            int id = r.Int();
            byte kind = r.Byte();
            var m = Find(id);
            if (m == null) return;
            var t = byId[id];
            if (forced ? t.LocalOnly || r.Origin == Local : r.Origin != t.Owner || t.Owner == Local) return;
            applying++;
            try
            {
                if (kind == StatePart) ApplyPartState(m as ProductPart, r);
                else if (kind == StateContainer)
                {
                    float temp = r.Float(), fluidsTemp = r.Float();
                    var list = StatsList(r.Str());
                    if (m is Container c && Finite(temp) && Finite(fluidsTemp) && list.TrueForAll(v => v == null || (Finite(v.quantity) && v.quantity >= 0f)))
                    {
                        SetTemperature(c.PhysicsController, temp);
                        c.ApplySaveData(list, fluidsTemp);
                        // ApplySaveData can only turn the liquid surface on; an emptied pot is turned off the way the game does.
                        if (c.FluidsQuantity <= 0f && c.WaterSurface != null && c.WaterSurface.Active) c.WaterSurface.Active = false;
                    }
                }
                else
                {
                    SetTemperature(m.PhysicsController, r.Float());
                    if (kind == StateInfinite) { float q = r.Float(); if (m is InfiniteProduct ip && Finite(q) && q >= 0f) SetQuantity(ip, q); }
                    byte lid = r.Byte();
                    Guard.Run("Movables.Lid", () => SetLid(m, lid));
                }
                t.StateSig = StateSig(m);
            }
            finally { applying--; }
        }

        private static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        // Only on a real change: the setter can explode or light things past a threshold.
        private static void SetTemperature(MovablePhysics pc, float v)
        {
            if (pc != null && Mathf.Abs(pc.Temperature - v) > 0.05f) pc.Temperature = v;
        }

        // A bottle or box someone else pours drains only in their game (MayPour): ours takes its amount, and shows it.
        private static void SetQuantity(InfiniteProduct ip, float q)
        {
            if (ip.stats == null || Mathf.Abs(ip.stats.quantity - q) < 0.01f) return;
            ip.stats.quantity = q;
            Guard.Run("Movables.Fill", () =>
            {
                if (ip is InfiniteFluidProductWithFill f) f.SetFillHeight();
                else if (ip is InfiniteSpawnProduct sp)
                {
                    var tv = HarmonyLib.Traverse.Create(sp);
                    float initial = tv.Field("initialProductQuantity").GetValue<float>();
                    if (initial <= 0f) return;
                    float ratio = sp.Quantity / initial;
                    tv.Method("DestroyTillRatioMet", ratio).GetValue();
                    tv.Method("UpdateFillGameObject", ratio).GetValue();
                }
                // A bottle emptied in someone else's hand hides its inside filling the game's way (LiquidProduct.EndAdd).
                else if (ip is LiquidProduct && ip.Quantity <= 0 && !ip.AddingStart) ip.EndAdd();
            });
        }

        private static void ApplyPartState(ProductPart pp, Reader r)
        {
            float temp = r.Float(), qty = r.Float();
            int n = r.Byte(), nt = r.Byte();
            var s = pp != null ? pp.stats : null;
            var areas = s?.thermalGoodness?.Areas;
            var types = GoodnessTypes.Array;
            for (int i = 0; i < n; i++)
            {
                float vis = r.Float();
                bool visMet = r.Bool();
                bool apply = areas != null && i < areas.Count && Finite(vis);
                // The setters below keep the value raw and the flag as sent; SetVisualValue would work the flag out again.
                if (apply) { areas[i].VisualValue = Mathf.Clamp(vis, 0f, 200f); areas[i].VisualThresholdMet = visMet; }
                for (int j = 0; j < nt; j++)
                {
                    float v = r.Float();
                    bool met = r.Bool();
                    if (!apply || j >= types.Length || !Finite(v)) continue;
                    areas[i].SetPointValue(types[j], Mathf.Clamp(v, 0f, 200f));
                    if (met) areas[i].SetPointThresholdMet(types[j]);
                }
            }
            int nf = r.Short();
            var fl = new Dictionary<int, float>();
            for (int i = 0; i < nf; i++) fl[r.Int()] = r.Float();
            string vps = r.Str();
            if (s == null || !Finite(temp) || !Finite(qty) || qty < 0f) return;
            s.temperature = temp;
            s.quantity = qty;
            if (s.takenFlavours == null) s.takenFlavours = fl;
            else { s.takenFlavours.Clear(); foreach (var kv in fl) s.takenFlavours[kv.Key] = kv.Value; }
            pp.virtualProductPartStats = StatsList(vps);
            // Same visual refresh CloneWithNewForm does after copying stats.
#pragma warning disable CS0618
            if (s.thermalGoodness != null) pp.TransformScale(s.thermalGoodness.AverageVisualValue);
#pragma warning restore CS0618
            Guard.Run("Movables.Blend", pp.TriggerBlendTextures);
        }
    }

    // Save packs from other players are untrusted: their $type names and BinaryFormatter type records may only name
    // the game's own save data types (reached from the roots through their fields), primitives and plain collections.
    internal sealed class NetSaveBinder : SerializationBinder, ISerializationBinder
    {
        private static readonly Assembly Game = typeof(MovableSave).Assembly;
        private static readonly string[] Generics =
        {
            "System.Collections.Generic.List`1", "System.Collections.Generic.Dictionary`2", "System.Collections.Generic.KeyValuePair`2",
            "System.Collections.Generic.HashSet`1", "System.Collections.Generic.GenericEqualityComparer`1",
            "System.Collections.Generic.ObjectEqualityComparer`1", "System.Collections.Generic.EnumEqualityComparer`1", "System.Nullable`1",
        };
        private static readonly string[] Assemblies = { "Assembly-CSharp", "mscorlib", "System", "System.Core", "netstandard" };

        private static NetSaveBinder json, binary;
        private static JsonSerializerSettings jsonSettings;

        // SaveUtility.JsonSerializerSettings with the binder.
        public static JsonSerializerSettings JsonSettings => jsonSettings ?? (jsonSettings = new JsonSerializerSettings
        {
            TypeNameHandling = SaveUtility.JsonSerializerSettings.TypeNameHandling,
            NullValueHandling = SaveUtility.JsonSerializerSettings.NullValueHandling,
            ReferenceLoopHandling = SaveUtility.JsonSerializerSettings.ReferenceLoopHandling,
            SerializationBinder = json ?? (json = new NetSaveBinder(true, typeof(MovableSave), typeof(ProductPartStats), typeof(RecipeSave), typeof(RecipeHistory))),
        });

        // Throws unless the bytes hold only binary save types; the game then deserializes them again itself.
        public static void CheckBinary(byte[] data)
        {
            if (binary == null) binary = new NetSaveBinder(false, typeof(MovableSave.BinarySave));
            using (var ms = new MemoryStream(data)) new BinaryFormatter { Binder = binary }.Deserialize(ms);
        }

        private readonly HashSet<Type> allowed = new HashSet<Type>();

        internal NetSaveBinder(bool forJson, params Type[] roots)
        {
            Type[] all;
            try { all = Game.GetTypes(); }
            catch (ReflectionTypeLoadException e) { all = e.Types; }
            var todo = new Stack<Type>(roots);
            while (todo.Count > 0)
            {
                var t = todo.Pop();
                if (t == null) continue;
                if (t.IsArray) { todo.Push(t.GetElementType()); continue; }
                if (t.IsGenericType) foreach (var a in t.GetGenericArguments()) todo.Push(a);
                if (t.Assembly != Game || t.ContainsGenericParameters || typeof(UnityEngine.Object).IsAssignableFrom(t)
                    || typeof(Delegate).IsAssignableFrom(t) || !allowed.Add(t)) continue;
                try
                {
                    for (var b = t; b != null && b.Assembly == Game; b = b.BaseType)
                        foreach (var f in b.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                            if (forJson ? !f.IsDefined(typeof(JsonIgnoreAttribute), true) && (f.IsPublic || f.IsDefined(typeof(JsonPropertyAttribute), true))
                                        : !f.IsNotSerialized)
                                todo.Push(f.FieldType);
                    if (forJson)
                        foreach (var p in t.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                            if (!p.IsDefined(typeof(JsonIgnoreAttribute), true) && (p.GetSetMethod() != null || p.IsDefined(typeof(JsonPropertyAttribute), true)))
                                todo.Push(p.PropertyType);
                    if (!t.IsSealed) foreach (var s in all) if (s != null && s != t && t.IsAssignableFrom(s)) todo.Push(s);
                }
                catch (Exception e) { Log.Warn($"Network save types: skipped the members of {t.FullName}: {e.Message}"); }
            }
            Log.Info($"Network {(forJson ? "JSON" : "binary")} save types allowed: {allowed.Count}");
        }

        private bool IsAllowed(Type t)
        {
            if (t.IsArray) return IsAllowed(t.GetElementType());
            if (t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal) || t == typeof(DateTime) || t == typeof(Guid)) return true;
            if (t.IsGenericType && t.Assembly != Game)
                return Array.IndexOf(Generics, t.GetGenericTypeDefinition().FullName) >= 0 && t.GetGenericArguments().All(IsAllowed);
            return allowed.Contains(t);
        }

        public override Type BindToType(string assemblyName, string typeName)
        {
            Type t = null;
            // Check the assembly before resolving, so a name can't make us load anything new.
            if (assemblyName != null && Array.IndexOf(Assemblies, new AssemblyName(assemblyName).Name) >= 0)
                t = Type.GetType(typeName + ", " + assemblyName, false);
            // Never return null: BinaryFormatter would then resolve the name itself.
            if (t == null || !IsAllowed(t)) throw new SerializationException($"type not allowed in network data: {typeName}, {assemblyName}");
            return t;
        }

        public override void BindToName(Type serializedType, out string assemblyName, out string typeName)
        {
            assemblyName = serializedType.Assembly.GetName().Name;
            typeName = serializedType.FullName;
        }
    }
}
