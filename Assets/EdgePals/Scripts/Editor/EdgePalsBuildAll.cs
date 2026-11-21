using UnityEditor;
using UnityEngine;

namespace EdgePals.EditorTools
{
    /// <summary>
    /// Runs every content generator for Modules 1-4 in the required order, so a fresh
    /// checkout becomes playable in one step.
    ///
    /// Also callable from the command line:
    /// Unity.exe -batchmode -quit -projectPath &lt;path&gt; -executeMethod EdgePals.EditorTools.EdgePalsBuildAll.Run
    /// </summary>
    public static class EdgePalsBuildAll
    {
        private static bool _running;

        /// <summary>
        /// True while Build Everything is running, or in batch mode. The individual generators'
        /// confirmation dialogs auto-accept then - Unity 6.3 answers every dialog with Cancel in
        /// batch mode, and one up-front confirmation is enough for the whole chain.
        /// </summary>
        public static bool SkipConfirmation => _running || Application.isBatchMode;

        [MenuItem("Tools/EdgePals/Build Everything (Modules 1-4)", priority = -100)]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorUtility.DisplayDialog(
                    "EdgePals - Build Everything",
                    "Runs Module 1 setup, then builds the track, pet, race field and Race01 scene.\n\n" +
                    "Existing assets are left untouched, but Race01.unity is regenerated.",
                    "Build",
                    "Cancel"))
            {
                return;
            }

            _running = true;
            try
            {
                Debug.Log("[EdgePals] Build Everything: Module 1 setup...");
                EdgePalsSetup.RunFullSetup();
                EdgePalsQualitySetup.ConfigureQualityTiers();

                Debug.Log("[EdgePals] Build Everything: Module 3 track content...");
                EdgePalsTrackContent.BuildAll();

                Debug.Log("[EdgePals] Build Everything: Module 2 pet content...");
                EdgePalsPetContent.BuildAll();

                Debug.Log("[EdgePals] Build Everything: Module 4 race field...");
                EdgePalsRaceField.BuildAll();

                Debug.Log("[EdgePals] Build Everything: P05 power-ups and signature moves...");
                EdgePalsPowerUpContent.BuildAll();

                Debug.Log("[EdgePals] Build Everything: P10 wardrobe items and menu icons...");
                EdgePals.EditorTools.UI.EdgePalsCosmeticsContent.BuildAll();

                Debug.Log("[EdgePals] Build Everything: P04 pets (Biscuit, Luna, Clover, Pepper)...");
                EdgePals.EditorTools.Pets.EdgePalsPetBuilder.BuildAll();

                Debug.Log("[EdgePals] Build Everything: approved third-party packs in _TempPlanning/Downloads...");
                EdgePals.EditorTools.ThirdParty.EdgePalsAssetImporter.ImportAllKnownPacks();

                Debug.Log("[EdgePals] Build Everything: Sunny Meadow visuals...");
                EdgePals.EditorTools.Visuals.EdgePalsVisualsContent.BuildMeadowDressing();

                Debug.Log("[EdgePals] Build Everything: P06 worlds (Splashy River, gateways, Track02)...");
                EdgePals.EditorTools.Worlds.EdgePalsWorldContent.BuildAll();

                Debug.Log("[EdgePals] Build Everything: P08 game modes, cups, scoring, Endless...");
                EdgePalsSessionContent.BuildAll();

                Debug.Log("[EdgePals] Build Everything: P15 Puppy School (tutorial track)...");
                EdgePalsOnboardingContent.BuildAll();

                Debug.Log("[EdgePals] Build Everything: P09 race HUD (font, atlas, prefab)...");
                EdgePals.EditorTools.UI.EdgePalsHudContent.BuildAll();

                Debug.Log("[EdgePals] Build Everything: P12 progression (rewards, missions, album, golden paws)...");
                EdgePalsProgressionContent.BuildAll();

                Debug.Log("[EdgePals] Build Everything: P13 audio (approved CC0 packs in _TempPlanning/Downloads/Audio)...");
                EdgePalsAudioContent.BuildAll();

                Debug.Log("[EdgePals] Build Everything: P10 menus, Results scene, loading screen, languages...");
                EdgePals.EditorTools.UI.EdgePalsMenuContent.BuildAll();

                Debug.Log("[EdgePals] Build Everything: Race01 scene...");
                EdgePalsRaceScene.BuildRaceScene();

                EdgePalsRaceScene.ValidateAllSegments();
                EdgePalsSetup.ValidateSetup();
            }
            finally
            {
                _running = false;
            }

            Debug.Log("[EdgePals] Build Everything finished. Open Assets/EdgePals/Scenes/Race01.unity and press Play.");
        }
    }
}
