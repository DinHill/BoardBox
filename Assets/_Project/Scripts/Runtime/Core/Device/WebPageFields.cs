#if UNITY_WEBGL && !UNITY_EDITOR
using System.Globalization;
using System.Runtime.InteropServices;
using UnityEngine;

namespace BaseGame.Core
{
    /// <summary>The page's own text boxes, through Plugins/WebGL/PageFields.jslib.</summary>
    public sealed class WebPageFields : IPageFields
    {
        [DllImport("__Internal")] private static extern void BoardBoxFieldsStart();
        [DllImport("__Internal")] private static extern void BoardBoxFieldsShow(int id, int kind, float left, float top, float width, float height, float letters, int longest, string hint);
        [DllImport("__Internal")] private static extern void BoardBoxFieldsWrite(int id, string text);
        [DllImport("__Internal")] private static extern void BoardBoxFieldsFocus(int id);
        [DllImport("__Internal")] private static extern void BoardBoxFieldsHide(int id);
        [DllImport("__Internal")] private static extern string BoardBoxFieldsRead();

        public WebPageFields()
        {
            // Unity's own box opens too early for iPhones, and Unity would take the keys meant for the page's boxes.
            WebGLInput.mobileKeyboardSupport = false;
            WebGLInput.captureAllKeyboardInput = false;
            BoardBoxFieldsStart();
        }

        public void Show(int id, PageFieldKind kind, Rect place, float letters, int longest, string hint) =>
            BoardBoxFieldsShow(id, (int)kind, place.x, place.y, place.width, place.height, letters, longest, hint ?? string.Empty);

        public void Write(int id, string text) => BoardBoxFieldsWrite(id, text ?? string.Empty);

        public void Focus(int id) => BoardBoxFieldsFocus(id);

        public void Hide(int id) => BoardBoxFieldsHide(id);

        public bool Read(out int id, out PageFieldEvent what, out string text)
        {
            id = 0;
            what = PageFieldEvent.Text;
            text = string.Empty;
            string happened = BoardBoxFieldsRead();
            if (string.IsNullOrEmpty(happened)) return false;
            string[] parts = happened.Split(new[] { '\n' }, 3);
            id = int.Parse(parts[0], CultureInfo.InvariantCulture);
            what = parts[1] switch
            {
                "enter" => PageFieldEvent.Enter,
                "focus" => PageFieldEvent.Focus,
                "blur" => PageFieldEvent.Blur,
                "next" => PageFieldEvent.Next,
                "previous" => PageFieldEvent.Previous,
                "escape" => PageFieldEvent.Escape,
                _ => PageFieldEvent.Text
            };
            text = parts[2];
            return true;
        }
    }
}
#endif
