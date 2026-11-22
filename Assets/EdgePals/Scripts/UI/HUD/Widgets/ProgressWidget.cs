using System.Collections.Generic;
using EdgePals.Gameplay;
using EdgePals.Race;
using EdgePals.Worlds;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// The track as a bar: a world icon where each world begins, a flag at each checkpoint, a
    /// chequered flag at the finish, and a little head for every pet - the player's bigger,
    /// with a gold ring, and always drawn on top. In Endless (no finish line) the bar is
    /// replaced by the distance run.
    /// Markers are built once at bind; per frame only the heads move, and only when they
    /// have moved at least half a pixel.
    /// </summary>
    public sealed class ProgressWidget : HudWidget
    {
        [Tooltip("The bar the markers sit on; its width is the whole race.")]
        [SerializeField]
        private RectTransform bar;

        [Tooltip("Fill showing the player's progress (Image type Filled, Horizontal).")]
        [SerializeField]
        private Image fill;

        [Tooltip("Inactive template for world icons and flags (an Image).")]
        [SerializeField]
        private Image markerTemplate;

        [Tooltip("Inactive template for a racer head: an Image (plate) with a child Image (head).")]
        [SerializeField]
        private Image headTemplate;

        [Tooltip("Parent for the head clones (on the dynamic canvas).")]
        [SerializeField]
        private RectTransform headLayer;

        [Tooltip("Group hidden in Endless.")]
        [SerializeField]
        private GameObject barGroup;

        [Tooltip("Distance text shown in Endless instead of the bar.")]
        [SerializeField]
        private TMP_Text endlessDistance;

        [Tooltip("The player's head is this much bigger than the rivals'.")]
        [SerializeField]
        [Range(1f, 2f)]
        private float playerHeadScale = 1.4f;

        private readonly List<RectTransform> _heads = new List<RectTransform>(4);
        private readonly List<RaceParticipant> _racers = new List<RaceParticipant>(4);
        private readonly List<GameObject> _markers = new List<GameObject>(16);
        private float[] _shownX = new float[4];
        private float _finish;
        private float _shownFill = -1f;
        private int _shownMetres = -1;
        private string _metresFormat;

        public void EditorSetup(RectTransform barRect, Image fillImage, Image marker, Image head, RectTransform heads,
            GameObject barRoot, TMP_Text distance)
        {
            bar = barRect;
            fill = fillImage;
            markerTemplate = marker;
            headTemplate = head;
            headLayer = heads;
            barGroup = barRoot;
            endlessDistance = distance;
        }

        protected override void OnBind()
        {
            bool endless = Ctx.Manager.IsEndless;
            barGroup.SetActive(!endless);
            bar.gameObject.SetActive(!endless);
            endlessDistance.gameObject.SetActive(endless);
            _metresFormat = Ctx.Text("hud.metres");
            _finish = Mathf.Max(1f, Ctx.Manager.FinishDistance);
            if (!endless)
            {
                BuildMarkers();
                BuildHeads();
            }
        }

        protected override void OnUnbind()
        {
            for (int i = 0; i < _markers.Count; i++)
            {
                if (_markers[i] != null)
                {
                    Destroy(_markers[i]);
                }
            }

            _markers.Clear();
            for (int i = 0; i < _heads.Count; i++)
            {
                if (_heads[i] != null)
                {
                    Destroy(_heads[i].gameObject);
                }
            }

            _heads.Clear();
            _racers.Clear();
        }

        private void BuildMarkers()
        {
            TrackPlan plan = Ctx.Director != null ? Ctx.Director.Plan : null;
            if (plan == null)
            {
                return;
            }

            // The first world at the start, then each new world where its gateway is.
            if (plan.LegWorlds.Count > 0 && plan.LegWorlds[0] != null)
            {
                AddMarker(plan.LegWorlds[0].Icon, 0f, 64f);
            }

            IReadOnlyList<WorldTransition> transitions = plan.WorldTransitions;
            for (int i = 0; i < transitions.Count; i++)
            {
                WorldTheme to = transitions[i].To;
                AddMarker(to != null ? to.Icon : null, transitions[i].MidDistance, 64f);
            }

            for (int i = 0; i < plan.CheckpointDistances.Count; i++)
            {
                AddMarker(Ctx.Theme.flag, plan.CheckpointDistances[i], 44f);
            }

            AddMarker(Ctx.Theme.finishFlag, _finish, 56f);
        }

        private void AddMarker(Sprite sprite, float distance, float size)
        {
            if (sprite == null)
            {
                return;
            }

            Image marker = Instantiate(markerTemplate, markerTemplate.transform.parent);
            marker.gameObject.SetActive(true);
            marker.sprite = sprite;
            RectTransform rect = marker.rectTransform;
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = new Vector2(XFor(distance), rect.anchoredPosition.y);
            _markers.Add(marker.gameObject);
        }

        private void BuildHeads()
        {
            IReadOnlyList<RaceParticipant> field = Ctx.Manager.Participants;
            if (_shownX.Length < field.Count)
            {
                _shownX = new float[field.Count];
            }

            RectTransform playerHead = null;
            for (int i = 0; i < field.Count; i++)
            {
                RaceParticipant racer = field[i];
                Image plate = Instantiate(headTemplate, headLayer);
                plate.gameObject.SetActive(true);
                bool isPlayer = racer == Ctx.Player;
                plate.color = isPlayer ? Ctx.Theme.coinColor : Color.white;
                Image head = plate.transform.GetChild(0).GetComponent<Image>();
                head.sprite = Ctx.HeadFor(racer);
                RectTransform rect = plate.rectTransform;
                if (isPlayer)
                {
                    rect.localScale = new Vector3(playerHeadScale, playerHeadScale, 1f);
                    playerHead = rect;
                }

                _heads.Add(rect);
                _racers.Add(racer);
                _shownX[i] = float.NaN;
            }

            // The player's head is never hidden behind a rival's.
            if (playerHead != null)
            {
                playerHead.SetAsLastSibling();
            }
        }

        private float XFor(float distance)
        {
            return Mathf.Clamp01(distance / _finish) * bar.rect.width;
        }

        private void Update()
        {
            if (!Bound)
            {
                return;
            }

            if (Ctx.Manager.IsEndless)
            {
                int metres = Mathf.FloorToInt(Ctx.Player.DistanceTravelled);
                if (metres != _shownMetres)
                {
                    _shownMetres = metres;
                    endlessDistance.SetText(_metresFormat, metres);
                }

                return;
            }

            for (int i = 0; i < _heads.Count; i++)
            {
                float x = XFor(_racers[i].DistanceTravelled);
                if (float.IsNaN(_shownX[i]) || Mathf.Abs(x - _shownX[i]) >= 0.5f)
                {
                    _shownX[i] = x;
                    Vector2 p = _heads[i].anchoredPosition;
                    _heads[i].anchoredPosition = new Vector2(x, p.y);
                }
            }

            float progress = Ctx.Player.Progress;
            if (fill != null && Mathf.Abs(progress - _shownFill) >= 0.002f)
            {
                _shownFill = progress;
                fill.fillAmount = progress;
            }
        }
    }
}
