using System;
using System.IO;
using Mono.Cecil;
using Team17.Online;

namespace ModUpdater
{
    /// <summary>
    /// When dialogs may open, and a mod DLL's version read with Cecil so nothing is loaded.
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
    }
}
