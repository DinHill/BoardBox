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
        [Tooltip("Use the room server in Play mode. If the local server isn't running at startup, play offline with bots.")]
        [SerializeField] private bool onlineInEditor;
        [Tooltip("The room server for Play mode. The default is the one `npm start` in web/ runs on this PC.")]
        [SerializeField] private string editorServer = "http://127.0.0.1:8787";

        /// <summary>False when the pretend room is used.</summary>
        public bool IsOnline
        {
            get
            {
#if UNITY_EDITOR
                if (!onlineInEditor || !System.Uri.TryCreate(editorServer, System.UriKind.Absolute, out var site)) return false;
                // Checked once on entering Play. Never wait for a network request on the main thread.
                if (site.IsLoopback)
                {
                    try
                    {
                        var host = System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties();
                        return System.Array.Exists(host.GetActiveTcpListeners(), endpoint => endpoint.Port == site.Port);
                    }
                    catch (System.Net.NetworkInformation.NetworkInformationException) { return true; }
                    catch (System.NotImplementedException) { return true; }
                }
#endif
                return true;
            }
        }

        /// <summary>The server's address. Empty means the website the game runs on.</summary>
        public string Server => Application.platform == RuntimePlatform.WebGLPlayer ? string.Empty : editorServer;
    }
}
