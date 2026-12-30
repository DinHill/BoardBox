using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>One pending choice. Only the dialog's confirm button commits it.</summary>
    internal sealed class ChoiceMenu<T> : VisualElement
    {
        public T Selected { get; private set; }
        public event Action Changed;
        private Button current;

        public ChoiceMenu(T initial, string layout)
        {
            Selected = initial;
            AddToClassList("choice-menu");
            AddToClassList(layout);
        }

        public void AddOption(T value, string title, string description, VisualElement art)
        {
            var button = new Button { name = "choice-" + value };
            button.RemoveFromClassList(Button.ussClassName);
            button.AddToClassList("choice-item");
            art.pickingMode = PickingMode.Ignore;
            art.AddToClassList("choice-item__art");
            button.Add(art);
            var words = new VisualElement { pickingMode = PickingMode.Ignore };
            words.AddToClassList("choice-item__words");
            var heading = new Label(title) { pickingMode = PickingMode.Ignore };
            heading.AddToClassList("h3");
            words.Add(heading);
            var detail = new Label(description) { pickingMode = PickingMode.Ignore };
            detail.AddToClassList("caption");
            words.Add(detail);
            button.Add(words);
            var check = new VisualElement { pickingMode = PickingMode.Ignore };
            check.AddToClassList("choice-item__check");
            button.Add(check);
            Add(button);
            if (EqualityComparer<T>.Default.Equals(Selected, value)) Select(button, value);
            button.clicked += () => Select(button, value);
        }

        public void SetWithoutNotify(T value)
        {
            if (EqualityComparer<T>.Default.Equals(Selected, value)) return;
            Mark(this.Q<Button>("choice-" + value), value);
        }

        private void Mark(Button button, T value)
        {
            current?.RemoveFromClassList("choice-item--selected");
            current = button;
            current.AddToClassList("choice-item--selected");
            Selected = value;
        }

        private void Select(Button button, T value)
        {
            if (current == button) return;
            Mark(button, value);
            Changed?.Invoke();
        }
    }
}
