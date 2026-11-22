using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>A short message with an icon and one OK button.</summary>
    public sealed class MessagePopup : MenuScreen
    {
        [SerializeField] private TMP_Text message;
        [SerializeField] private Image icon;
        [SerializeField] private HudButton okButton;

        public void EditorSetup(TMP_Text text, Image picture, HudButton ok)
        {
            message = text;
            icon = picture;
            okButton = ok;
        }

        public string Text => message != null ? message.text : string.Empty;

        protected override void OnAttach()
        {
            okButton.Clicked += Close;
        }

        protected override void OnShow(object argument)
        {
            var request = argument as MessageRequest;
            message.text = request != null ? request.Text : string.Empty;
            icon.enabled = request != null && request.Icon != null;
            if (icon.enabled)
            {
                icon.sprite = request.Icon;
            }
        }

        public void Close()
        {
            Router.Pop();
        }
    }
}
