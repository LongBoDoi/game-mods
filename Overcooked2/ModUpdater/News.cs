using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ModUpdater
{
    /// <summary>
    /// What each release changed, in words for players, one picture each. <see cref="UpdateDialog"/>
    /// shows them once an update is installed. Release.ps1 asks for at least one row per release
    /// and takes out all but the last 5 releases, with their pictures and Chinese.
    ///
    /// To add one: a row at the top of <see cref="All"/> with the coming release's version, the mod's
    /// key in <see cref="Catalog"/>, one or two short sentences on what the player sees or can do now,
    /// and News\&lt;picture&gt;.jpg, 640x360, taken in the game (null: no picture). Then
    /// Overcooked2\tools\langtable.py sync ModUpdater, and fill in the Chinese.
    /// </summary>
    internal static class News
    {
        internal sealed class Change
        {
            internal readonly string Release, Mod, Picture, Text;

            internal Change(string release, string mod, string picture, string text)
            {
                Release = release;
                Mod = mod;
                Picture = picture;
                Text = text;
            }
        }

        private static Change[] All()
        {
            return new[]
            {
                new Change("5.7.21", "CustomLevels", "highland-market", Lang.T(
                    "New level: Highland Market, a village yard among rice terraces, with 100 dishes, grilled skewers among them. It shares a set with Floating Market in More Levels: Markets of Vietnam.",
                    "Màn mới: Chợ vùng cao (Highland Market), sân làng giữa ruộng bậc thang, 100 món, có cả món xiên nướng. Màn này chung bộ với Chợ nổi (Floating Market) trong Thêm màn chơi (More Levels): Chợ Việt Nam (Markets of Vietnam).")),
                new Change("5.7.21", "CustomLevels", "market-halves", Lang.T(
                    "The two halves of Floating Market now mirror each other: the same boards, bins and plates, and as much to cook on each side.",
                    "Hai nửa bếp của Chợ nổi (Floating Market) giờ đối xứng nhau: thớt, thùng rác, đĩa như nhau, và mỗi bên nấu nhiều như nhau.")),
                new Change("5.7.21", "CustomLevels", "market-inside", Lang.T(
                    "In Floating Market you now see each dish while it cooks: its own look inside the pot, pan, fryer or blender.",
                    "Ở Chợ nổi (Floating Market), giờ bạn thấy từng món khi đang nấu: mỗi món có hình riêng trong nồi, chảo, nồi chiên hay máy xay.")),
            };
        }

        /// <summary>What changed after release <paramref name="from"/> up to <paramref name="to"/>,
        /// newest first. An unknown <paramref name="from"/> (the updater before 3.2 didn't note it)
        /// gives the newest release's changes only.</summary>
        internal static List<Change> Between(string from, string to)
        {
            Version last = Parse(to), first = Parse(from);
            var found = new List<Change>();
            foreach (Change change in All())
            {
                Version release = Parse(change.Release);
                if (last == null || release > last) continue;
                if (first == null ? found.Count == 0 || found[0].Release == change.Release : release > first) found.Add(change);
            }
            return found;
        }

        private static Version Parse(string text)
        {
            try { return new Version(text); }
            catch (Exception) { return null; }   // "" or "unknown"; .NET 3.5 has no TryParse
        }

        /// <summary>The picture News\<paramref name="name"/>.jpg built into the DLL, or null. The caller destroys it.</summary>
        internal static Texture2D Picture(string name)
        {
            using (Stream stream = typeof(News).Assembly.GetManifestResourceStream("ModUpdater.news." + name + ".jpg"))
            {
                if (stream == null) return null;
                var data = new byte[stream.Length];
                stream.Read(data, 0, data.Length);   // a resource is in memory: one read gives all of it
                var texture = new Texture2D(2, 2, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp };
                if (ImageConversion.LoadImage(texture, data, true)) return texture;
                UnityEngine.Object.Destroy(texture);
                return null;
            }
        }
    }
}
