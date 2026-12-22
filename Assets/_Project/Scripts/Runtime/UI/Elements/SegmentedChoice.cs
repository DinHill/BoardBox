using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>Two to four pills in a row, the chosen one gold.</summary>
    [UxmlElement]
    public sealed partial class SegmentedChoice : VisualElement
    {
        private readonly List<Button> pills = new List<Button>();

        public SegmentedChoice() => AddToClassList("segmented");

        /// <summary>Raised with the index the player picked.</summary>
        public event Action<int> OnPicked;

        public int Selected { get; private set; }

        public void SetChoices(IReadOnlyList<string> choices, int selected)
        {
            Clear();
            pills.Clear();
            for (int i = 0; i < choices.Count; i++)
            {
                int index = i;
                var pill = new Button(() => Pick(index)) { text = choices[i] };
                pill.RemoveFromClassList(Button.ussClassName);
                pill.AddToClassList("segmented__pill");
                pills.Add(pill);
                Add(pill);
            }
            Select(selected);
        }

        public void Select(int index)
        {
            Selected = index;
            for (int i = 0; i < pills.Count; i++) pills[i].EnableInClassList("segmented__pill--on", i == index);
        }

        private void Pick(int index)
        {
            if (index == Selected) return;
            Select(index);
            OnPicked?.Invoke(index);
        }
    }
}
