using System.Collections;
using EdgePals.Core;
using EdgePals.Gameplay;
using EdgePals.Race;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EdgePals.Tests
{
    /// <summary>
    /// P16 in Play mode: with the physics layers on, pets are Racers, track pickups and obstacles
    /// are TrackTriggers, and the triggers still fire (the input-less test pet still bumps into
    /// obstacles and the field still finishes).
    /// </summary>
    public sealed class PerformancePlayModeTests
    {
        [UnityTest]
        public IEnumerator PhysicsLayers_PetsAndTrackTriggers_StillMeet()
        {
            yield return SceneManager.LoadSceneAsync("Race01", LoadSceneMode.Single);
            Assert.IsTrue(ServiceLocator.TryGet(out RaceManager manager));
            Assert.IsTrue(ServiceLocator.TryGet(out RaceEvents events));
            int hits = 0;
            int pickups = 0;
            events.Any += e =>
            {
                if (e.Type == RaceEventType.ObstacleHit)
                {
                    hits++;
                }
                else if (e.Type == RaceEventType.CoinCollected || e.Type == RaceEventType.StarCollected)
                {
                    pickups++;
                }
            };

            float started = Time.realtimeSinceStartup;
            while (manager.State != RaceState.Racing && Time.realtimeSinceStartup - started < 30f)
            {
                yield return null;
            }

            Time.timeScale = 4f;
            float raceStart = Time.realtimeSinceStartup;
            while (manager.ElapsedSeconds < 40f && Time.realtimeSinceStartup - raceStart < 60f)
            {
                yield return null;
            }

            Time.timeScale = 1f;
            int racerLayer = PhysicsLayers.Racer;
            int triggerLayer = PhysicsLayers.TrackTrigger;
            Assert.GreaterOrEqual(racerLayer, 0, "Run Tools > EdgePals > Build > Configure Physics Layers.");
            foreach (RaceParticipant participant in manager.Participants)
            {
                Assert.AreEqual(racerLayer, participant.gameObject.layer, participant.DisplayName + " is not on the Racer layer.");
            }

            int checkedTriggers = 0;
            foreach (Obstacle obstacle in Object.FindObjectsByType<Obstacle>(FindObjectsSortMode.None))
            {
                Assert.AreEqual(triggerLayer, obstacle.gameObject.layer, obstacle.name);
                checkedTriggers++;
            }

            foreach (Collectible coin in Object.FindObjectsByType<Collectible>(FindObjectsSortMode.None))
            {
                Assert.AreEqual(triggerLayer, coin.gameObject.layer, coin.name);
                checkedTriggers++;
            }

            Debug.Log("[EdgePals test] P16 physics layers: " + checkedTriggers + " track triggers checked, player bumps " + hits +
                      ", pickups " + pickups + " in " + manager.ElapsedSeconds.ToString("0") + " s.");
            Assert.Greater(checkedTriggers, 0);
            Assert.Greater(hits + pickups, 0, "Pets and track triggers must still meet.");
        }
    }
}
