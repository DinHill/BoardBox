using UnityEngine;

namespace BaseGame.Data
{
    /// <summary>
    /// Which room server the game talks to. In a browser it is always the website the game runs on.
    /// The asset is ScriptableObjects/OnlineConfig.
    /// </summary>
    [CreateAssetMenu(menuName = "BaseGame/Online Config")]
    public sealed class OnlineConfig : ScriptableObject
    {
        [Tooltip("Off: Play mode uses the pretend room with pretend friends. On: it joins real rooms on the server below.")]
        [SerializeField] private bool onlineInEditor;
        [Tooltip("The room server for Play mode. The default is the one `npm start` in web/ runs on this PC.")]
        [SerializeField] private string editorServer = "http://127.0.0.1:8787";

        /// <summary>False when the pretend room is used.</summary>
        public bool IsOnline => !Application.isEditor || onlineInEditor;

        /// <summary>The server's address. Empty means the website the game runs on.</summary>
        public string Server => Application.platform == RuntimePlatform.WebGLPlayer ? string.Empty : editorServer;
    }
}
