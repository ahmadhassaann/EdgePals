using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.PowerUps;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// Pet select (P10): the pets on a turntable - swipe or tap the arrows to browse. Each pet
    /// shows its name, three stats as paws (Speed, Agility, Jump; never numbers), its signature
    /// move icon with one line about it, and a happy cheer when chosen. Locked pets are dark
    /// silhouettes with what unlocks them (icon + progress), and cannot be chosen.
    /// Then: Grand Prix -> cup select, Quick Race -> track select, Endless -> straight to the run.
    /// </summary>
    public sealed class PetSelectScreen : MenuScreen
    {
        private const int MaxPaws = 5;

        private TMP_Text _name;
        private TMP_Text _signatureText;
        private Image _signatureIcon;
        private readonly Image[][] _paws = new Image[3][];
        private GameObject _locked;
        private Image _lockedIcon;
        private TMP_Text _lockedText;
        private GameObject _info;
        private HudButton _go;
        private RaceIntent _intent;
        private int _index;
        private readonly Dictionary<string, int[]> _statPaws = new Dictionary<string, int[]>();
        private UiPulse _shake;
        private RectTransform _goRect;

        public int Index => _index;

        protected override void OnAttach()
        {
            _name = Part<TMP_Text>("Name");
            _info = Part<RectTransform>("Info").gameObject;
            _signatureText = Part<TMP_Text>("Info/Signature/Text");
            _signatureIcon = Part<Image>("Info/Signature/Icon");
            for (int stat = 0; stat < 3; stat++)
            {
                _paws[stat] = new Image[MaxPaws];
                for (int p = 0; p < MaxPaws; p++)
                {
                    _paws[stat][p] = Part<Image>("Info/Stat" + stat + "/Paw" + p);
                }
            }

            _locked = Part<RectTransform>("Locked").gameObject;
            _lockedIcon = Part<Image>("Locked/Requirement/Icon");
            _lockedText = Part<TMP_Text>("Locked/Requirement/Text");
            Button("Prev", Previous);
            Button("Next", Next);
            Button("Back", () => Router.Back());
            _go = Button("Go", Choose);
            _goRect = (RectTransform)_go.transform;
            var swipe = Part<SwipeArea>("Swipe");
            if (swipe != null)
            {
                swipe.Swiped += direction =>
                {
                    if (direction < 0)
                    {
                        Next();
                    }
                    else
                    {
                        Previous();
                    }
                };
            }
        }

        protected override void OnShow(object argument)
        {
            _intent = argument is RaceIntent intent ? intent : RaceIntent.QuickRace;
            ComputeStats();
            PetDefinition selected = Ctx.Profile.SelectedPet;
            _index = selected != null && Ctx.Stage != null ? Mathf.Max(0, Ctx.Stage.IndexOf(selected.PetId)) : 0;
            for (int i = 0; Ctx.Stage != null && i < Ctx.Stage.PetCount; i++)
            {
                PetDefinition pet = Ctx.Stage.PetAt(i);
                Ctx.Stage.SetLocked(pet.PetId, !Ctx.Profile.IsPetUnlocked(pet));
            }

            Refresh();
        }

        protected override void OnResume()
        {
            Refresh();
        }

        protected override void OnHide()
        {
            if (Ctx.Stage == null)
            {
                return;
            }

            for (int i = 0; i < Ctx.Stage.PetCount; i++)
            {
                Ctx.Stage.SetLocked(Ctx.Stage.PetAt(i).PetId, false);
            }
        }

        public void Next()
        {
            Browse(1);
        }

        public void Previous()
        {
            Browse(-1);
        }

        /// <summary>Shows the pet at <paramref name="index"/> (for tests and the carousel).</summary>
        public void Browse(int step)
        {
            int count = Ctx.Stage != null ? Ctx.Stage.PetCount : 0;
            if (count == 0)
            {
                return;
            }

            _index = (_index + step + count) % count;
            Refresh();
        }

        public PetDefinition Current => Ctx.Stage != null ? Ctx.Stage.PetAt(_index) : null;

        /// <summary>Chooses the pet on show and moves on (Grand Prix / Quick Race / Endless).</summary>
        public void Choose()
        {
            PetDefinition pet = Current;
            if (pet == null)
            {
                return;
            }

            if (!Ctx.Profile.IsPetUnlocked(pet))
            {
                _shake.Start(0.4f);
                EdgePals.Audio.SoundCues.Raise(EdgePals.Audio.SoundCue.Error);
                return;
            }

            Ctx.Profile.SelectPet(pet.PetId);
            Ctx.Stage.Cheer(pet.PetId);
            EdgePals.Audio.SoundCues.Voice(pet.PetId);
            switch (_intent)
            {
                case RaceIntent.GrandPrix:
                    Router.Push("racesetup", RaceSetupScreen.Kind.Cups);
                    break;
                case RaceIntent.QuickRace:
                    Router.Push("racesetup", RaceSetupScreen.Kind.Tracks);
                    break;
                default:
                    if (Ctx.Catalog != null && Ctx.Catalog.EndlessTrack != null)
                    {
                        Ctx.Sessions.StartEndless(Ctx.Catalog.EndlessTrack, pet.PetId);
                    }

                    break;
            }
        }

        private void Refresh()
        {
            PetDefinition pet = Current;
            if (pet == null)
            {
                return;
            }

            Ctx.Stage.ShowCarousel(_index);
            _name.text = T(pet.NameKey);
            bool unlocked = Ctx.Profile.IsPetUnlocked(pet);
            _info.SetActive(unlocked);
            _locked.SetActive(!unlocked);
            _go.Interactable = unlocked;
            SetLabel(_go, T(_intent == RaceIntent.Endless ? "menu.go" : "menu.next"));

            if (unlocked)
            {
                int[] paws = _statPaws.TryGetValue(pet.PetId, out int[] p) ? p : new[] { 3, 3, 3 };
                for (int stat = 0; stat < 3; stat++)
                {
                    for (int i = 0; i < MaxPaws; i++)
                    {
                        // Filled paws are solid, the rest a faint outline-like ghost: the count is what matters.
                        _paws[stat][i].color = i < paws[stat] ? Color.white : new Color(1f, 1f, 1f, 0.25f);
                    }
                }

                SignatureMoveDefinition move = FindSignature(pet.SignatureMoveId);
                _signatureIcon.sprite = move != null && move.Icon != null ? move.Icon : Ctx.Theme.star;
                _signatureText.text = T(pet.SignatureDescriptionKey);
            }
            else if (Ctx.Profile.RuleFor(pet) != null)
            {
                // P12: how to unlock, from the data rule (icon + short words + progress).
                EdgePals.Progression.UnlockRule rule = Ctx.Profile.RuleFor(pet);
                _lockedIcon.sprite = UnlockHints.Icon(rule, Ctx);
                _lockedText.text = UnlockHints.Text(rule, Ctx);
            }
            else
            {
                _lockedIcon.sprite = pet.UnlockRule == PetUnlockRule.CollectStars ? Ctx.Theme.star
                    : pet.UnlockRule == PetUnlockRule.WinCupTrophies ? Ctx.Menu.trophy
                    : Ctx.Theme.finishFlag;
                string key = pet.UnlockRule == PetUnlockRule.CollectStars ? "menu.unlock.stars"
                    : pet.UnlockRule == PetUnlockRule.WinCupTrophies ? "menu.unlock.trophies"
                    : "menu.unlock.races";
                _lockedText.SetText(T(key), Mathf.Min(Ctx.Profile.UnlockProgress(pet), pet.UnlockAmount), pet.UnlockAmount);
            }
        }

        /// <summary>The move's definition, from the power-up catalog on the pet's racing prefab.</summary>
        private SignatureMoveDefinition FindSignature(string moveId)
        {
            PetDefinition pet = Current;
            GameObject prefab = pet != null ? pet.PlayerPrefab : null;
            var powers = prefab != null ? prefab.GetComponent<PowerUpController>() : null;
            return powers != null && powers.Catalog != null ? powers.Catalog.FindSignature(moveId) : null;
        }

        /// <summary>
        /// Paws from the real handling numbers, relative to the other pets (2 to 5 paws), so the
        /// bars always show a difference without pretending one pet is bad.
        /// </summary>
        private void ComputeStats()
        {
            _statPaws.Clear();
            if (Ctx.Pets == null)
            {
                return;
            }

            IReadOnlyList<PetDefinition> pets = Ctx.Pets.Pets;
            var raw = new float[pets.Count, 3];
            for (int i = 0; i < pets.Count; i++)
            {
                PetStats s = pets[i].Stats;
                raw[i, 0] = s.speedMultiplier * 10f + s.acceleration;
                raw[i, 1] = 1f / Mathf.Max(0.1f, s.laneChangeDuration) + 1f / Mathf.Max(0.1f, s.stumbleRecovery);
                raw[i, 2] = s.jumpHeight + s.inputBuffer * 0.5f;
            }

            for (int i = 0; i < pets.Count; i++)
            {
                var paws = new int[3];
                for (int stat = 0; stat < 3; stat++)
                {
                    float min = float.MaxValue;
                    float max = float.MinValue;
                    for (int j = 0; j < pets.Count; j++)
                    {
                        min = Mathf.Min(min, raw[j, stat]);
                        max = Mathf.Max(max, raw[j, stat]);
                    }

                    float t = max - min > 0.0001f ? (raw[i, stat] - min) / (max - min) : 0.5f;
                    paws[stat] = 2 + Mathf.RoundToInt(t * 3f);
                }

                _statPaws[pets[i].PetId] = paws;
            }
        }

        protected override void Update()
        {
            base.Update();
            if (_shake.Running)
            {
                _shake.Tick(Time.unscaledDeltaTime);
                _goRect.localRotation = Quaternion.Euler(0f, 0f, UiTween.Shake(_shake.Progress, 8f));
            }
        }
    }
}
