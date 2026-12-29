using BaseGame.Rules.FullMoon;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>A role in Full Moon as a card.</summary>
    [UxmlElement]
    public sealed partial class RoleCardView : PictureCardView
    {
        public void Show(MoonRole role)
        {
            if (role == MoonRole.Unknown) ShowBack();
            else ShowFace(UiText.RoleName(role), IconOf(role), ColourOf(role));
        }

        public static Color ColourOf(MoonRole role) => role switch
        {
            MoonRole.Wolf => UiPalette.Danger,
            MoonRole.Seer => UiPalette.Seat(4),
            MoonRole.Guard => UiPalette.Seat(1),
            MoonRole.Witch => UiPalette.Seat(5),
            MoonRole.Hunter => UiPalette.Seat(3),
            MoonRole.Cupid => UiPalette.Seat(6),
            _ => UiPalette.Seat(2)
        };

        public static string IconOf(MoonRole role) => role switch
        {
            MoonRole.Wolf => "icon-paw-print-fill",
            MoonRole.Seer => "icon-eye",
            MoonRole.Guard => "icon-shield-fill",
            MoonRole.Witch => "icon-drop-fill",
            MoonRole.Hunter => "icon-footprints-fill",
            MoonRole.Cupid => "icon-users",
            _ => "icon-user-fill"
        };
    }
}
