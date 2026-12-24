// The rest of Emote Sync as one pretend machine of NetSim sees it: every emote it would show goes to World.Shown.
using System;
using System.Globalization;
using Steamworks;

namespace EmoteSync
{
    internal sealed class Setting { public bool Value = true; }
    internal static class Plugin { internal static Setting Enabled = new Setting(); }
    internal static class HostTools
    {
        internal enum Mode { Keep = 0, CustomText = 1, VoicePackName = 2 }
        internal static EmoteProfile ReadLocal() { return new EmoteProfile(); }
        internal static int EmoteForDefaultText(string shown) { return Emotes.None; }
    }
    internal static class EmoteView
    {
        internal static void LogOnce(string where, Exception error) { throw new Exception(where, error); }
        internal static void RemoteEmote(CSteamID from, SentEmote sent)
        {
            World.Shown.Add(string.Format(CultureInfo.InvariantCulture, "{0}<{1} {2} @{3:0.00}", World.Self, from.m_SteamID, sent.Text, World.Now));
        }
    }
    public static class Node
    {
        public static void Tick(bool enabled) { Plugin.Enabled.Value = enabled; EmoteNet.Tick(enabled); }
        public static void Emote(string text)
        {
            EmoteNet.Publish(new SentEmote { Wheel = "e12", Option = 1, Emote = 1, Mode = HostTools.Mode.CustomText, Text = text });
        }
        public static void Receive(ulong from, byte[] data)
        {
            if (!EmoteNet.TakeGamePacket(new CSteamID(from), data, data.Length)) World.Shown.Add("LEAKED INTO THE GAME");
        }
        public static byte[] Forged(ulong origin)
        {
            string value = new SentEmote { Seq = int.MaxValue, Wheel = "e12", Text = "forged", Origin = origin }.Format();
            return System.Text.Encoding.UTF8.GetBytes("\0?EMS" + value);
        }
    }
}
