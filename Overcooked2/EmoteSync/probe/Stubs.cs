// A pretend Steam and game for NetSim: just what EmoteNet calls, with one shared clock and delivery delays.
using System;
using System.Collections.Generic;
using System.Linq;

public static class World
{
    public const float Hop = 0.04f, NewConnection = 3f, LobbyData = 2f;
    public class Event { public float At; public Action Do; }
    public static float Now;
    public static ulong Self, Host;
    public static List<ulong> Members = new List<ulong>();
    public static List<Event> Queue = new List<Event>();
    public static Dictionary<string, string> Data = new Dictionary<string, string>();
    public static Dictionary<ulong, Action<ulong, byte[]>> Receive = new Dictionary<ulong, Action<ulong, byte[]>>();
    public static List<string> Shown = new List<string>();
    public static void Later(float delay, Action what) { Queue.Add(new Event { At = Now + delay, Do = what }); }
}

namespace Steamworks
{
    public struct CSteamID
    {
        public ulong m_SteamID;
        public static readonly CSteamID Nil = new CSteamID();
        public CSteamID(ulong id) { m_SteamID = id; }
        public bool IsValid() { return m_SteamID != 0; }
        public bool IsLobby() { return m_SteamID == 99; }
        public static bool operator ==(CSteamID a, CSteamID b) { return a.m_SteamID == b.m_SteamID; }
        public static bool operator !=(CSteamID a, CSteamID b) { return a.m_SteamID != b.m_SteamID; }
        public override bool Equals(object o) { return o is CSteamID && (CSteamID)o == this; }
        public override int GetHashCode() { return m_SteamID.GetHashCode(); }
    }
    public static class SteamUser { public static CSteamID GetSteamID() { return new CSteamID(World.Self); } }
    public static class SteamMatchmaking
    {
        public static int GetNumLobbyMembers(CSteamID lobby) { return World.Members.Count; }
        public static CSteamID GetLobbyMemberByIndex(CSteamID lobby, int i) { return new CSteamID(World.Members[i]); }
        public static CSteamID GetLobbyOwner(CSteamID lobby) { return new CSteamID(World.Host); }
        public static string GetLobbyMemberData(CSteamID lobby, CSteamID member, string key)
        {
            string value;
            return World.Data.TryGetValue(member.m_SteamID + key, out value) ? value : "";
        }
        public static void SetLobbyMemberData(CSteamID lobby, string key, string value)
        {
            string slot = World.Self + key;
            World.Later(World.LobbyData, () => World.Data[slot] = value);
        }
    }
}

namespace Team17.Online
{
    public interface IOnlinePlatformManager { object OnlineMultiplayerSessionCoordinator(); }
    public class Platform : IOnlinePlatformManager
    {
        private readonly object coordinator = new SteamOnlineMultiplayerSessionCoordinator();
        public object OnlineMultiplayerSessionCoordinator() { return coordinator; }
    }
    public static class OnlineMultiplayerConfig { public static uint MaxTransportMessageSize { get { return 1024u; } } }
    public class SteamOnlineMultiplayerSessionCoordinator
    {
        public Steamworks.CSteamID m_lobbyId = new Steamworks.CSteamID(99);
        public SteamOnlineMultiplayerSessionTransportCoordinator m_transportCoordinator = new SteamOnlineMultiplayerSessionTransportCoordinator();
        public object Members() { return this; }
    }
    public class SteamOnlineMultiplayerSessionTransportCoordinator
    {
        // The game keeps a connection between each client and the host only; any other has to be opened first.
        public bool SendData(Steamworks.CSteamID to, byte[] data, int size, bool reliable)
        {
            ulong from = World.Self;
            bool open = from == World.Host || to.m_SteamID == World.Host;
            World.Later(open ? World.Hop : World.NewConnection, () => World.Receive[to.m_SteamID](from, data));
            return true;
        }
    }
}

namespace UnityEngine
{
    public static class Time { public static float realtimeSinceStartup { get { return World.Now; } } }
    public static class Mathf { public static int Clamp(int v, int a, int b) { return Math.Max(a, Math.Min(b, v)); } }
    public struct Color { public float r, g, b, a; public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; } }
    public struct Color32
    {
        public byte r, g, b, a;
        public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static implicit operator Color32(Color c) { return new Color32((byte)(c.r * 255), (byte)(c.g * 255), (byte)(c.b * 255), (byte)(c.a * 255)); }
        public static implicit operator Color(Color32 c) { return new Color(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f); }
    }
}

namespace HarmonyLib
{
    public static class AccessTools { public static System.Reflection.FieldInfo Field(Type t, string name) { return t.GetField(name); } }
}

public static class SteamPlayerManager { public static bool Initialized { get { return true; } } }
public static class GameUtils
{
    private static readonly Team17.Online.Platform platform = new Team17.Online.Platform();
    public static T RequestManagerInterface<T>() where T : class { return platform as T; }
}
public static class Localization { public static bool Get(string key, out string text) { text = null; return false; } }
public enum GameOneShotAudioTag
{
    UIEmoteCooking, UIEmoteServing, UIEmoteWashUp, UIEmotePrep, UIEmoteOk, UIEmoteCelebrate, UIEmoteSwear,
    UIEmoteDisappointed, UIEmoteHi, UIEmoteGreatJob
}
