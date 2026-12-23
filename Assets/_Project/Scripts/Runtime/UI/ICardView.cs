namespace BaseGame.UI
{
    /// <summary>What a hand and a flight need from the picture of a card, whichever game it belongs to.</summary>
    /// <typeparam name="TCard">The rules' own card.</typeparam>
    public interface ICardView<TCard>
    {
        float Height { get; }
        float Width { get; }

        /// <summary>False while the card shows its back.</summary>
        bool IsFaceUp { get; }

        /// <summary>A gold edge: this card can be played now.</summary>
        bool IsPlayable { get; set; }
        void SetHeight(float cardHeight);
        void Show(TCard card);
        void ShowBack();
    }
}
