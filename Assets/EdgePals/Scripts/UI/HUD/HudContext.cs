using EdgePals.Core;
using EdgePals.Endless;
using EdgePals.Gameplay;
using EdgePals.Player;
using EdgePals.PowerUps;
using EdgePals.Race;
using EdgePals.Scoring;
using EdgePals.Session;
using UnityEngine;

namespace EdgePals.UI
{
    /// <summary>
    /// Everything a HUD widget may read, resolved once by <see cref="HudController"/> when the
    /// race is ready. Widgets only read from these and subscribe to their events; nothing here
    /// is ever written by UI code (apart from the player's own commands, through the runner's
    /// normal input gate).
    /// </summary>
    public sealed class HudContext
    {
        public HudTheme Theme;
        public LocalizationService Strings;
        public RaceManager Manager;
        public RaceEvents Events;
        public RaceDirector Director;

        /// <summary>Null when the scene has no scoring.</summary>
        public ScoreSystem Score;

        /// <summary>Null outside Endless.</summary>
        public EndlessRun Endless;

        /// <summary>Null for a race played without a session (a free race in the editor).</summary>
        public RaceSession Session;

        /// <summary>The local player: the only racer this HUD describes (multiplayer-ready).</summary>
        public RaceParticipant Player;

        public int PlayerId;
        public RunnerController Runner;

        /// <summary>Null when the pet has no power-up controller.</summary>
        public PowerUpController Powers;

        public Camera Camera;
        public DeviceTier Tier = DeviceTier.Medium;

        public string Text(string key)
        {
            return Strings != null ? Strings.Get(key) : key;
        }

        /// <summary>The little head for a racer: its pet's icon, or the theme's fallback.</summary>
        public Sprite HeadFor(RaceParticipant participant)
        {
            Sprite icon = participant != null && participant.Runner != null && participant.Runner.Pet != null
                ? participant.Runner.Pet.Icon
                : null;
            return icon != null ? icon : Theme.fallbackHead;
        }

        /// <summary>Where the player's pet is on screen (for coins flying to the counter).</summary>
        public Vector2 PlayerScreenPoint()
        {
            if (Camera == null || Player == null)
            {
                return new Vector2(Screen.width * 0.5f, Screen.height * 0.35f);
            }

            Vector3 p = Camera.WorldToScreenPoint(Player.transform.position + Vector3.up * 0.6f);
            return new Vector2(p.x, p.y);
        }
    }

    /// <summary>
    /// Base for one HUD element: a small presenter that is bound to the local player once the
    /// race is ready, listens to events, and changes its texts and images only when the
    /// underlying value changes (so its canvas only rebuilds on a change).
    /// </summary>
    public abstract class HudWidget : MonoBehaviour
    {
        protected HudContext Ctx { get; private set; }

        protected bool Bound => Ctx != null;

        public void Bind(HudContext context)
        {
            Ctx = context;
            OnBind();
        }

        public void Unbind()
        {
            if (Ctx == null)
            {
                return;
            }

            OnUnbind();
            Ctx = null;
        }

        /// <summary>A race event for any racer (filter on <c>e.RacerId == Ctx.PlayerId</c> where needed).</summary>
        public virtual void OnRaceEvent(in RaceEventData e)
        {
        }

        /// <summary>The race restarted (or is about to start): back to the starting look.</summary>
        public virtual void OnRaceReset()
        {
        }

        protected abstract void OnBind();

        protected virtual void OnUnbind()
        {
        }
    }
}
