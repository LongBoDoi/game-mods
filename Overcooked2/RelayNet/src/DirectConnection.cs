using System;
using System.Runtime.InteropServices;
using Steamworks;

namespace RelayNet
{
    /// <summary>
    /// The DirectConnection setting: lets Steam try a direct UDP path to the other player (ICE)
    /// beside the relay, and switch to it when it measures faster. Between neighbouring countries
    /// that can save 5–20 ms; it saves nothing when the relay route is already the shortest, or
    /// when a router blocks direct UDP, and the relay then stays in use as before.
    ///
    /// A direct path shows each player's IP address to the other, so it is opt-in. Off, RelayNet
    /// leaves Steam's own default alone (the Steam client's setting decides), as 1.0 did. Both
    /// players should turn it on: each side only offers the address types it allows.
    ///
    /// It is one global value of ISteamNetworkingUtils ("SteamNetworkingUtils004"), set through
    /// the C++ vtable like SteamMessages, before any relay session of the online session opens.
    /// Slots and values are from the Steamworks SDK headers (isteamnetworkingutils.h,
    /// steamnetworkingtypes.h); the interface version string pins that layout, and the name the
    /// interface gives for the value is checked before anything is written.
    /// </summary>
    internal static class DirectConnection
    {
        internal const string InterfaceVersion = "SteamNetworkingUtils004";

        // vtable slots of ISteamNetworkingUtils004, in declaration order (InitRelayNetworkAccess
        // and the SetGlobalConfigValue* shortcuts are inline, not virtual)
        private const int SlotSetConfigValue = 16;
        private const int SlotGetConfigValue = 17;
        private const int SlotGetConfigValueInfo = 18;

        private const int ConfigIceEnable = 104;   // k_ESteamNetworkingConfig_P2P_Transport_ICE_Enable
        private const int ScopeGlobal = 1;         // k_ESteamNetworkingConfig_Global
        private const int TypeInt32 = 1;           // k_ESteamNetworkingConfig_Int32
        private const int IcePrivate = 2;          // k_nSteamNetworkingConfig_P2P_Transport_ICE_Enable_Private
        private const int IcePublic = 4;           // k_nSteamNetworkingConfig_P2P_Transport_ICE_Enable_Public
        private const int GetOK = 1, GetOKInherited = 2;
        private const string ExpectedName = "P2P_Transport_ICE_Enable";

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)]
        private delegate bool SetC(IntPtr self, int value, int scope, IntPtr scopeObj, int dataType, IntPtr arg);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.I1)]
        private delegate bool SetS(IntPtr self, int value, int scope, IntPtr scopeObj, int dataType, IntPtr arg);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int GetC(IntPtr self, int value, int scope, IntPtr scopeObj, IntPtr outType, IntPtr result, IntPtr size);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetS(IntPtr self, int value, int scope, IntPtr scopeObj, IntPtr outType, IntPtr result, IntPtr size);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr InfoC(IntPtr self, int value, IntPtr outType, IntPtr outScope);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate IntPtr InfoS(IntPtr self, int value, IntPtr outType, IntPtr outScope);

        private static IntPtr iface, buffer;
        private static SetC setC; private static SetS setS;
        private static GetC getC; private static GetS getS;
        private static InfoC infoC; private static InfoS infoS;
        private static string error;
        private static bool wrote;          // we changed Steam's value this run
        private static int applied = int.MinValue;
        private static int readBack = int.MinValue;

        /// <summary>Direct connections are allowed on this machine right now, as Steam reads its setting back.</summary>
        internal static bool On
        {
            get { return applied == (IcePrivate | IcePublic) && (readBack & applied) == applied; }
        }

        /// <summary>Turning it on failed this run (the log says why).</summary>
        internal static bool Failed
        {
            get { return error != null; }
        }

        /// <summary>
        /// Puts Steam's ICE setting where the DirectConnection option wants it. Called when an
        /// online session opens, before any relay session with a player; changes apply to relay
        /// sessions opened after it. SteamMessages.Init must have succeeded.
        /// </summary>
        internal static void Apply(bool on)
        {
            if (!on && !wrote) return;   // never touched: Steam's own default stays
            int want = on ? IcePrivate | IcePublic : int.MinValue;
            if (want == applied) return;
            if (!SteamMessages.Ready) return;   // the relay itself is off this session
            if (!Init())
            {
                if (on) Plugin.Log.LogWarning("DirectConnection: không bật được kết nối trực tiếp (" + error + "), vẫn dùng relay.");
                return;
            }
            try
            {
                bool ok;
                if (on)
                {
                    Marshal.WriteInt32(buffer, 0, want);
                    ok = Set(buffer);
                }
                else
                {
                    ok = Set(IntPtr.Zero);   // NULL at global scope: back to Steam's default
                }
                if (!ok)
                {
                    if (on) error = "Steam từ chối đặt " + ExpectedName;
                    Plugin.Log.LogWarning("DirectConnection: Steam từ chối đặt " + ExpectedName + ".");
                    return;
                }
                wrote = true;
                applied = want;
                int now;
                bool got = Read(out now);
                readBack = got ? now : int.MinValue;
                string read = got ? now.ToString() : "?";
                Plugin.Log.LogInfo(on
                    ? "DirectConnection: cho Steam thử kết nối trực tiếp (ICE riêng + công khai), giá trị đọc lại " + read + "."
                    : "DirectConnection: trả cài đặt kết nối trực tiếp về mặc định của Steam (đọc lại " + read + ").");
            }
            catch (Exception e)
            {
                error = e.Message;
                Plugin.Log.LogWarning("DirectConnection: " + e.Message);
            }
        }

        private static bool Init()
        {
            if (iface != IntPtr.Zero) return true;
            if (error != null) return false;
            try
            {
                IntPtr found = SteamClient.GetISteamGenericInterface(
                    SteamAPI.GetHSteamUser(), SteamAPI.GetHSteamPipe(), InterfaceVersion);
                if (found == IntPtr.Zero) { error = "Steam không có " + InterfaceVersion; return false; }

                if (SteamMessages.ThisCall)
                {
                    setS = (SetS)SteamMessages.Method(found, SlotSetConfigValue, typeof(SetS));
                    getS = (GetS)SteamMessages.Method(found, SlotGetConfigValue, typeof(GetS));
                    infoS = (InfoS)SteamMessages.Method(found, SlotGetConfigValueInfo, typeof(InfoS));
                }
                else
                {
                    setC = (SetC)SteamMessages.Method(found, SlotSetConfigValue, typeof(SetC));
                    getC = (GetC)SteamMessages.Method(found, SlotGetConfigValue, typeof(GetC));
                    infoC = (InfoC)SteamMessages.Method(found, SlotGetConfigValueInfo, typeof(InfoC));
                }
                buffer = Marshal.AllocHGlobal(32);
                for (int i = 0; i < 32; i++) Marshal.WriteByte(buffer, i, 0);

                // The name Steam gives value 104 proves the slots and the enum before any write.
                IntPtr name = SteamMessages.ThisCall
                    ? infoS(found, ConfigIceEnable, IntPtr.Zero, IntPtr.Zero)
                    : infoC(found, ConfigIceEnable, IntPtr.Zero, IntPtr.Zero);
                string got = name == IntPtr.Zero ? null : Marshal.PtrToStringAnsi(name);
                if (got != ExpectedName)
                {
                    error = "giá trị " + ConfigIceEnable + " của Steam tên là \"" + (got ?? "null") + "\", không phải " + ExpectedName;
                    return false;
                }
                iface = found;
                return true;
            }
            catch (Exception e)
            {
                error = "không mở được " + InterfaceVersion + ": " + e.Message;
                return false;
            }
        }

        private static bool Set(IntPtr arg)
        {
            return SteamMessages.ThisCall
                ? setS(iface, ConfigIceEnable, ScopeGlobal, IntPtr.Zero, TypeInt32, arg)
                : setC(iface, ConfigIceEnable, ScopeGlobal, IntPtr.Zero, TypeInt32, arg);
        }

        /// <summary>Steam's effective global value, as it reads it back.</summary>
        private static bool Read(out int value)
        {
            value = 0;
            // buffer: [0] result int32, [8] data type, [16] size_t in/out
            Marshal.WriteInt32(buffer, 0, 0);
            Marshal.WriteInt32(buffer, 8, 0);
            if (IntPtr.Size == 8) Marshal.WriteInt64(buffer, 16, 4); else Marshal.WriteInt32(buffer, 16, 4);
            IntPtr result = buffer, type = new IntPtr(buffer.ToInt64() + 8), size = new IntPtr(buffer.ToInt64() + 16);
            int got = SteamMessages.ThisCall
                ? getS(iface, ConfigIceEnable, ScopeGlobal, IntPtr.Zero, type, result, size)
                : getC(iface, ConfigIceEnable, ScopeGlobal, IntPtr.Zero, type, result, size);
            if (got != GetOK && got != GetOKInherited) return false;
            value = Marshal.ReadInt32(result, 0);
            return true;
        }
    }
}
