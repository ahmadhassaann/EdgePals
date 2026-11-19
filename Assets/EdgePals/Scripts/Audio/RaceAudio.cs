using System.Collections.Generic;
using EdgePals.Core;
using EdgePals.Data;
using EdgePals.Gameplay;
using EdgePals.PowerUps;
using EdgePals.Race;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Audio
{
    /// <summary>
    /// The race's sounds (P13), heard from the race events only - no gameplay code plays a
    /// clip. Only the child's own pet makes sounds (rivals and other players stay quiet, so
    /// four pets never turn into noise): coins, stars, jumps and landings, slides, lane
    /// swishes, stumbles with a little "oof", power-ups, the shield popping, signature moves,
    /// overtakes, golden paws and letters. Plus the countdown beeps and GO, the finish jingle,
    /// the world's music (cross-faded at every gateway) and the Zoomies speed-up.
    /// No allocation per frame.
    /// </summary>
    public sealed class RaceAudio : MonoBehaviour
    {
        private AudioService _audio;
        private AudioLibrary _library;
        private RaceManager _manager;
        private RaceEvents _events;
        private RaceDirector _director;
        private readonly List<int> _worldHashes = new List<int>(8);
        private readonly List<AudioClip> _worldClips = new List<AudioClip>(8);
        private int _zoomiesIndex = -1;

        // P15 coin streak: coins within this many seconds of each other count as a streak.
        private const float CoinStreakGap = 0.7f;
        private int _coinStreak;
        private float _lastCoinTime = -10f;
        private int _lastPosition;
        private bool _wasAirborne;

        public void Bind(AudioService audio, RaceManager manager)
        {
            _audio = audio;
            _library = audio.Library;
            _manager = manager;
            _manager.CountdownTick += HandleCountdown;
            _manager.CountdownGo += HandleGo;
            _manager.RacerFinished += HandleFinished;
            _manager.StandingsChanged += HandleStandings;
            for (int i = 0; i < _library.worldMusic.Count; i++)
            {
                WorldMusic world = _library.worldMusic[i];
                if (world != null && world.clip != null)
                {
                    _worldHashes.Add(SeedUtility.StableHash(world.worldId));
                    _worldClips.Add(world.clip);
                }
            }
        }

        private void Start()
        {
            ServiceLocator.TryGet(out _events);
            ServiceLocator.TryGet(out _director);
            if (_events != null)
            {
                _events.Any += HandleEvent;
            }

            // The first world's music from the start of the countdown.
            TrackDefinition track = _director != null ? _director.TrackDefinition : null;
            string world = track != null && track.HasLegs && track.Legs[0].world != null ? track.Legs[0].world.WorldId : "meadow";
            _audio.PlayMusic(_library.MusicFor(world), 1f);
        }

        private void OnDestroy()
        {
            if (_events != null)
            {
                _events.Any -= HandleEvent;
            }

            if (_manager != null)
            {
                _manager.CountdownTick -= HandleCountdown;
                _manager.CountdownGo -= HandleGo;
                _manager.RacerFinished -= HandleFinished;
                _manager.StandingsChanged -= HandleStandings;
            }

            if (_audio != null)
            {
                _audio.SetMusicPitch(1f);
            }
        }

        private bool IsPlayer(int racerId)
        {
            return _manager.Player != null && racerId == _manager.Player.RacerId;
        }

        private void HandleEvent(RaceEventData e)
        {
            if (!IsPlayer(e.RacerId))
            {
                return;
            }

            switch (e.Type)
            {
                case RaceEventType.CoinCollected:
                    // P15: each coin in a quick streak rings a little higher (up to about +40%).
                    _coinStreak = e.RaceTime - _lastCoinTime <= CoinStreakGap ? _coinStreak + 1 : 0;
                    _lastCoinTime = e.RaceTime;
                    _audio.Play(_library.coin, 1f + Mathf.Min(_coinStreak, 10) * 0.04f);
                    break;
                case RaceEventType.CheckpointReached: _audio.Play(_library.star, 0.8f); break;
                case RaceEventType.StarCollected: _audio.Play(_library.star); break;
                case RaceEventType.Jumped: _audio.Play(_library.jump); break;
                case RaceEventType.Slid: _audio.Play(_library.slide); break;
                case RaceEventType.LaneChanged: _audio.Play(_library.laneSwish); break;
                case RaceEventType.ObstacleHit:
                    _coinStreak = 0;
                    _audio.Play(_library.stumble);
                    PlayVoice(1.25f);
                    break;
                case RaceEventType.PowerUpCollected:
                    _audio.Play(Pick(_library.powerUpPickups, e.ValueA));
                    break;
                case RaceEventType.PowerUpStarted:
                    if (e.ValueA == ZoomiesIndex())
                    {
                        _audio.SetMusicPitch(1.03f);
                    }

                    break;
                case RaceEventType.PowerUpEnded:
                    _audio.Play(_library.powerUpEnd);
                    if (e.ValueA == ZoomiesIndex())
                    {
                        _audio.SetMusicPitch(1f);
                    }

                    break;
                case RaceEventType.ShieldConsumed: _audio.Play(_library.shieldPop); break;
                case RaceEventType.SignatureUsed:
                    _audio.Play(Pick(_library.signatures, e.ValueA));
                    PlayVoice(1f);
                    break;
                case RaceEventType.GoldenPawCollected:
                case RaceEventType.LetterCollected:
                    _audio.Play(_library.treasure);
                    break;
                case RaceEventType.WorldChanged:
                    // Cross-fade over the gateway (about two seconds of running).
                    _audio.PlayMusic(ClipForWorldHash(e.ValueB), 2f);

                    // P15: the gateway "whoosh" - the lane swish, slowed right down.
                    _audio.Play(_library.laneSwish, 0.55f);
                    break;
            }
        }

        private static SoundDefinition Pick(SoundDefinition[] sounds, int index)
        {
            return sounds != null && index >= 0 && index < sounds.Length ? sounds[index] : null;
        }

        private AudioClip ClipForWorldHash(int hash)
        {
            for (int i = 0; i < _worldHashes.Count; i++)
            {
                if (_worldHashes[i] == hash)
                {
                    return _worldClips[i];
                }
            }

            return _library.defaultRaceMusic;
        }

        private int ZoomiesIndex()
        {
            if (_zoomiesIndex >= 0 || _manager.Player == null)
            {
                return _zoomiesIndex;
            }

            var powers = _manager.Player.GetComponent<PowerUpController>();
            if (powers != null && powers.Catalog != null)
            {
                IReadOnlyList<PowerUpDefinition> list = powers.Catalog.PowerUps;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] != null && list[i].PowerUpId == "zoomies")
                    {
                        _zoomiesIndex = i;
                    }
                }
            }

            return _zoomiesIndex;
        }

        private void PlayVoice(float pitch)
        {
            var runner = _manager.Player != null ? _manager.Player.Runner : null;
            if (runner != null && runner.Pet != null)
            {
                _audio.PlayPetVoice(runner.Pet.Species, pitch * (runner.Pet.PetId == "pepper" ? 1.15f : 1f));
            }
        }

        private void HandleCountdown(int number)
        {
            _audio.Play(_library.countdownBeep);
        }

        private void HandleGo()
        {
            _audio.Play(_library.go);
            _lastPosition = _manager.Player != null ? _manager.Player.Position : 0;
        }

        private void HandleFinished(RaceParticipant participant, int place)
        {
            if (participant != null && participant.IsPlayer)
            {
                _audio.PlayJingle(_library.finishJingle);
                PlayVoice(1f);
            }
        }

        private void HandleStandings(IReadOnlyList<RaceParticipant> standings)
        {
            if (_manager.State != RaceState.Racing || _manager.Player == null)
            {
                return;
            }

            int position = _manager.Player.Position;
            if (_lastPosition > 0 && position < _lastPosition)
            {
                _audio.Play(_library.overtake);
            }

            _lastPosition = position;
        }

        private void Update()
        {
            // Landing: the moment the child's pet touches down after a jump.
            var runner = _manager != null && _manager.Player != null ? _manager.Player.Runner : null;
            if (runner == null || _manager.State != RaceState.Racing)
            {
                return;
            }

            bool airborne = runner.IsJumping;
            if (_wasAirborne && !airborne)
            {
                _audio.Play(_library.land);
            }

            _wasAirborne = airborne;
        }
    }
}
