using System;
using BaseGame.Core;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// Six boxes for a room code. A see-through text field on top takes the typing, so paste,
    /// backspace and phone keyboards all work.
    /// </summary>
    [UxmlElement]
    public sealed partial class CodeInput : VisualElement
    {
        private readonly Label[] boxes = new Label[RoomCode.Length];
        private readonly TextField field = new TextField();

        public CodeInput()
        {
            AddToClassList("code-input");
            for (int i = 0; i < boxes.Length; i++)
            {
                boxes[i] = new Label { pickingMode = PickingMode.Ignore };
                boxes[i].AddToClassList("code-input__box");
                if (i == boxes.Length / 2) boxes[i].AddToClassList("code-input__box--gap");
                Add(boxes[i]);
            }
            field.AddToClassList("code-input__field");
            field.RegisterValueChangedCallback(change => Apply(change.newValue));
            field.RegisterCallback<FocusInEvent>(_ => Refresh(true));
            field.RegisterCallback<FocusOutEvent>(_ => Refresh(false));
            Add(field);
            Refresh(false);
        }

        /// <summary>Raised with the cleaned code after every change.</summary>
        public event Action<string> OnChanged;

        public string Code { get; private set; } = string.Empty;

        public void Clear(bool focus) => SetCode(string.Empty, focus);

        public void SetCode(string value, bool focus)
        {
            field.SetValueWithoutNotify(value);
            Apply(value);
            if (focus) field.schedule.Execute(() => field.Focus());
        }

        private void Apply(string typed)
        {
            string clean = RoomCode.Normalize(typed);
            if (typed != clean)
            {
                field.SetValueWithoutNotify(clean);
                field.cursorIndex = field.selectIndex = clean.Length;
            }
            Code = clean;
            Refresh(true);
            OnChanged?.Invoke(Code);
        }

        private void Refresh(bool focused)
        {
            for (int i = 0; i < boxes.Length; i++)
            {
                boxes[i].text = i < Code.Length ? Code[i].ToString() : string.Empty;
                boxes[i].EnableInClassList("code-input__box--next", focused && i == Code.Length);
            }
        }
    }
}
