using System;
using EdgePals.Core;
using EdgePals.Cosmetics;
using EdgePals.Data;
using EdgePals.Progression;
using EdgePals.Session;
using UnityEngine;

namespace EdgePals.UI
{
    /// <summary>
    /// Everything a menu screen may use (P10), resolved once by the scene's root. Screens read
    /// from the services and ask them to change things; they never write save data directly.
    /// </summary>
    public sealed class MenuContext
    {
        public HudTheme Theme;
        public MenuTheme Menu;
        public LocalizationService Strings;
        public ProfileService Profile;
        public CosmeticsService Cosmetics;
        public SessionService Sessions;
        public SessionCatalog Catalog;
        public PetCatalog Pets;
        public EdgePals.Worlds.WorldCatalog Worlds;

        /// <summary>Null when the scene runs without the bootstrap.</summary>
        public ISettingsService Settings;

        /// <summary>Null when the scene runs without the bootstrap.</summary>
        public IDeviceTierService Tiers;

        public MenuStage Stage;

        /// <summary>Licences and credits (from Assets/ThirdParty/LICENSES.md).</summary>
        public TextAsset Credits;
    }

    /// <summary>What a confirm popup asks, and what happens on yes or no.</summary>
    public sealed class ConfirmRequest
    {
        public readonly string MessageKey;
        public readonly Sprite Icon;
        public readonly Action OnYes;
        public readonly Action OnNo;

        public ConfirmRequest(string messageKey, Sprite icon, Action onYes, Action onNo = null)
        {
            MessageKey = messageKey;
            Icon = icon;
            OnYes = onYes;
            OnNo = onNo;
        }
    }

    /// <summary>A short message with an icon and an OK button (coming soon, not enough coins, pet unlocked).</summary>
    public sealed class MessageRequest
    {
        public readonly string Text;
        public readonly Sprite Icon;

        public MessageRequest(string text, Sprite icon)
        {
            Text = text;
            Icon = icon;
        }
    }
}
