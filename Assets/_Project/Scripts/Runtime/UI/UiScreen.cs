using UnityEngine.UIElements;

namespace BaseGame.UI
{
    public enum ScreenId { Home, Name, Room, LastCard, HomeStretch, BillionStreet, FiveInARow, ShortFuse, FullMoon, Results }

    /// <summary>One full screen. <see cref="UIService"/> builds it once from its UXML, then shows and hides it.</summary>
    public abstract class UiScreen
    {
        protected UiScreen(UIService ui, VisualElement root)
        {
            Ui = ui;
            Root = root;
        }

        protected UIService Ui { get; }
        public VisualElement Root { get; }

        /// <summary>True for screens inside a room, which show the top bar.</summary>
        public virtual bool HasTopBar => false;

        /// <summary>True for screens played on the tablecloth. The others show the room around it in the evening.</summary>
        public virtual bool IsAtTable => false;

        public virtual void OnShow() { }
        public virtual void OnHide() { }

        /// <summary>Called every frame while the screen is showing.</summary>
        public virtual void Tick(float deltaTime) { }

        /// <summary>Someone sent an emote: show it above their portrait, if they have one here.</summary>
        public virtual void ShowEmote(string playerId, string emote) { }

        /// <summary>This player's portrait with their name, for what they say next to it. Null if they have none here.</summary>
        public virtual VisualElement PortraitOf(string playerId) => null;

        /// <summary>The window size or profile changed: lay out anything placed by code again.</summary>
        public virtual void OnLayoutChanged() { }
    }
}
