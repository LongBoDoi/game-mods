using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using BepInEx;
using Mono.Cecil;
using Team17.Online;

namespace ModUpdater
{
    /// <summary>
    /// What a downloaded release would change, read from its DLLs with Cecil so nothing is loaded.
    /// Nothing is swapped in the running game: the helper replaces the files after the game closes
    /// and the new versions start with the next launch.
    /// </summary>
    internal static class StagedRelease
    {
        /// <summary>Main menu, not in an online room: when Mod Updater's dialogs may open. Game
        /// types are touched only in here, so a game update that moved them makes this false
        /// instead of breaking the mod.</summary>
        internal static bool SafeNow()
        {
            try { return OnMainMenu(); }
            catch { return false; }
        }

        private static bool OnMainMenu()
        {
            if (T17FrontendFlow.Instance == null) return false;
            IOnlinePlatformManager platform = GameUtils.RequestManagerInterface<IOnlinePlatformManager>();
            IOnlineMultiplayerSessionCoordinator session = platform == null ? null : platform.OnlineMultiplayerSessionCoordinator();
            return session == null || session.Members() == null;
        }

        /// <summary>One installed mod the downloaded release changes.</summary>
        internal sealed class Change
        {
            internal string Name;
            internal string OldVersion;
            internal string NewVersion;
        }

        /// <summary>
        /// Every mod DLL in <paramref name="stagedDir"/> whose mod is installed
        /// (BepInEx\plugins\&lt;Mod&gt;\&lt;Mod&gt;.dll) and differs from the file there. Mods that
        /// are not installed are left out: an update never adds one.
        /// </summary>
        internal static List<Change> Changes(string stagedDir)
        {
            var changes = new List<Change>();
            if (!Directory.Exists(stagedDir)) return changes;
            foreach (string staged in Directory.GetFiles(stagedDir, "*.dll"))
            {
                string mod = Path.GetFileNameWithoutExtension(staged);
                string installed = Path.Combine(Path.Combine(Paths.PluginPath, mod), mod + ".dll");
                try
                {
                    if (!File.Exists(installed)) continue;
                    string guid, name, version, oldGuid, oldName, oldVersion;
                    if (!ReadPlugin(staged, out guid, out name, out version)) continue;
                    if (Hash(installed) == Hash(staged)) continue;
                    if (!ReadPlugin(installed, out oldGuid, out oldName, out oldVersion) || oldGuid != guid) oldVersion = "?";
                    changes.Add(new Change { Name = name, OldVersion = oldVersion, NewVersion = version });
                }
                catch (Exception error)
                {
                    Plugin.Log.LogWarning("Không đọc được " + Path.GetFileName(staged) + " trong bản tải về: " + error.Message);
                }
            }
            changes.Sort(delegate(Change a, Change b) { return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); });
            return changes;
        }

        /// <summary>The [BepInPlugin] of a DLL on disk, without loading it.</summary>
        internal static bool ReadPlugin(string path, out string guid, out string name, out string version)
        {
            guid = name = version = null;
            using (AssemblyDefinition assembly = AssemblyDefinition.ReadAssembly(path))
            {
                foreach (TypeDefinition type in assembly.MainModule.Types)
                    foreach (CustomAttribute attribute in type.CustomAttributes)
                    {
                        if (attribute.AttributeType.FullName != "BepInEx.BepInPlugin" || attribute.ConstructorArguments.Count < 3) continue;
                        guid = attribute.ConstructorArguments[0].Value as string;
                        name = attribute.ConstructorArguments[1].Value as string;
                        version = attribute.ConstructorArguments[2].Value as string;
                        return guid != null;
                    }
            }
            return false;
        }

        private static string Hash(string path)
        {
            using (var sha = SHA1.Create()) return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path)));
        }
    }
}
