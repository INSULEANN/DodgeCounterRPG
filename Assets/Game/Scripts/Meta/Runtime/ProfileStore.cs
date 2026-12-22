using System;
using System.IO;
using UnityEngine;

namespace DodgeCounter.Meta
{
    /// <summary>Saves the profile as JSON. The previous save is kept as a backup in case a write is interrupted.</summary>
    public sealed class ProfileStore
    {
        private readonly string path;
        private string Backup => path + ".bak";

        public ProfileStore(string path) { this.path = path; }

        public static ProfileStore Default => new ProfileStore(Path.Combine(Application.persistentDataPath, "profile.json"));

        public PlayerProfile Load() => TryRead(path) ?? TryRead(Backup) ?? new PlayerProfile();

        public void Save(PlayerProfile profile)
        {
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(profile, true));
            // Never replace the good backup with an unreadable save.
            if (TryRead(path) != null) File.Copy(path, Backup, true);
            File.Copy(temp, path, true);
            File.Delete(temp);
        }

        private static PlayerProfile TryRead(string file)
        {
            if (!File.Exists(file)) return null;
            try { return JsonUtility.FromJson<PlayerProfile>(File.ReadAllText(file)); }
            catch (Exception e)
            {
                Debug.LogWarning("[Meta] Unreadable save " + file + ": " + e.Message);
                return null;
            }
        }
    }
}
