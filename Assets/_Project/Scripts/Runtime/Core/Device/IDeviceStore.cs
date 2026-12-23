namespace BaseGame.Core
{
    /// <summary>Small texts kept on this device only. Nothing here is ever sent anywhere.</summary>
    public interface IDeviceStore
    {
        /// <summary>The saved text, or null when there is none.</summary>
        string Read(string key);

        void Write(string key, string value);

        void Delete(string key);
    }
}
