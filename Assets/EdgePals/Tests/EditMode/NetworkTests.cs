using System.Collections.Generic;
using EdgePals.Network;
using EdgePals.Race;
using NUnit.Framework;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EdgePals.Tests
{
    /// <summary>
    /// P11 without a network: room codes and nicknames come only from the word lists, every
    /// message survives a write/read round trip, the host's ranking is deterministic, and no
    /// screen anywhere offers a text box.
    /// </summary>
    public sealed class NetworkTests
    {
        [Test]
        public void RoomCodes_EveryCode_RoundTripsThroughItsText()
        {
            int checkedCodes = 0;
            for (int a = 0; a < NetWords.CodeAdjectives.Length; a++)
            {
                for (int b = 0; b < NetWords.CodeAnimals.Length; b++)
                {
                    for (int n = 10; n <= 99; n++)
                    {
                        var code = new RoomCode(a, b, n);
                        Assert.IsTrue(code.IsValid);
                        Assert.IsTrue(NetWords.TryParse(code.ToString(), out RoomCode back), code.ToString());
                        Assert.AreEqual(code, back);
                        checkedCodes++;
                    }
                }
            }

            Assert.AreEqual(16 * 16 * 90, checkedCodes);
            Assert.AreEqual("SUNNY-CAT-42", new RoomCode(0, 0, 42).ToString());
        }

        [TestCase("")]
        [TestCase("SUNNY-CAT")]
        [TestCase("SUNNY-CAT-9")]
        [TestCase("SUNNY-CAT-100")]
        [TestCase("GRUMPY-CAT-42")]
        [TestCase("SUNNY-SHARK-42")]
        [TestCase("SUNNY-CAT-XX")]
        public void RoomCodes_AnythingElse_IsRejected(string text)
        {
            Assert.IsFalse(NetWords.TryParse(text, out _));
        }

        [Test]
        public void Nicknames_AreTwoListWordsAndANumber()
        {
            var random = new System.Random(7);
            for (int i = 0; i < 500; i++)
            {
                string nick = NetWords.Nickname(random.Next(64), random.Next(64), random.Next(-5, 200));
                string[] parts = nick.Split(' ');
                Assert.AreEqual(3, parts.Length, nick);
                Assert.IsTrue(int.TryParse(parts[2], out int number) && number >= 1 && number <= 99, nick);
            }

            Assert.AreEqual("Brave Bunny 12", NetWords.Nickname(0, 0, 12));
        }

        [Test]
        public void Messages_RoundTrip()
        {
            var slot = new LobbySlot
            {
                State = SlotState.Human, ClientId = 3, NickAdjective = 4, NickAnimal = 5, NickNumber = 42, Pet = 2, Ready = true,
                Outfit0 = 1, Outfit1 = NetMsg.None, Outfit2 = 7, Outfit3 = 9, Outfit4 = NetMsg.None, Outfit5 = 11
            };
            var config = new RoomConfig { Mode = RoomMode.SingleRace, Cup = 1, Track = 5, Difficulty = 2, QuickRace = true };
            var state = new RacerNetState
            {
                Slot = 3, RaceTime = 12.5f, Distance = 140.25f, Lane = 2, Flags = RacerNetState.Airborne | RacerNetState.Stumbling, Speed = 9.5f,
                PowerUp = 1, PowerUpLeft = 2.5f, Combo = 4
            };
            var placing = new NetPlacing
            {
                Slot = 1, Position = 2, Finished = true, FinishTime = 61.5f, Distance = 520f, ObstacleHits = 3,
                Stats = new RacerStats { Score = 1234, Coins = 17, Stars = 2, CleanPasses = 9, PerfectActions = 4, NearMisses = 1, BestCombo = 3, PowerUpsUsed = 2 }
            };

            using (var w = new FastBufferWriter(512, Allocator.Temp))
            {
                slot.Write(w);
                config.Write(w);
                state.Write(w);
                placing.Write(w);
                using (var r = new FastBufferReader(w, Allocator.Temp))
                {
                    var slotBack = new LobbySlot();
                    var configBack = new RoomConfig();
                    var stateBack = new RacerNetState();
                    var placingBack = new NetPlacing();
                    slotBack.Read(r);
                    configBack.Read(r);
                    stateBack.Read(r);
                    placingBack.Read(r);
                    Assert.AreEqual(slot, slotBack);
                    Assert.AreEqual(config, configBack);
                    Assert.AreEqual(state, stateBack);
                    Assert.AreEqual(placing.Stats.Score, placingBack.Stats.Score);
                    Assert.AreEqual(placing.Stats.PowerUpsUsed, placingBack.Stats.PowerUpsUsed);
                    Assert.AreEqual(placing.FinishTime, placingBack.FinishTime);
                    Assert.AreEqual(placing.ObstacleHits, placingBack.ObstacleHits);
                }
            }

            Assert.LessOrEqual(RacerNetState.Size, 24, "A pet's state should stay tiny (12 per second).");
        }

        [Test]
        public void Ranking_FinishersByTime_ThenDistance_TiesBySlot()
        {
            var placings = new[]
            {
                new NetPlacing { Slot = 0, Finished = false, Distance = 400f },
                new NetPlacing { Slot = 1, Finished = true, FinishTime = 70f, Distance = 500f },
                new NetPlacing { Slot = 2, Finished = true, FinishTime = 65f, Distance = 500f },
                new NetPlacing { Slot = 3, Finished = false, Distance = 400f }
            };
            var order = new List<int>();
            OnlineRace.Rank(placings, placings.Length, order);
            CollectionAssert.AreEqual(new[] { 2, 1, 0, 3 }, order);
            Assert.AreEqual(1, placings[2].Position);
            Assert.AreEqual(2, placings[1].Position);
            Assert.AreEqual(3, placings[0].Position);
            Assert.AreEqual(4, placings[3].Position);
        }

        /// <summary>Acceptance: no text input anywhere (codes are tapped, nicknames generated).</summary>
        [Test]
        public void NoTextInput_InAnyPrefabOrScene()
        {
            var found = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/EdgePals" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab != null && (prefab.GetComponentsInChildren<TMP_InputField>(true).Length > 0 ||
                                       prefab.GetComponentsInChildren<UnityEngine.UI.InputField>(true).Length > 0))
                {
                    found.Add(path);
                }
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/EdgePals/Scenes" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    if (root.GetComponentsInChildren<TMP_InputField>(true).Length > 0 ||
                        root.GetComponentsInChildren<UnityEngine.UI.InputField>(true).Length > 0)
                    {
                        found.Add(path + ":" + root.name);
                    }
                }

                if (SceneManager.sceneCount > 1)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }

            CollectionAssert.IsEmpty(found, "Text input found: " + string.Join(", ", found));
        }
    }
}
