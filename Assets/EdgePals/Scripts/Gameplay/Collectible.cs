using EdgePals.Data;
using UnityEngine;

namespace EdgePals.Gameplay
{
    /// <summary>
    /// A pickup sitting on the track: paw coin, star, or anything added later.
    ///
    /// The object itself does no per-frame work. Its idle spin and bob are driven by the
    /// shared <see cref="CollectibleAnimationDriver"/>, and everything else happens on the
    /// single frame it is collected.
    ///
    /// Collectibles are pooled, so all state is set in <see cref="Configure"/> and cleared
    /// in <see cref="OnDisable"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Collectible : MonoBehaviour
    {
        [Tooltip("Set automatically when spawned from a track segment.")]
        [SerializeField]
        private CollectibleDefinition definition;

        [Tooltip("Renderer and collider hidden on pickup, before the object returns to the pool.")]
        [SerializeField]
        private GameObject visualRoot;

        private RaceDirector _director;
        private CollectibleAnimationDriver _animationDriver;
        private int _animationHandle = -1;

        /// <summary>Which racers have taken their copy of this pickup (one bit per racer).</summary>
        private int _collectedMask;

        public CollectibleDefinition Definition => definition;

        /// <summary>Called by the streamer right after the collectible is taken from the pool.</summary>
        public void Configure(
            CollectibleDefinition collectibleDefinition,
            RaceDirector director,
            CollectibleAnimationDriver animationDriver)
        {
            definition = collectibleDefinition;
            _director = director;
            _collectedMask = 0;

            if (visualRoot != null)
            {
                visualRoot.SetActive(true);
            }

            _animationDriver = animationDriver;
            if (_animationDriver != null && definition != null)
            {
                _animationHandle = _animationDriver.Register(
                    this,
                    transform,
                    definition.SpinDegreesPerSecond,
                    definition.BobAmplitude,
                    definition.BobFrequency);
            }
        }

        /// <summary>Called by the driver when a swap-removal changes this entry's index.</summary>
        public void OnAnimationHandleMoved(int newHandle)
        {
            _animationHandle = newHandle;
        }

        private void OnDisable()
        {
            LeaveAnimationDriver();
            _collectedMask = 0;
            _director = null;
        }

        private void Awake()
        {
            // P16: on the TrackTrigger layer, so physics only pairs it with pets.
            EdgePals.Core.PhysicsLayers.MakeTrackTrigger(gameObject);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (definition == null)
            {
                return;
            }

            var racer = other.GetComponentInParent<IRacer>();
            if (racer == null)
            {
                return;
            }

            var powers = other.GetComponentInParent<EdgePals.PowerUps.PowerUpController>();
            if (!TryMark(powers, racer))
            {
                return;
            }

            // Every racer collects its own copy, so the coin never disappears from in front of
            // the child. A rival's pickup is invisible: it only charges that rival's signature.
            if (!racer.IsPlayerControlled)
            {
                return;
            }


            // Stop animating immediately so the object cannot bob after being taken.
            LeaveAnimationDriver();

            if (visualRoot != null)
            {
                visualRoot.SetActive(false);
            }

            racer.OnCollected(definition.Kind);

            if (_director != null)
            {
                // The director owns the totals, the audio hook and the VFX hook, so a
                // collectible never needs to know how feedback is actually played.
                _director.ReportCollected(definition, transform.position, racer);
            }
        }

        /// <summary>Records this racer's pickup. False if it already had its copy. Charges its signature.</summary>
        private bool TryMark(EdgePals.PowerUps.PowerUpController powers, IRacer racer)
        {
            int bit = powers != null ? powers.RacerBit : (racer.IsPlayerControlled ? 1 : 1 << 30);
            if ((_collectedMask & bit) != 0)
            {
                return false;
            }

            _collectedMask |= bit;
            if (powers != null)
            {
                powers.AddCoins(definition.CoinValue);
            }

            return true;
        }

        /// <summary>
        /// Paw Magnet: collects this pickup for <paramref name="powers"/>. Returns true when the
        /// coin should visibly fly to the pet (the player's own magnet).
        /// </summary>
        public bool CollectByMagnet(EdgePals.PowerUps.PowerUpController powers)
        {
            if (definition == null || definition.CoinValue <= 0 || powers == null || powers.Runner == null)
            {
                return false;
            }

            IRacer racer = powers.Runner;
            if (!TryMark(powers, racer) || !racer.IsPlayerControlled)
            {
                return false;
            }

            racer.OnCollected(definition.Kind);
            if (_director != null)
            {
                _director.ReportCollected(definition, transform.position, racer);
            }

            return true;
        }

        /// <summary>The magnet fly-in finished: hide the coin. Called by the animation driver.</summary>
        public void FinishFly()
        {
            LeaveAnimationDriver();
            if (visualRoot != null)
            {
                visualRoot.SetActive(false);
            }
        }

        private void LeaveAnimationDriver()
        {
            if (_animationDriver != null && _animationHandle >= 0)
            {
                _animationDriver.Unregister(_animationHandle);
            }

            _animationHandle = -1;
            _animationDriver = null;
        }
    }
}
