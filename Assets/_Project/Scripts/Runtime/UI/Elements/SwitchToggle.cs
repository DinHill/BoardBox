using System;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>The pill switch: cream-shade when off, gold when on, with an ink knob.</summary>
    [UxmlElement]
    public sealed partial class SwitchToggle : Button
    {
        private bool isOn;

        public SwitchToggle()
        {
            RemoveFromClassList(ussClassName);
            AddToClassList("switch");
            var knob = new VisualElement { pickingMode = PickingMode.Ignore };
            knob.AddToClassList("switch__knob");
            Add(knob);
            clicked += Toggle;
        }

        internal void Toggle()
        {
            if (!enabledInHierarchy) return;
            SetWithoutNotify(!isOn);
            OnChanged?.Invoke(isOn);
        }

        /// <summary>Raised when the player flips the switch.</summary>
        public event Action<bool> OnChanged;

        public bool IsOn => isOn;

        public void SetWithoutNotify(bool on)
        {
            isOn = on;
            EnableInClassList("switch--on", on);
        }
    }
}
