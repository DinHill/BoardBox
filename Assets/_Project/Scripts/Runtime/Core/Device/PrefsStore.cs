using UnityEngine;

namespace BaseGame.Core
{
    /// <summary>
    /// Keeps texts in PlayerPrefs, which a browser holds in its own storage for this website. Saved after every
    /// change: a browser tab can be closed at any moment.
    /// </summary>
    public sealed class PrefsStore : IDeviceStore
    {
        public string Read(string key) => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;

        public void Write(string key, string value)
        {
            PlayerPrefs.SetString(key, value);
            PlayerPrefs.Save();
        }

        public void Delete(string key)
        {
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }
    }
}
