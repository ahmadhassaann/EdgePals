using System.Collections.Generic;
using EdgePals.Core;
using EdgePals.Data;
using EdgePals.Gameplay;
using EdgePals.Progression;
using EdgePals.Session;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace EdgePals.Tests
{
    /// <summary>
    /// P15 without Play mode: the accessibility settings persist, save v4 migrates (veterans
    /// never see the tutorial), Puppy School's track exists and teaches every move early and is
    /// hidden from Single Race, the tutorial session flags, and first-time hints are shown once.
    /// </summary>
    public sealed class OnboardingP15Tests
    {
        private const string Reduce = "edgepals.settings.reduceMotion";
        private const string Large = "edgepals.settings.largeHud";
        private const string Tap = "edgepals.settings.tapControls";

        [Test]
        public void AccessibilitySettings_PersistAndReset()
        {
            int reduce = PlayerPrefs.GetInt(Reduce, 0), large = PlayerPrefs.GetInt(Large, 0), tap = PlayerPrefs.GetInt(Tap, 0);
            try
            {
                var settings = new EdgePals.Core.SettingsService();
                settings.Initialize();
                int changes = 0;
                settings.SettingsChanged += () => changes++;
                settings.ReduceMotion = true;
                settings.LargeHud = true;
                settings.TapControls = true;
                settings.Save();
                Assert.AreEqual(3, changes, "Each new setting raises SettingsChanged.");

                var reloaded = new EdgePals.Core.SettingsService();
                reloaded.Initialize();
                Assert.IsTrue(reloaded.ReduceMotion);
                Assert.IsTrue(reloaded.LargeHud);
                Assert.IsTrue(reloaded.TapControls);

                reloaded.ResetToDefaults();
                Assert.IsFalse(reloaded.ReduceMotion);
                Assert.IsFalse(reloaded.LargeHud);
                Assert.IsFalse(reloaded.TapControls);
            }
            finally
            {
                PlayerPrefs.SetInt(Reduce, reduce);
                PlayerPrefs.SetInt(Large, large);
                PlayerPrefs.SetInt(Tap, tap);
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void SaveV3_Migrates_VeteransSkipTheTutorial_NewPlayersDoNot()
        {
            var veteran = JsonUtility.FromJson<SaveData>("{\"saveVersion\":3,\"pawCoins\":50,\"racesFinished\":6}");
            Assert.IsTrue(veteran.MigrateToCurrent());
            Assert.AreEqual(4, SaveData.CurrentSaveVersion);
            Assert.AreEqual(SaveData.CurrentSaveVersion, veteran.saveVersion);
            Assert.IsTrue(veteran.tutorialDone, "A player who has raced before is never sent to Puppy School.");
            Assert.IsTrue(veteran.firstRealRaceDone);
            Assert.IsNotNull(veteran.seenHintIds);

            var fresh = JsonUtility.FromJson<SaveData>("{\"saveVersion\":3,\"racesFinished\":0}");
            fresh.MigrateToCurrent();
            Assert.IsFalse(fresh.tutorialDone);
            Assert.IsFalse(fresh.firstRealRaceDone);

            var brandNew = new SaveData();
            Assert.IsFalse(brandNew.tutorialDone, "A new save starts with Puppy School to do.");
        }

        [Test]
        public void Hints_AreShownOncePerPowerUp_AndTutorialFlagsStick()
        {
            var profile = new ProfileService(null, null);
            profile.Initialize();
            Assert.IsFalse(profile.TutorialDone);
            Assert.IsTrue(profile.MarkHintSeen("powerup.zoomies"));
            Assert.IsFalse(profile.MarkHintSeen("powerup.zoomies"), "The same hint is never shown twice.");
            Assert.IsTrue(profile.MarkHintSeen("powerup.paw_magnet"));
            profile.MarkTutorialDone();
            profile.MarkFirstRealRaceDone();
            Assert.IsTrue(profile.TutorialDone);
            Assert.IsTrue(profile.FirstRealRaceDone);
        }

        [Test]
        public void TutorialSession_IsASoloSingleRace_WithEasyRivals()
        {
            var track = ScriptableObject.CreateInstance<TrackDefinition>();
            RaceSession session = RaceSession.ForTutorial(track, "biscuit");
            Assert.IsTrue(session.IsTutorial);
            Assert.AreEqual(GameModeType.SingleRace, session.Mode);
            Assert.AreEqual(AiSkillTier.Easy, session.Difficulty);
            Assert.AreSame(track, session.CurrentTrack);
            StringAssert.Contains("Puppy School", SessionService.Describe(session));
            Object.DestroyImmediate(track);
        }

        [Test]
        public void PuppySchoolTrack_IsShort_TeachesEveryMove_AndIsNotInSingleRace()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<SessionCatalog>("Assets/EdgePals/Data/Session/SessionCatalog.asset");
            var config = AssetDatabase.LoadAssetAtPath<TrackConfig>("Assets/EdgePals/Data/Tracks/TrackConfig.asset");
            var library = AssetDatabase.LoadAssetAtPath<TrackSegmentLibrary>("Assets/EdgePals/Data/Tracks/TrackSegmentLibrary.asset");
            Assert.IsNotNull(catalog, "Build Everything first.");
            Assert.IsNotNull(config);
            TrackDefinition track = catalog.TutorialTrack;
            Assert.IsNotNull(track, "The session catalog has no Puppy School track (Tools > EdgePals > Onboarding).");

            TrackPlan plan = TrackPlan.Build(track, library);
            plan.BuildRows(config);
            var issues = new List<ValidationIssue>();
            Assert.IsTrue(plan.Validate(config, issues), "Puppy School must pass track validation.");

            bool jump = false, slide = false, blocked = false;
            for (int i = 0; i < Mathf.Min(8, plan.Rows.Count); i++)
            {
                for (int lane = 0; lane < config.LaneCount; lane++)
                {
                    jump |= plan.Rows[i].GetAction(lane) == EvasionAction.Jump;
                    slide |= plan.Rows[i].GetAction(lane) == EvasionAction.Slide;
                    blocked |= !plan.Rows[i].IsLaneSafe(lane);
                }
            }

            Assert.IsTrue(jump && slide && blocked, "The first rows must need a jump, a slide and a lane change.");

            // Roughly 30 s of running (the lessons' slow motion comes on top).
            float seconds = plan.FinishDistance / Mathf.Max(1f, config.BaseForwardSpeed);
            Debug.Log("[EdgePals test] P15 Puppy School: " + plan.Segments.Count + " segments, " + plan.FinishDistance.ToString("0") +
                      "m, ~" + seconds.ToString("0") + "s at base speed, " + plan.Rows.Count + " rows.");
            Assert.That(seconds, Is.InRange(18f, 45f));

            if (catalog.Tracks != null)
            {
                CollectionAssert.DoesNotContain(new List<TrackDefinition>(catalog.Tracks.Tracks), track,
                    "Puppy School is not a Single Race track.");
            }
        }
    }
}
