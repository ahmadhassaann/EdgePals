using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>"Are you sure?" with a big tick and a big cross (icons, not just words).</summary>
    public sealed class ConfirmPopup : MenuScreen
    {
        [Tooltip("The question.")]
        [SerializeField]
        private TMP_Text message;

        [Tooltip("Icon shown with the question.")]
        [SerializeField]
        private Image icon;

        [SerializeField] private HudButton yesButton;
        [SerializeField] private HudButton noButton;

        private ConfirmRequest _request;

        public void EditorSetup(TMP_Text text, Image picture, HudButton yes, HudButton no)
        {
            message = text;
            icon = picture;
            yesButton = yes;
            noButton = no;
        }

        protected override void OnAttach()
        {
            yesButton.Clicked += Yes;
            noButton.Clicked += No;
        }

        protected override void OnShow(object argument)
        {
            _request = argument as ConfirmRequest;
            message.text = _request != null ? T(_request.MessageKey) : string.Empty;
            icon.enabled = _request != null && _request.Icon != null;
            if (icon.enabled)
            {
                icon.sprite = _request.Icon;
            }
        }

        public void Yes()
        {
            ConfirmRequest request = _request;
            _request = null;
            Router.Pop();
            request?.OnYes?.Invoke();
        }

        public void No()
        {
            ConfirmRequest request = _request;
            _request = null;
            Router.Pop();
            request?.OnNo?.Invoke();
        }

        public override bool OnBack()
        {
            No();
            return true;
        }
    }
}
