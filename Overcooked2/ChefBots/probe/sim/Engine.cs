// Stand-ins for what the planner files use of Unity, Harmony, the game and the rest of the mod: the same names, and only the members those
// files touch. How the kitchen works is in Kitchen.cs.
using System;
using System.Collections.Generic;
using ChefBots;
using UnityEngine;

namespace UnityEngine
{
    public struct Vector2
    {
        public float x, y;
        public static readonly Vector2 zero;
        public float sqrMagnitude { get { return x * x + y * y; } }
        public float magnitude { get { return (float)Math.Sqrt(sqrMagnitude); } }
        public static bool operator ==(Vector2 a, Vector2 b) { return a.x == b.x && a.y == b.y; }
        public static bool operator !=(Vector2 a, Vector2 b) { return !(a == b); }
    }

    public struct Vector3
    {
        public float x, y, z;
        public static readonly Vector3 zero;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public float sqrMagnitude { get { return x * x + y * y + z * z; } }
        public float magnitude { get { return (float)Math.Sqrt(sqrMagnitude); } }
        public static float Distance(Vector3 a, Vector3 b) { return (a - b).magnitude; }
        public static Vector3 operator +(Vector3 a, Vector3 b) { return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static Vector3 operator -(Vector3 a, Vector3 b) { return new Vector3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static Vector3 operator *(Vector3 a, float k) { return new Vector3(a.x * k, a.y * k, a.z * k); }
        public static bool operator ==(Vector3 a, Vector3 b) { return a.x == b.x && a.y == b.y && a.z == b.z; }
        public static bool operator !=(Vector3 a, Vector3 b) { return !(a == b); }
        public override bool Equals(object o) { return o is Vector3 && (Vector3)o == this; }   // a key in the planner: .NET's own way is slow
        public override int GetHashCode() { return x.GetHashCode() ^ z.GetHashCode(); }
        public string ToString(string f) { return "(" + x.ToString(f) + ", " + y.ToString(f) + ", " + z.ToString(f) + ")"; }
    }

    public struct Bounds
    {
        public Vector3 min, max;
        public Bounds(Vector3 center, Vector3 size) { min = center - size * 0.5f; max = center + size * 0.5f; }
        public Vector3 size { get { return max - min; } set { Vector3 mid = (min + max) * 0.5f; min = mid - value * 0.5f; max = mid + value * 0.5f; } }
        public void Encapsulate(Bounds b) { throw new NotImplementedException(); }   // no station here is made of two shapes
    }

    public static class Mathf
    {
        public static float Abs(float a) { return Math.Abs(a); }
        public static float Min(float a, float b) { return a < b ? a : b; }
        public static int Min(int a, int b) { return a < b ? a : b; }
        public static float Max(float a, float b) { return a > b ? a : b; }
        public static int Max(int a, int b) { return a > b ? a : b; }
        public static int RoundToInt(float a) { return (int)Math.Round(a); }
    }

    public static class Time { public static float time; }
    public class Transform { public Vector3 position; }
    public class Collider { public bool isTrigger, enabled = true; public Bounds bounds; public T GetComponentInParent<T>() where T : class { return null; } }

    public class GameObject
    {
        public T GetComponent<T>() where T : class { return null; }
        private static int s_ids;
        private readonly int id = ++s_ids;
        public string name;
        public Transform transform = new Transform();
        public Collider[] colliders = { };
        public int GetInstanceID() { return id; }
        public bool CompareTag(string tag) { return false; }
        public T[] GetComponentsInChildren<T>() { return colliders as T[]; }
        public override string ToString() { return name; }
    }
}

namespace HarmonyLib
{
    public static class AccessTools { public static System.Reflection.FieldInfo Field(Type type, string name) { return type.GetField(name); } }

    public class Traverse
    {
        private object at;
        public static Traverse Create(object o) { return new Traverse { at = o }; }
        public Traverse Field(string name) { return Create(at.GetType().GetField(name).GetValue(at)); }
        public Traverse Property(string name) { return Create(at.GetType().GetProperty(name).GetValue(at, null)); }
        public T GetValue<T>() { return (T)at; }
    }
}

// --- food: the game compares two foods part by part, in any order; here two that are the same have the same Key, "pot(Meat+Noodles)" ---

public class AssembledDefinitionNode
{
    public string Key;
    public AssembledDefinitionNode Simpilfy() { return this; }   // Kitchen.Make only makes simple ones
    public static bool MatchingAlreadySimple(AssembledDefinitionNode a, AssembledDefinitionNode b) { return a != null && b != null ? a.Key == b.Key : a == b; }
}
public class IngredientAssembledNode : AssembledDefinitionNode
{
    public OrderDefinitionNode m_ingriedientOrderNode;
    public IngredientAssembledNode(OrderDefinitionNode n) { m_ingriedientOrderNode = n; Key = n.name; }
}
public class CompositeAssembledNode : AssembledDefinitionNode { public AssembledDefinitionNode[] m_composition, m_optional; }
public class MixedCompositeAssembledNode : CompositeAssembledNode { }
public class CookedCompositeAssembledNode : CompositeAssembledNode { public CookingStepData m_cookingStep; }
public class CookingStepData { public string m_uID; }
public class PreparationContainer { public OrderDefinitionNode m_ingredientOrderNode; }

// --- the kitchen's things ---

public enum CookingStationType { Invalid, Stove, Fryer, Oven }
public class ServerCookingHandler
{
    public CookingStepData AccessCookingType;
    public CookingStationType Heat;
    public float AccessCookingTime;
    public CookingStationType GetRequiredStationType() { return Heat; }
}
internal class ServerMixingHandler { public Thing Bowl; public float AccessMixingTime = 12f; public bool IsMixed() { return Bowl.Mixed >= 1f; } }
internal class ServerCleanPlateStack { public Thing Top; public int GetSize() { return Top.Pile; } public string GetPlatingStep() { return Top.Plating; } }
public class ServerCarryableItem { }
public class AttachStation { }
public class WorkableItem { public GameObject GetNextPrefab() { return null; } }   // food here says itself what it chops into
public class CookablePreparationContainer { }
public class CookingHandler { public CookingStationType m_stationType; }
public class PickupItemSpawner { public GameObject m_itemPrefab; }
public class PlayerControls { public GameObject gameObject = new GameObject(); public Transform transform { get { return gameObject.transform; } } }
public class TeamMonitor { public class TeamScoreStats { public int Score, TotalMultiplier, Dishes, Burnt, Expired, Wrong, Dropped; } }
public struct OrderID { public uint m_id; }
public struct GridIndex { public int X, Y, Z; public GridIndex(int x, int y, int z) { X = x; Y = y; Z = z; } }
public class GridManager
{
    private static readonly GameObject Wall = new GameObject();
    public GameObject GetGridOccupant(GridIndex i) { return Kitchen.Floor(i.X, i.Z) ? null : Wall; }
    public Vector3 GetPosFromGridLocation(GridIndex i) { return Kitchen.Tile(i.X, i.Z); }
}
internal class ServerKitchenFlowControllerBase { public PlateReturnController m_plateReturnController = new PlateReturnController(); }
internal class PlateReturnController   // when a plate comes back, and where
{
    public List<KeyValuePair<float, Station>> m_platesToReturn = new List<KeyValuePair<float, Station>>();
}

// --- the round's menu as Ahead.cs reads it: every dish. It finds no odds for the next orders (CumulativeFrequencies) and guesses none; with
// the board always full it would never use a guess ---

public class OrderDefinitionNode { public string name, m_platingStep, Zone; public AssembledDefinitionNode Simple; public int Score; }
public class RecipeList { public class Entry { public OrderDefinitionNode m_order; } public Entry[] m_recipes; }
public class RoundData { public RecipeList m_recipes; }
public class BossRoundData : RoundData { }
public class ScriptedRoundData : RoundData { public RecipeList.Entry[] m_manualOrder; }
public class DynamicRoundData : RoundData { public class Phase { public RecipeList Recipes; } public Phase[] Phases; }
public class RoundInstance { public int RecipeCount; public int[] CumulativeFrequencies; }
public class ServerOrderControllerBase { public RoundData m_roundData; public RoundInstance m_roundInstanceData; public int m_maxOrdersAllowed; }

namespace ChefBots
{
    internal static class Plugin
    {
        internal static class Log
        {
            internal static void LogInfo(string s) { if (Brain.Trace) Kitchen.Log(s); }
            internal static void LogError(string s) { throw new Exception(s); }
        }
        internal static void Fail(string where, Exception error) { throw new Exception(where, error); }   // an error in the planner ends the run
    }

    internal static class Team
    {
        internal static readonly List<Bot> Bots = new List<Bot>();
        internal static bool IsBot(GameObject chef) { return true; }
    }

    // the mod's files for rafts, walkways, cannons, lilies, sauces, pizza and campfires: nothing of that here
    internal static class Lilies { internal static bool On(int cell) { return false; } }
    internal static class Reel { internal const int Far = 60; internal const float Step = 0.25f; internal static void Run() { } internal static void Refresh() { } internal static bool Unread(Transform t) { return false; } }
    internal sealed class Stop { internal float From, To; internal bool Passes; }
    internal sealed class Block { }
    internal static partial class Brain
    {
        private static void Guns() { }
        private static void Packs() { }
        private static void Sauces() { }
        private static void Coal() { }
        private static readonly Dictionary<GameObject, AssembledDefinitionNode> s_dipNow = new Dictionary<GameObject, AssembledDefinitionNode>();
        private static void Ferry() { }
        private static void Pilot() { }
        private static void Stoke(Thing v, float prio, string why) { }
        private static void Kindle(Thing v, float prio, string why) { }
        private static Station FuelCrate() { return null; }
        private static bool Burns(AssembledDefinitionNode n) { return false; }
        private static bool Unservable(Ticket t) { return false; }
        private static bool Cooks(Ticket t) { return false; }
        private static bool Stranded(Thing t) { return false; }
        private static bool Adrift(Thing t, bool cooks) { return false; }
        private static bool Usable(Thing t) { return Mine(t); }
        private static float Rides(Thing t) { return 0f; }
        private static bool Afar(Station s) { return false; }
        private static int Crew() { return -1; }
        private static readonly List<Station> s_helms = new List<Station>();
        private static bool Ferried { get { return false; } }
        private static bool Meets { get { return false; } }
        private static bool Homeward(Station pot, Station pass) { return false; }
        private static void Blocks() { }
        private static void Haul() { }
        private static void Ask(Station s, float prio) { }
        internal static void Berthed(Station s, Vector3 off, List<int> into) { }
        private static bool Scarce(int deck) { return false; }
        private static bool Passing(Thing t) { return false; }
        private static bool Leads(Station belt, int hall) { return false; }
        private static bool Joins(int from, int to) { return false; }
        private static bool ToBelt(Thing t) { return false; }
        private static bool GoesBy(Thing t, bool own) { return false; }
        private static bool ToPass(Thing t, float prio, string why) { return true; }
        private static bool PressFor(AssembledDefinitionNode part, float prio, string why) { return false; }
        private static bool Dip(AssembledDefinitionNode part, Thing into, float prio, string why) { return false; }
        private static bool Saucy(AssembledDefinitionNode p) { return false; }

        // nor of kitchens that change their layout (Reels.cs, Shift.cs, Along.cs)
        private static readonly List<Station> s_shifters = new List<Station>();
        private static readonly List<object> s_layouts = new List<object>();
        private static Nav s_shiftersOf;
        private static readonly bool s_along = false;
        private const float Near = float.MaxValue;
        private static void Foresee() { }
        private static void Shifters() { s_shiftersOf = Nav; }
        private static void Shift() { }
        private static void Along() { }
        private static bool Elsewhere(Station s) { return false; }
        private static bool Walled(Station s) { return s.Stand.Count == 0; }
        private static bool Deserts(Bot b, Job j, float secs, HashSet<Bot> gone) { return false; }
        private const bool Turning = false;
        private static bool s_button;
        private static bool Slides(Station s) { return false; }
        private static bool Sinks(Station s) { return false; }
        private static readonly object s_layout = null;
        private static bool Belts(object layout, Job j) { return false; }
        private static bool Rests(Job j) { return false; }
        private static bool Minds(Bot b, Job j) { return false; }
        private static void Posts() { }
        private static bool Strays(Bot b, Job j, float secs) { return false; }
        private static Job Post(Bot b) { return null; }
        private static void Shove(Station s, float prio, string why) { }
        private static bool Later(Station s) { return false; }
        private static float Leaves(Station s, float burns) { return float.MaxValue; }
        private static float Soon(Station s, Vector3 near) { return Away(s.Pos, near); }
        private static bool Belted() { return false; }
        private static bool Ends(Station belt) { return false; }
        private static Station RunsInto(Station belt) { return null; }
        private static bool CutOff(Thing t, Station dest) { return false; }
        private static bool OnThisSide(AssembledDefinitionNode part, Station dest) { return false; }
        private static Station BoardFor(Thing raw, Station crate, Vector3 goal) { return FreeSlot(Spot.Board, raw != null ? raw.Pos : crate.Pos, null, null, null, goal); }
        private static Job Board(Bot b) { return null; }
        private const string ByCounter = "đi cùng quầy: ";
        private static bool Theirs(Bot b, Job j) { return false; }
        private static bool Strait() { return false; }
        private static bool Abroad(Thing pot, Thing plate) { return false; }
        private static bool Apart(Station a, Station b) { return false; }
    }
}
