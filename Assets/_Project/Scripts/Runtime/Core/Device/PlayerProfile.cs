namespace BaseGame.Core
{
    /// <summary>The nickname and avatar the player used last, so the game only asks once on each device.</summary>
    public sealed class PlayerProfile
    {
        private const string NameKey = "player-name";
        private const string AvatarKey = "player-avatar";

        private readonly IDeviceStore store;

        public PlayerProfile(IDeviceStore store)
        {
            this.store = store;
            Name = store.Read(NameKey);
            Avatar = store.Read(AvatarKey);
        }

        /// <summary>Null when nobody has played on this device yet.</summary>
        public string Name { get; private set; }

        /// <summary>The animal, for example "fox". Null when nobody has played on this device yet.</summary>
        public string Avatar { get; private set; }

        /// <summary>True when the name question can be skipped.</summary>
        public bool IsKnown => !string.IsNullOrWhiteSpace(Name) && !string.IsNullOrEmpty(Avatar);

        public void Save(string name, string avatar)
        {
            if (Name == name && Avatar == avatar) return;
            Name = name;
            Avatar = avatar;
            store.Write(NameKey, name);
            store.Write(AvatarKey, avatar);
        }

        public void Forget()
        {
            Name = null;
            Avatar = null;
            store.Delete(NameKey);
            store.Delete(AvatarKey);
        }
    }
}
