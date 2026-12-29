using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using BepInEx;
using LevelEditorStub;
using UnityEngine;

namespace LevelBrowser
{
    /// <summary>
    /// Level pictures for the level grid. A level that still holds its screenshot (OC2DIYLevel on
    /// its own) gives it at once. Under DIYLevel FastInit the menu's levels hold none, so the
    /// picture is found with <see cref="BundleIndex"/>, loaded alone from the set's info bundle,
    /// shrunk, and kept as a JPEG in BepInEx/cache/LevelBrowser: later visits read that file.
    /// Work runs only while the grid is on screen; <see cref="Abort"/> drops the bundle at once so
    /// it is never held when FastInit loads the set for a level that was picked.
    /// </summary>
    internal static class Thumbnails
    {
        private const int Width = 384;
        internal static MonoBehaviour Host;
        /// <summary>Goes up whenever a picture is ready or work is dropped: cards look again.</summary>
        internal static int Version;
        private static readonly Dictionary<string, Sprite> done = new Dictionary<string, Sprite>();
        private static readonly List<KeyValuePair<string, string>> pending = new List<KeyValuePair<string, string>>();
        private static readonly Dictionary<string, Dictionary<string, string>> indexes = new Dictionary<string, Dictionary<string, string>>();
        private static AssetBundle held;
        private static int generation;
        private static bool running;

        /// <summary>The level's picture, or null while it loads or when it has none.</summary>
        internal static Sprite Find(string setPath, LevelInfoSO level)
        {
            if (level == null) return null;
            if (level.screenshot != null) return level.screenshot;
            if (string.IsNullOrEmpty(setPath) || string.IsNullOrEmpty(level.sceneName)) return null;
            Sprite sprite;
            if (done.TryGetValue(Key(setPath, level.sceneName), out sprite)) return sprite;
            var job = new KeyValuePair<string, string>(setPath, level.sceneName);
            if (!pending.Contains(job)) pending.Add(job);
            if (!running && Host != null)
            {
                running = true;
                Host.StartCoroutine(Work(generation));
            }
            return null;
        }

        /// <summary>A set's cover: the picture of its first level that has one, or null while
        /// those are still loading.</summary>
        internal static Sprite Cover(string setPath, LevelInfoSO[] levels)
        {
            if (levels == null) return null;
            foreach (LevelInfoSO level in levels)
            {
                if (level == null || level.screenshot == null && string.IsNullOrEmpty(level.sceneName)) continue;
                Sprite sprite = Find(setPath, level);
                if (sprite != null) return sprite;
                // Not known yet: wait for it rather than asking for every level of the set at once.
                if (string.IsNullOrEmpty(setPath) || !done.ContainsKey(Key(setPath, level.sceneName))) return null;
            }
            return null;
        }

        /// <summary>Stops loading and lets go of any bundle held. Safe to call at any time.</summary>
        internal static void Abort()
        {
            generation++;
            running = false;
            pending.Clear();
            Release();
            Version++;
        }

        private static void Release()
        {
            if (held == null) return;
            try { held.Unload(true); }
            catch (Exception error) { Plugin.Log.LogWarning("Thumbnail bundle unload: " + error.Message); }
            held = null;
        }

        private static string Key(string setPath, string scene) { return setPath + "\n" + scene; }

        private static IEnumerator Work(int mine)
        {
            while (mine == generation && pending.Count > 0)
            {
                if (GridView.Picking()) { Abort(); yield break; }
                string set = pending[0].Key;
                var scenes = new List<string>();
                for (int i = pending.Count - 1; i >= 0; i--)
                    if (pending[i].Key == set) { scenes.Insert(0, pending[i].Value); pending.RemoveAt(i); }
                string info = InfoFile(set);
                var missing = new List<string>();
                foreach (string scene in scenes)
                {
                    Sprite cached = info != null ? FromDisk(info, scene) : null;
                    if (cached != null || info == null) Finish(set, scene, cached);
                    else missing.Add(scene);
                }
                if (missing.Count == 0) continue;
                Dictionary<string, string> index = Index(info);
                AssetBundle bundle = null;
                try { bundle = AssetBundle.LoadFromFile(info); }
                catch (Exception error) { Plugin.Log.LogWarning("Thumbnail bundle: " + error.Message); }
                if (bundle == null)
                {
                    // Another loader holds it: leave these blank for now; the next visit retries.
                    foreach (string scene in missing) done[Key(set, scene)] = null;
                    Version++;
                    continue;
                }
                held = bundle;
                foreach (string scene in missing)
                {
                    string path;
                    Sprite sprite = null;
                    if (index.TryGetValue(scene, out path))
                    {
                        AssetBundleRequest request = bundle.LoadAssetAsync<Sprite>(path);
                        yield return request;
                        if (mine != generation) yield break;
                        var source = request.asset as Sprite;
                        yield return null;              // let its texture finish uploading
                        if (mine != generation) yield break;
                        if (source != null) sprite = Shrink(source, info, scene);
                    }
                    Finish(set, scene, sprite);
                }
                Release();
            }
            if (mine == generation) running = false;
        }

        private static void Finish(string set, string scene, Sprite sprite)
        {
            done[Key(set, scene)] = sprite;
            Version++;
        }

        private static string InfoFile(string setPath)
        {
            try
            {
                string[] files = Directory.GetFiles(setPath, "info*");
                return files.Length > 0 ? files[0] : null;
            }
            catch (Exception) { return null; }
        }

        private static Dictionary<string, string> Index(string info)
        {
            Dictionary<string, string> index;
            if (indexes.TryGetValue(info, out index)) return index;
            try { index = BundleIndex.ScreenshotPaths(info); }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("Level pictures unreadable in " + info + ": " + error.Message);
                index = new Dictionary<string, string>();
            }
            return indexes[info] = index;
        }

        /// <summary>The cache file: changes whenever the set's info file does.</summary>
        private static string CacheFile(string info, string scene)
        {
            var file = new FileInfo(info);
            string key = file.FullName.ToLowerInvariant() + "|" + file.Length + "|" + file.LastWriteTimeUtc.Ticks + "|" + scene;
            using (var md5 = MD5.Create())
            {
                var name = new StringBuilder();
                foreach (byte b in md5.ComputeHash(Encoding.UTF8.GetBytes(key))) name.Append(b.ToString("x2"));
                return Path.Combine(Path.Combine(Paths.CachePath, "LevelBrowser"), name + ".jpg");
            }
        }

        private static Sprite FromDisk(string info, string scene)
        {
            try
            {
                string file = CacheFile(info, scene);
                if (!File.Exists(file)) return null;
                var texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (!texture.LoadImage(File.ReadAllBytes(file))) { UnityEngine.Object.Destroy(texture); return null; }
                return MakeSprite(texture);
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("Thumbnail cache read: " + error.Message);
                return null;
            }
        }

        /// <summary>Copies the picture small through the GPU (the source is rarely readable), then saves it.</summary>
        private static Sprite Shrink(Sprite source, string info, string scene)
        {
            RenderTexture target = null, before = RenderTexture.active;
            try
            {
                Texture texture = source.texture;
                Rect rect = source.textureRect;
                if (texture == null || rect.width < 1f || rect.height < 1f) return null;
                int width = Mathf.Min(Width, (int)rect.width);
                int height = Mathf.Clamp(Mathf.RoundToInt(width * rect.height / rect.width), 1, Width);
                target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(texture, target, new Vector2(rect.width / texture.width, rect.height / texture.height),
                    new Vector2(rect.x / texture.width, rect.y / texture.height));
                RenderTexture.active = target;
                var small = new Texture2D(width, height, TextureFormat.RGB24, false);
                small.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                small.Apply(false);
                try
                {
                    string file = CacheFile(info, scene);
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    File.WriteAllBytes(file, small.EncodeToJPG(85));
                }
                catch (Exception error) { Plugin.Log.LogWarning("Thumbnail cache write: " + error.Message); }
                return MakeSprite(small);
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("Thumbnail copy " + scene + ": " + error.Message);
                return null;
            }
            finally
            {
                RenderTexture.active = before;
                if (target != null) RenderTexture.ReleaseTemporary(target);
            }
        }

        private static Sprite MakeSprite(Texture2D texture)
        {
            texture.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
        }
    }
}
