using UnityEngine;
using UnityEngine.UI;

namespace ModUpdater
{
    /// <summary>
    /// A picture in the game's dialog box: the box grows taller, with the picture on the left, the
    /// message beside it and the buttons under both. The game keeps its boxes and uses them again
    /// (T17DialogBoxManager), so everything goes back as it was once the box closes.
    /// </summary>
    internal sealed class NewsPicture : MonoBehaviour
    {
        // In the dialog's units (1920 across the screen), from its middle. The box shows about three
        // quarters of its own height: the rest of its art is empty.
        private const float Grow = 335f, BoxGrow = Grow / 0.742f, Middle = 47f, Frame = 8f;
        private static readonly Vector2 Size = new Vector2(720f, 405f);
        private static readonly Color FrameColour = new Color(0.953f, 0.918f, 0.929f, 1f);

        private RectTransform box, header, message, buttons;
        private Text text;
        private Vector2 messageAt, messageSize;
        private TextAnchor alignment;
        private int largest;
        private Texture2D texture;

        /// <summary>Puts News\<paramref name="name"/>.jpg in the dialog, before it is shown. Without the
        /// picture, or in a box built differently, the dialog stays as it is: words only.</summary>
        internal static void Attach(T17DialogBox dialog, string name)
        {
            var box = dialog.m_Message.transform.parent.Find("BackingPanel") as RectTransform;
            Texture2D texture = box == null ? null : News.Picture(name);
            if (texture == null)
            {
                Plugin.Log.LogWarning("Không hiện được ảnh " + name + ".");
                return;
            }
            RectTransform frame = Child("ModUpdater.Picture", box.parent, Size + 2f * Frame * Vector2.one);
            frame.anchoredPosition = new Vector2(-400f, Middle);
            frame.gameObject.AddComponent<Image>().color = FrameColour;
            Child("Picture", frame, Size).gameObject.AddComponent<RawImage>().texture = texture;

            NewsPicture made = frame.gameObject.AddComponent<NewsPicture>();
            made.texture = texture;
            made.box = box;
            made.header = (RectTransform)dialog.m_Title.transform.parent;
            made.buttons = (RectTransform)dialog.m_ConfirmButton.transform.parent;
            made.text = dialog.m_Message;
            made.message = dialog.m_Message.rectTransform;
            made.messageAt = made.message.anchoredPosition;
            made.messageSize = made.message.sizeDelta;
            made.alignment = made.text.alignment;
            made.largest = made.text.resizeTextMaxSize;

            made.Stretch(1f);
            made.message.anchoredPosition = new Vector2(390f, Middle);
            made.message.sizeDelta = new Vector2(740f, Size.y);
            made.text.alignment = TextAnchor.MiddleLeft;
            made.text.resizeTextMaxSize = 42;
        }

        private void Stretch(float sign)
        {
            box.sizeDelta += new Vector2(0f, sign * BoxGrow);
            header.anchoredPosition += new Vector2(0f, sign * Grow / 2f);
            buttons.anchoredPosition -= new Vector2(0f, sign * Grow / 2f);
        }

        // The box is switched off when it closes.
        private void OnDisable()
        {
            Stretch(-1f);
            message.anchoredPosition = messageAt;
            message.sizeDelta = messageSize;
            text.alignment = alignment;
            text.resizeTextMaxSize = largest;
            Destroy(texture);
            Destroy(gameObject);
        }

        private static RectTransform Child(string name, Transform parent, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            return rect;
        }
    }
}
