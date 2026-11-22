using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.Gameplay;
using EdgePals.PowerUps;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace EdgePals.Tests
{
    /// <summary>
    /// P05: the power-up and signature rules (<see cref="PowerUpState"/>, pure data), and bubble
    /// placement on the real Sunny Meadow track (<see cref="PowerUpPlanner"/> + validator).
    /// </summary>
    public sealed class PowerUpStateTests
    {
        private const string CatalogPath = "Assets/EdgePals/Data/PowerUps/PowerUpCatalog.asset";
        private const string TrackConfigPath = "Assets/EdgePals/Data/Tracks/TrackConfig.asset";
        private const string TrackPath = "Assets/EdgePals/Data/Tracks/Track01_SunnyMeadow.asset";
        private const string LibraryPath = "Assets/EdgePals/Data/Tracks/TrackSegmentLibrary.asset";

        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object created in _created)
            {
                Object.DestroyImmediate(created);
            }

            _created.Clear();
        }

        private PowerUpDefinition PowerUp(PowerUpEffect effect, float duration, float magnitude, float settle = 0f)
        {
            var definition = ScriptableObject.CreateInstance<PowerUpDefinition>();
            definition.EditorSetup(effect.ToString(), effect.ToString(), effect, duration, magnitude, settle, Color.white, null, null);
            _created.Add(definition);
            return definition;
        }

        private SignatureMoveDefinition Move(SignatureEffect effect, int charge, float magnitude, float immunity = 0f)
        {
            var definition = ScriptableObject.CreateInstance<SignatureMoveDefinition>();
            definition.EditorSetup(effect.ToString(), effect.ToString(), effect, charge, magnitude, immunity);
            _created.Add(definition);
            return definition;
        }

        [Test]
        public void ZoomiesBoostsThenSettlesAndIsImmuneThroughout()
        {
            var state = new PowerUpState(25);
            state.Collect(PowerUp(PowerUpEffect.Zoomies, 3f, 1.18f, 1f));

            Assert.AreEqual(1.18f, state.SpeedMultiplier, 1e-4f);
            Assert.IsTrue(state.IsObstacleImmune);

            state.Tick(3.01f);
            Assert.IsTrue(state.IsSettling);
            Assert.IsTrue(state.IsObstacleImmune, "Immune during the slow-down after the boost.");

            state.Tick(0.5f);
            Assert.Less(state.SpeedMultiplier, 1.18f);
            Assert.Greater(state.SpeedMultiplier, 1f);
            Assert.IsTrue(state.IsObstacleImmune);

            state.Tick(0.51f);
            Assert.IsFalse(state.IsObstacleImmune);
            Assert.AreEqual(1f, state.SpeedMultiplier, 1e-4f);
        }

        [Test]
        public void ANewTimedPickupReplacesTheOldOneButZoomiesStillSettles()
        {
            var state = new PowerUpState(25);
            PowerUpDefinition zoomies = PowerUp(PowerUpEffect.Zoomies, 3f, 1.18f, 1f);
            state.Collect(zoomies);
            state.Tick(1f);

            PowerUpDefinition replaced = state.Collect(PowerUp(PowerUpEffect.DoubleCoins, 8f, 2f));
            Assert.AreSame(zoomies, replaced);
            Assert.AreEqual(2f, state.CoinMultiplier);
            Assert.IsTrue(state.IsSettling, "A boost cut short must ease out, never stop dead past the top speed.");
            Assert.IsTrue(state.IsObstacleImmune);
        }

        [Test]
        public void ShieldStacksWithATimedPowerUpAndAbsorbsExactlyOneHit()
        {
            var state = new PowerUpState(25);
            state.Collect(PowerUp(PowerUpEffect.PawMagnet, 6f, 12f));
            state.Collect(PowerUp(PowerUpEffect.BubbleShield, 15f, 0f));

            Assert.AreEqual(12f, state.MagnetRadius);
            Assert.IsTrue(state.HasShield);

            Assert.IsTrue(state.TryAbsorbHit(out bool used));
            Assert.IsTrue(used);
            Assert.IsFalse(state.HasShield);
            Assert.IsFalse(state.TryAbsorbHit(out _), "The second hit is a normal stumble.");
            Assert.AreEqual(12f, state.MagnetRadius, "The magnet is untouched by the shield.");
        }

        [Test]
        public void ShieldExpires()
        {
            var state = new PowerUpState(25);
            state.Collect(PowerUp(PowerUpEffect.BubbleShield, 15f, 0f));
            int change = state.Tick(15.01f);
            Assert.IsFalse(state.HasShield);
            Assert.AreNotEqual(0, change & PowerUpChange.ShieldExpired);
        }

        [Test]
        public void ImmunityDoesNotSpendTheShield()
        {
            var state = new PowerUpState(25);
            state.Collect(PowerUp(PowerUpEffect.BubbleShield, 15f, 0f));
            state.Collect(PowerUp(PowerUpEffect.Zoomies, 3f, 1.18f, 1f));
            Assert.IsTrue(state.TryAbsorbHit(out bool used));
            Assert.IsFalse(used);
            Assert.IsTrue(state.HasShield);
        }

        [Test]
        public void SpringPawsGivesThreeCrateClearingJumpsThenEnds()
        {
            var state = new PowerUpState(25);
            state.Collect(PowerUp(PowerUpEffect.SpringPaws, 10f, 3f));

            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(PowerUpState.SpringJumpHeight, state.OnJumpStarted(out int change));
                Assert.IsTrue(state.JumpClearsCrates);
                state.OnLanded();
                Assert.IsFalse(state.JumpClearsCrates);
                Assert.AreEqual(i == 2, (change & PowerUpChange.TimedEnded) != 0);
            }

            Assert.IsNull(state.Timed);
            Assert.AreEqual(1f, state.OnJumpStarted(out _));
            Assert.IsFalse(state.JumpClearsCrates);
        }

        [Test]
        public void SpringPawsTimesOut()
        {
            var state = new PowerUpState(25);
            state.Collect(PowerUp(PowerUpEffect.SpringPaws, 10f, 3f));
            state.Tick(10.01f);
            Assert.AreEqual(0, state.SpringJumpsLeft);
            Assert.AreEqual(1f, state.OnJumpStarted(out _));
        }

        [Test]
        public void SignatureChargesFromCoinsAndFiresOnce()
        {
            var state = new PowerUpState(25);
            SignatureMoveDefinition bark = Move(SignatureEffect.HappyBark, 25, 5f);

            Assert.IsFalse(state.TryUseSignature(bark, 1.18f), "Not charged yet.");
            Assert.IsFalse(state.AddCoins(24));
            Assert.AreEqual(24f / 25f, state.SignatureCharge01, 1e-4f);
            Assert.IsTrue(state.AddCoins(5), "Becomes ready exactly once.");
            Assert.IsFalse(state.AddCoins(5));

            Assert.IsTrue(state.TryUseSignature(bark, 1.18f));
            Assert.IsTrue(state.HasShield);
            Assert.AreEqual(0f, state.SignatureCharge01);
            Assert.IsFalse(state.TryUseSignature(bark, 1.18f));
        }

        [Test]
        public void EachSignatureDoesItsJob()
        {
            var dash = new PowerUpState(10);
            dash.AddCoins(10);
            dash.TryUseSignature(Move(SignatureEffect.CatDash, 10, 0.08f, 0.4f), 1.18f);
            Assert.IsTrue(dash.IsObstacleImmune);
            dash.Tick(0.41f);
            Assert.IsFalse(dash.IsObstacleImmune);

            var hop = new PowerUpState(10);
            hop.AddCoins(10);
            hop.TryUseSignature(Move(SignatureEffect.SuperHop, 10, 1f), 1.18f);
            Assert.AreEqual(PowerUpState.SpringJumpHeight, hop.OnJumpStarted(out _));
            Assert.IsTrue(hop.JumpClearsCrates);
            hop.OnLanded();
            Assert.AreEqual(1f, hop.OnJumpStarted(out _));

            var zoom = new PowerUpState(10);
            zoom.AddCoins(10);
            zoom.TryUseSignature(Move(SignatureEffect.MiniZoomies, 10, 1.5f), 1.18f);
            Assert.AreEqual(1.18f, zoom.SpeedMultiplier, 1e-4f);
            zoom.Tick(1.51f);
            Assert.IsTrue(zoom.IsSettling);
            zoom.Tick(1.01f);
            Assert.AreEqual(1f, zoom.SpeedMultiplier, 1e-4f);
        }

        [Test]
        public void ResetClearsEverything()
        {
            var state = new PowerUpState(25);
            state.AddCoins(20);
            state.Collect(PowerUp(PowerUpEffect.Zoomies, 3f, 1.18f, 1f));
            state.Collect(PowerUp(PowerUpEffect.BubbleShield, 15f, 0f));
            state.Reset();
            Assert.IsNull(state.Timed);
            Assert.IsFalse(state.HasShield);
            Assert.IsFalse(state.IsObstacleImmune);
            Assert.AreEqual(0f, state.SignatureCharge01);
            Assert.AreEqual(1f, state.SpeedMultiplier);
        }

        [Test]
        public void BubblesOnTheRealTrackAreDeterministicAndPassValidation()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<PowerUpCatalog>(CatalogPath);
            var config = AssetDatabase.LoadAssetAtPath<TrackConfig>(TrackConfigPath);
            var track = AssetDatabase.LoadAssetAtPath<TrackDefinition>(TrackPath);
            var library = AssetDatabase.LoadAssetAtPath<TrackSegmentLibrary>(LibraryPath);
            Assert.IsNotNull(catalog, "Build the power-up content first.");
            Assert.IsNotNull(config);
            Assert.IsNotNull(track);
            Assert.IsNotNull(library);

            TrackPlan plan = TrackPlan.Build(track, library);
            plan.BuildRows(config);

            var first = new List<PlannedPowerUp>();
            var second = new List<PlannedPowerUp>();
            PowerUpPlanner.Build(plan, config, track, catalog, first);
            PowerUpPlanner.Build(plan, config, track, catalog, second);

            Assert.Greater(first.Count, 1, "The track should have some power-up bubbles.");
            Assert.AreEqual(first.Count, second.Count);
            for (int i = 0; i < first.Count; i++)
            {
                Assert.AreEqual(first[i].Distance, second[i].Distance);
                Assert.AreEqual(first[i].Lane, second[i].Lane);
                Assert.AreSame(first[i].Definition, second[i].Definition);
            }

            float quietEnd = plan.Segments[catalog.QuietSegmentsAtStart].StartDistance;
            Assert.GreaterOrEqual(first[0].Distance, quietEnd, "No bubbles in the opening segments.");

            var issues = new List<ValidationIssue>();
            TrackValidator.ValidatePowerUps(plan.Rows, first, config, issues);
            foreach (ValidationIssue issue in issues)
            {
                Debug.LogError(issue.ToString());
            }

            Assert.IsTrue(TrackValidator.HasNoErrors(issues));

            var report = new System.Text.StringBuilder("[EdgePals power-ups] " + first.Count + " bubbles:");
            foreach (PlannedPowerUp bubble in first)
            {
                report.Append(' ').Append(bubble.Definition.PowerUpId).Append('@').Append(bubble.Distance.ToString("0")).Append("m/L").Append(bubble.Lane);
            }

            Debug.Log(report.ToString());
        }
    }
}
