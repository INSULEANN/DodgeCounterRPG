using System;
using UnityEngine;

namespace DodgeCounter.Meta
{
    /// <summary>
    /// Resources/backend.json: address and PUBLIC key of the Supabase project. Empty = the game runs offline.
    /// Everything in the app can be read by its users, so the secret (service_role) key must never go here.
    /// </summary>
    [Serializable]
    public class BackendConfig
    {
        public string url = "";
        public string publicKey = "";

        /// <summary>Passwords are only sent over https.</summary>
        public bool IsValid => url != null && url.StartsWith("https://", StringComparison.Ordinal) && !string.IsNullOrEmpty(publicKey);

        public static BackendConfig Load()
        {
            var file = Resources.Load<TextAsset>("backend");
            if (file == null) return new BackendConfig();
            try
            {
                var c = JsonUtility.FromJson<BackendConfig>(file.text) ?? new BackendConfig();
                c.url = (c.url ?? "").Trim().TrimEnd('/');
                c.publicKey = (c.publicKey ?? "").Trim();
                return c;
            }
            catch (ArgumentException e)
            {
                Debug.LogWarning("[Meta] backend.json is not valid JSON: " + e.Message);
                return new BackendConfig();
            }
        }
    }
}
