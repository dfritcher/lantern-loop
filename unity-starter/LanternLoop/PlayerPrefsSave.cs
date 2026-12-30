using LanternLoop.Core;
using UnityEngine;

namespace LanternLoop.Client
{
    /// <summary>Saves to disk on every change, because a killed app gets no chance to save later.</summary>
    public sealed class PlayerPrefsSave : ISaveStore
    {
        public string PlayerId
        {
            get => PlayerPrefs.GetString("lantern.player", "");
            set => Write("lantern.player", value);
        }

        public string PendingRequestId
        {
            get => PlayerPrefs.GetString("lantern.pending", "");
            set => Write("lantern.pending", value);
        }

        private static void Write(string key, string value)
        {
            if (string.IsNullOrEmpty(value)) PlayerPrefs.DeleteKey(key);
            else PlayerPrefs.SetString(key, value);
            PlayerPrefs.Save();
        }
    }
}
