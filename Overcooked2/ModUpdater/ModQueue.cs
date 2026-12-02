using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ModUpdater
{
    /// <summary>
    /// Mods the player chose to install or remove on Mod Updater's page, waiting for the game to
    /// close: BepInEx\cache\ModUpdater\changes.txt, one "install &lt;Mod&gt;" or "remove &lt;Mod&gt;"
    /// line each. The plugin writes it while the game runs; ModUpdater.ps1 reads it once the game
    /// has closed, applies it and keeps only the lines that did not work. On disk, so a choice made
    /// before a crash is still applied the next time the game closes.
    /// </summary>
    internal sealed class ModQueue
    {
        internal const string Install = "install";
        internal const string Remove = "remove";

        private readonly string file;
        private readonly Dictionary<string, string> pending = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private DateTime readStamp;

        internal ModQueue(string file)
        {
            this.file = file;
            Load();
        }

        internal bool Any { get { Load(); return pending.Count > 0; } }

        /// <summary><see cref="Install"/>, <see cref="Remove"/> or null.</summary>
        internal string For(string key)
        {
            Load();
            string op;
            return pending.TryGetValue(key, out op) ? op : null;
        }

        /// <summary>Queues <paramref name="op"/> for the mod, or drops what was queued when
        /// <paramref name="op"/> is null.</summary>
        internal void Set(string key, string op)
        {
            Load();
            if (op == null) pending.Remove(key);
            else pending[key] = op;
            Save();
        }

        internal List<string> Keys(string op)
        {
            Load();
            var keys = new List<string>();
            foreach (KeyValuePair<string, string> pair in pending)
                if (pair.Value == op) keys.Add(pair.Key);
            keys.Sort(StringComparer.OrdinalIgnoreCase);
            return keys;
        }

        private void Load()
        {
            try
            {
                if (!File.Exists(file))
                {
                    pending.Clear();
                    readStamp = DateTime.MinValue;
                    return;
                }
                DateTime stamp = File.GetLastWriteTimeUtc(file);
                if (stamp == readStamp) return;
                pending.Clear();
                foreach (string raw in File.ReadAllLines(file, Encoding.UTF8))
                {
                    string[] parts = raw.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length == 2 && (parts[0] == Install || parts[0] == Remove) && Catalog.Find(parts[1]) != null)
                        pending[Catalog.Find(parts[1]).Key] = parts[0];
                }
                readStamp = stamp;
            }
            catch (IOException) { }
        }

        private void Save()
        {
            try
            {
                if (pending.Count == 0)
                {
                    if (File.Exists(file)) File.Delete(file);
                }
                else
                {
                    var lines = new List<string>();
                    foreach (KeyValuePair<string, string> pair in pending) lines.Add(pair.Value + " " + pair.Key);
                    string temp = file + ".tmp";
                    File.WriteAllText(temp, string.Join("\r\n", lines.ToArray()) + "\r\n", new UTF8Encoding(false));
                    if (File.Exists(file)) File.Delete(file);
                    File.Move(temp, file);
                }
                readStamp = File.Exists(file) ? File.GetLastWriteTimeUtc(file) : DateTime.MinValue;
            }
            catch (Exception error)
            {
                Plugin.Log.LogError("Không ghi được changes.txt: " + error.Message);
            }
        }
    }
}
