using BaseGame.Core;
using BaseGame.Gameplay.Draft;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>A stand-in for the website's landing page, so the draft can be clicked through in Unity.</summary>
    public sealed class HomeScreen : UiScreen
    {
        private const int GameCount = 3;

        private readonly CodeInput code = new CodeInput();

        public HomeScreen(UIService ui, VisualElement root) : base(ui, root)
        {
            root.Q<Button>("create").clicked += () => ui.AskName();
            for (int i = 0; i < GameCount; i++)
            {
                var game = (BoardGame)i;
                root.Q<Button>("game-" + i).clicked += () => ui.AskName(game);
            }
            root.Q<Button>("play-now").clicked += ui.PlayNow;
            root.Q<Button>("join").clicked += AskCode;
        }

        private void AskCode()
        {
            code.Clear(true);
            Ui.Dialog.Show("Join with code", "Type the 6 letters your friend sent you.", "Join",
                () => Ui.JoinRoom(code.Code), "Cancel", content: code, canConfirm: () => RoomCode.IsComplete(code.Code));
            code.OnChanged -= OnCodeChanged;
            code.OnChanged += OnCodeChanged;
        }

        private void OnCodeChanged(string typed) => Ui.Dialog.Refresh();
    }
}
