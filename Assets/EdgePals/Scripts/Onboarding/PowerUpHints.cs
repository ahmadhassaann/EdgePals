using EdgePals.Core;
using EdgePals.PowerUps;
using EdgePals.Race;
using UnityEngine;

namespace EdgePals.Onboarding
{
    /// <summary>
    /// P15: the first time the child picks up each power-up, a short caption says what it does
    /// ("Zoomies: super speed!"). Shown once per power-up, ever (remembered in the save file).
    /// Added at runtime by the session binder to every race except Puppy School.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PowerUpHints : MonoBehaviour
    {
        /// <summary>Seconds a hint stays on screen.</summary>
        public const float HintSeconds = 3f;

        private RaceManager _manager;
        private RaceEvents _events;
        private PowerUpCatalog _catalog;
        private bool _ready;
        private float _timer;

        // Built once when the race is ready, so a pickup allocates no strings.
        private string[] _hintIds = new string[0];
        private string[] _captionKeys = new string[0];

        /// <summary>Localisation key of the hint on screen, or null.</summary>
        public string CaptionKey { get; private set; }

        private void Awake()
        {
            ServiceLocator.Register(this);
        }

        private void OnDestroy()
        {
            if (_events != null)
            {
                _events.Any -= HandleEvent;
            }

            if (ServiceLocator.TryGet(out PowerUpHints registered) && ReferenceEquals(registered, this))
            {
                ServiceLocator.Unregister<PowerUpHints>();
            }
        }

        private void Update()
        {
            if (!_ready)
            {
                if (ServiceLocator.TryGet(out _manager) && ServiceLocator.TryGet(out _events) && _manager.Player != null)
                {
                    var powers = _manager.Player.GetComponent<PowerUpController>();
                    _catalog = powers != null ? powers.Catalog : null;
                    int count = _catalog != null ? _catalog.PowerUps.Count : 0;
                    _hintIds = new string[count];
                    _captionKeys = new string[count];
                    for (int i = 0; i < count; i++)
                    {
                        string id = _catalog.PowerUps[i] != null ? _catalog.PowerUps[i].PowerUpId : "unknown";
                        _hintIds[i] = "powerup." + id;
                        _captionKeys[i] = "hint.powerup." + id;
                    }

                    _events.Any += HandleEvent;
                    _ready = true;
                }

                return;
            }

            if (_timer > 0f)
            {
                _timer -= Time.unscaledDeltaTime;
                if (_timer <= 0f)
                {
                    CaptionKey = null;
                }
            }
        }

        private void HandleEvent(RaceEventData e)
        {
            if (e.Type != RaceEventType.PowerUpCollected || _manager.Player == null || e.RacerId != _manager.Player.RacerId ||
                e.ValueA < 0 || e.ValueA >= _hintIds.Length)
            {
                return;
            }

            if (!EdgePals.Progression.ProfileService.Ensure().MarkHintSeen(_hintIds[e.ValueA]))
            {
                return;
            }

            CaptionKey = _captionKeys[e.ValueA];
            _timer = HintSeconds;
        }
    }
}
