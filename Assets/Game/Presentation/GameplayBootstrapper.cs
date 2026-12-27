using System;
using System.Collections.Generic;
using GarageSort.Application;
using GarageSort.Data;
using GarageSort.Domain;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GarageSort.Presentation
{
    /// <summary>Loads authored levels and routes garage taps to the Domain batch-release command.</summary>
    public sealed class GameplayBootstrapper : MonoBehaviour
    {
        [SerializeField] private LevelDefinition[] _levels = Array.Empty<LevelDefinition>();
        [SerializeField] private int _startingLevelIndex;

        private readonly Dictionary<int, Vector2> _nodePositions = new Dictionary<int, Vector2>();
        private readonly Dictionary<int, RoadSegmentView> _roadSegmentViews = new Dictionary<int, RoadSegmentView>();
        private readonly Dictionary<int, GarageView> _garageViews = new Dictionary<int, GarageView>();
        private readonly Dictionary<Collider2D, GarageView> _garagesByCollider = new Dictionary<Collider2D, GarageView>();
        private readonly Dictionary<int, CarView> _carViews = new Dictionary<int, CarView>();
        private readonly Dictionary<int, TrafficGateView> _gateViews = new Dictionary<int, TrafficGateView>();

        private Camera _camera;
        private GameObject _boardRoot;
        private RoadNetworkView _roadSurface;
        [SerializeField] private GarageSortVisualTheme _theme;
        private VisualArt _art;
        private bool _ownsTheme;
        private float _aspect;
        private Rect _safeArea;
        private RectTransform _hudSafeRoot;
        public GarageSortVisualTheme Theme => _theme;
        [SerializeField, Min(0.01f)] private float _tickDuration = 0.12f;
        [SerializeField, Min(1)] private int _maxTicksPerFrame = 8;
        private GameplaySession _session;
        private TrafficVisualMapper _visualMapper;
        private Dictionary<int, TrafficPose> _previousPoses, _currentPoses;
        private float _accumulator;
        private bool _paused;
        private GameObject _resultOverlay;
        private GameOutcome _displayedOutcome;

        public GameplaySession Session => _session;
        public bool IsPaused => _paused;
        public bool IsCompletionDisplayed { get; private set; }
        public CarView GetCarView(int id) => _carViews.TryGetValue(id, out var view) ? view : null;
        public void SetPaused(bool paused)
        {
            _paused = paused;
            _accumulator = 0f;
            _previousPoses = _currentPoses;
            RenderTraffic(1f);
        }
        private LevelDefinition _currentLevel;
        private Text _statusText;
        private int _currentLevelIndex;
        private string _feedback;
        private float _feedbackExpiresAt;

        public LevelDefinition CurrentLevel => _currentLevel;
        public string StatusMessage => _statusText == null ? string.Empty : _statusText.text;

        /// <summary>Loads one of the scene's authored level definitions.</summary>
        public bool SelectLevel(int levelIndex)
        {
            if (_levels == null || levelIndex < 0 || levelIndex >= _levels.Length) return false;
            LoadLevel(levelIndex);
            return _session != null;
        }

        /// <summary>Routes a garage selection through the same handler used by pointer input.</summary>
        public void SelectGarage(int garageId) => HandleGarageClick(garageId);

        /// <summary>Restarts the current level through the Domain board.</summary>
        public void RestartCurrentLevel() => RestartLevel();

        private void Awake()
        {
            _camera = Camera.main;
            if (_camera == null)
            {
                var cameraObject = new GameObject("Gameplay Camera");
                cameraObject.tag = "MainCamera";
                _camera = cameraObject.AddComponent<Camera>();
            }

            _camera.orthographic = true;
            _ownsTheme = !_theme;
            if (_ownsTheme) _theme = ScriptableObject.CreateInstance<GarageSortVisualTheme>();
            _camera.backgroundColor = _theme.Background;
            _art = new VisualArt(_theme);
            BuildHud();

            if (_levels == null || _levels.Length == 0)
            {
                SetFeedback("Assign at least one LevelDefinition to the gameplay scene.", 60f);
                return;
            }

            LoadLevel(Mathf.Clamp(_startingLevelIndex, 0, _levels.Length - 1));
        }


        private void OnDestroy()
        {
            _art?.Dispose();
            if (_ownsTheme) Destroy(_theme);
        }

        private void Update()
        {
            if (_safeArea != Screen.safeArea) ApplySafeArea();
            if (_boardRoot && !Mathf.Approximately(_aspect, _camera.aspect)) FitCameraToBoard();
            if (!string.IsNullOrEmpty(_feedback) && Time.unscaledTime >= _feedbackExpiresAt)
            {
                _feedback = null;
                UpdateHud();
            }

            if (_session == null) return;
            if (_session.Outcome != _displayedOutcome)
            {
                RefreshBoard();
                RenderTraffic(1f);
            }
            if (TryGetPointerPress(out var screenPosition, out var pointerId))
                HandleWorldPress(screenPosition, EventSystem.current != null &&
                    EventSystem.current.IsPointerOverGameObject(pointerId));

            if (!_paused && _session.Outcome == GameOutcome.Playing)
            {
                float duration = Mathf.Max(0.01f, _tickDuration);
                int budget = Mathf.Max(1, _maxTicksPerFrame);
                // Bound work and discard excess wall time after a long stall. Logical ticks are never skipped.
                _accumulator = Mathf.Min(_accumulator + Time.unscaledDeltaTime, duration * budget);
                int ticks = 0;
                while (_session.Outcome == GameOutcome.Playing && _accumulator >= duration && ticks++ < budget)
                {
                    _previousPoses = _currentPoses;
                    var result = _session.AdvanceTicks(1);
                    if (!result.IsSuccess)
                    {
                        _paused = true;
                        SetFeedback("Traffic error: " + result.Error.Message, 60f);
                        Debug.LogError(result.Error.Message, this);
                        break;
                    }
                    _accumulator -= duration;
                    RefreshBoard();
                }
                RenderTraffic(_accumulator / duration);
            }
        }

        /// <summary>Shared pointer hit path. UI and road hits never issue a gameplay command.</summary>
        public void HandleWorldPress(Vector2 screenPosition, bool overUi)
        {
            if (_session == null || _paused || _session.Outcome != GameOutcome.Playing || overUi || _camera == null) return;
            var world = _camera.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y,
                Mathf.Abs(_camera.transform.position.z)));
            var hits = Physics2D.OverlapPointAll(world);
            foreach (var hit in hits)
                if (_garagesByCollider.TryGetValue(hit, out var garage))
                {
                    HandleGarageClick(garage.GarageId);
                    return;
                }
        }

        private void LoadLevel(int levelIndex)
        {
            ClearResultOverlay();
            DestroyBoardObjects();
            _session = null;
            _visualMapper = null;
            _previousPoses = _currentPoses = null;
            _accumulator = 0f;
            _paused = false;
            _currentLevelIndex = levelIndex;
            _currentLevel = _levels[levelIndex];
            _feedback = null;

            if (_currentLevel == null)
            {
                SetFeedback("The selected level asset is missing.", 60f);
                UpdateHud();
                return;
            }

            var boardResult = GameplaySession.Create(_currentLevel);
            if (!boardResult.IsSuccess)
            {
                SetFeedback("Level data error: " + boardResult.Error.Message, 60f);
                UpdateHud();
                return;
            }

            _session = boardResult.Value;
            _nodePositions.Clear();
            var aspect = _camera.aspect > 0.01f ? _camera.aspect : 1.6f;
            var layout = GraphLayout.Create(_currentLevel, aspect, _theme.ShortBoardHeight);
            foreach (var pair in layout) _nodePositions.Add(pair.Key, pair.Value);

            _boardRoot = new GameObject("Garage Sort Board");
            _boardRoot.transform.SetParent(transform, false);

            _roadSurface = _boardRoot.AddComponent<RoadNetworkView>();
            BuildRoadGraph();
            BuildGarages();
            _roadSurface.Build(_art);
            BuildTrafficGates();
            FitCameraToBoard();
            _visualMapper = new TrafficVisualMapper(_currentLevel, _garageViews, _roadSegmentViews);
            RefreshBoard();
            _previousPoses = _currentPoses;
            RenderTraffic(1f);
        }

        private void BuildRoadGraph()
        {
            for (var i = 0; i < _currentLevel.RoadSegments.Count; i++)
            {
                var data = _currentLevel.RoadSegments[i];
                var segmentObject = new GameObject("Road segment " + data.Id);
                segmentObject.transform.SetParent(_boardRoot.transform, false);
                var view = segmentObject.AddComponent<RoadSegmentView>();
                _roadSurface.Add(_nodePositions[data.FromNodeId], _nodePositions[data.ToNodeId]);
                view.Initialize(data.Id, _nodePositions[data.FromNodeId], _nodePositions[data.ToNodeId],
                    data.IsBlocked, _art);
                _roadSegmentViews.Add(data.Id, view);
            }

            for (var i = 0; i < _currentLevel.RoadNodes.Count; i++)
            {
                var node = _currentLevel.RoadNodes[i];
                var nodeObject = new GameObject("Road node " + node.Id);
                nodeObject.transform.SetParent(_boardRoot.transform, false);
                nodeObject.transform.position = _nodePositions[node.Id];
            }
        }

        private void BuildGarages()
        {
            var connectionById = new Dictionary<int, LevelGarageConnectionData>();
            for (var i = 0; i < _currentLevel.GarageConnections.Count; i++)
                connectionById.Add(_currentLevel.GarageConnections[i].GarageId, _currentLevel.GarageConnections[i]);

            for (var i = 0; i < _currentLevel.Garages.Count; i++)
            {
                var garageData = _currentLevel.Garages[i];
                var connection = connectionById[garageData.GarageId];
                var anchor = AverageConnectionNodes(connection);
                var outward = anchor.x < 0 ? Vector2.left : Vector2.right;
                var garagePosition = anchor + outward * (GarageView.Length / 2 + 1.35f);
                var exitDirection = (anchor - garagePosition).normalized;
                var garageObject = new GameObject("Garage " + garageData.GarageId);
                garageObject.transform.SetParent(_boardRoot.transform, false);
                var garageView = garageObject.AddComponent<GarageView>();
                garageView.Initialize(garageData.GarageId, garageData.Capacity, garagePosition, exitDirection, _art);
                _garageViews.Add(garageData.GarageId, garageView);
                _garagesByCollider.Add(garageView.HitTarget, garageView);

                CreateGarageConnectionLines(garageView, connection);
            }
        }

        private Vector2 AverageConnectionNodes(LevelGarageConnectionData connection)
        {
            var total = Vector2.zero;
            var count = 0;
            for (var i = 0; i < connection.ExitNodeIds.Count; i++)
            {
                total += _nodePositions[connection.ExitNodeIds[i]];
                count++;
            }
            for (var i = 0; i < connection.EntryNodeIds.Count; i++)
            {
                total += _nodePositions[connection.EntryNodeIds[i]];
                count++;
            }
            return count == 0 ? Vector2.zero : total / count;
        }

        private void CreateGarageConnectionLines(GarageView garageView, LevelGarageConnectionData connection)
        {
            var drawn = new HashSet<int>();
            for (var i = 0; i < connection.ExitNodeIds.Count; i++)
            {
                var nodeId = connection.ExitNodeIds[i];
                if (drawn.Add(nodeId)) CreateGarageConnectionLine(garageView, nodeId);
            }
            for (var i = 0; i < connection.EntryNodeIds.Count; i++)
            {
                var nodeId = connection.EntryNodeIds[i];
                if (drawn.Add(nodeId)) CreateGarageConnectionLine(garageView, nodeId);
            }
        }

        private void CreateGarageConnectionLine(GarageView garageView, int nodeId)
        {
            var start = garageView.ConnectionPoint(_nodePositions[nodeId]);
            var end = _nodePositions[nodeId];
            var lineObject = new GameObject("Garage " + garageView.GarageId + " road connection");
            lineObject.transform.SetParent(_boardRoot.transform, false);
            _roadSurface.Add(start, end);
        }

        private void BuildTrafficGates()
        {
            var segmentsById = new Dictionary<int, LevelRoadSegmentData>();
            for (var i = 0; i < _currentLevel.RoadSegments.Count; i++)
                segmentsById.Add(_currentLevel.RoadSegments[i].Id, _currentLevel.RoadSegments[i]);

            for (var i = 0; i < _currentLevel.TrafficGates.Count; i++)
            {
                var gate = _currentLevel.TrafficGates[i];
                var segment = segmentsById[gate.SegmentId];
                var gateObject = new GameObject("Traffic Gate " + gate.GateId);
                gateObject.transform.SetParent(_boardRoot.transform, false);
                var view = gateObject.AddComponent<TrafficGateView>();
                view.Initialize(gate.GateId, _nodePositions[segment.FromNodeId],
                    _nodePositions[segment.ToNodeId], gate.UnlockGarageId, _art);
                _gateViews.Add(gate.GateId, view);
            }
        }

        private void HandleGarageClick(int garageId)
        {
            if (_session == null || _paused || _session.Outcome != GameOutcome.Playing) return;
            var result = _session.TapGarage(garageId);
            if (!result.IsSuccess) return;
            _previousPoses = _currentPoses;
            RefreshBoard();
            RenderTraffic(0f);
            SetFeedback("Released " + result.Value.Cars.Count + " car(s) from Garage " + garageId + ".");
        }

        private void RestartLevel()
        {
            if (_session == null) return;
            ClearResultOverlay();
            _session.Restart();
            _accumulator = 0f;
            _paused = false;
            _previousPoses = _currentPoses = null;
            RefreshBoard();
            _previousPoses = _currentPoses;
            RenderTraffic(1f);
            SetFeedback("Level restarted from its authored initial state.");
        }

        private void ChangeLevel(int direction)
        {
            if (_levels == null || _levels.Length == 0) return;
            var next = (_currentLevelIndex + direction + _levels.Length) % _levels.Length;
            SelectLevel(next);
        }

        internal void RefreshBoard()
        {
            if (_session == null || _boardRoot == null || _visualMapper == null) return;
            var garages = _session.GetGarages();
            var traffic = _session.GetTrafficCars();
            var liveCarIds = new HashSet<int>();
            foreach (var snapshot in garages)
            {
                _garageViews[snapshot.GarageId].Refresh(snapshot, GetCarView, false);
                foreach (var car in snapshot.Cars) { liveCarIds.Add(car.Id); GetCarView(car); }
            }
            foreach (var car in traffic)
            {
                liveCarIds.Add(car.Release.Car.Id);
                GetCarView(car.Release.Car);
            }
            RemoveStaleCarViews(liveCarIds);
            _currentPoses = _visualMapper.Capture(garages, traffic);
            foreach (var gate in _currentLevel.TrafficGates)
            {
                var state = _session.IsTrafficGateOpen(gate.GateId);
                if (state.IsSuccess) _gateViews[gate.GateId].SetOpen(state.Value);
            }
            UpdateHud();
        }

        internal void RenderTraffic(float alpha)
        {
            if (_currentPoses == null || _visualMapper == null) return;
            alpha = Mathf.Clamp01(alpha);
            foreach (var pair in _currentPoses)
            {
                var to = pair.Value;
                var from = _previousPoses != null && _previousPoses.TryGetValue(pair.Key, out var old) ? old : to;
                var view = _carViews[pair.Key];
                var parent = to.Parent != null ? to.Parent.transform : _boardRoot.transform;
                if (view.transform.parent != parent) view.transform.SetParent(parent, true);
                Vector2 position = _visualMapper.Interpolate(from, to, alpha);
                Vector2 direction = Vector2.Lerp(from.Direction, to.Direction, alpha);
                if (direction.sqrMagnitude < 0.001f) direction = to.Direction;
                view.transform.position = new Vector3(position.x, position.y, 0);
                view.transform.up = direction;
                view.SetMoving(to.Parent == null, to.Scale);
            }
        }

        public bool GoalsSatisfied()
        {
            // Level validation checks quotas against the initial inventory. Cars retain
            // their colors and ownership, so a fully completed board satisfies them.
            return _session != null && _session.Outcome == GameOutcome.Won;
        }

        public bool NextCompletedLevel() => _session != null && _session.Outcome == GameOutcome.Won &&
            _currentLevelIndex + 1 < _levels.Length && SelectLevel(_currentLevelIndex + 1);

        private void ClearResultOverlay()
        {
            if (_resultOverlay != null)
            {
                _resultOverlay.SetActive(false);
                Destroy(_resultOverlay);
            }
            _resultOverlay = null;
            _displayedOutcome = GameOutcome.Playing;
        }

        private void ShowResult(GameOutcome outcome)
        {
            if (outcome == _displayedOutcome) return;
            ClearResultOverlay();
            if (outcome == GameOutcome.Playing || !_hudSafeRoot) return;
            _displayedOutcome = outcome;
            var shade = CreatePanel(_hudSafeRoot, "Level result", new Color(0.08f, 0.12f, 0.19f, 0.82f));
            _resultOverlay = shade.gameObject;
            SetAnchors(shade, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            shade.offsetMin = shade.offsetMax = Vector2.zero;
            var card = CreatePanel(shade, "Result card", _theme.Panel);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(720, 490);
            card.anchoredPosition = Vector2.zero;
            var title = CreateText(card, "Result title", 46, FontStyle.Bold, TextAnchor.MiddleCenter);
            title.rectTransform.anchorMin = new Vector2(0.04f, 0.53f);
            title.rectTransform.anchorMax = new Vector2(0.96f, 0.94f);
            title.rectTransform.offsetMin = title.rectTransform.offsetMax = Vector2.zero;
            bool final = outcome == GameOutcome.Won && _currentLevelIndex == _levels.Length - 1;
            title.color = _theme.PrimaryText;
            title.text = outcome == GameOutcome.Lost ? "Level stuck\nNo moves remain" :
                final ? "All levels complete!" : "Level complete!";
            CreateButton(card, "Restart result", "RESTART", new Vector2(-165, -340), new Vector2(290, 72), RestartLevel);
            CreateButton(card, "Continue result", outcome == GameOutcome.Won && !final ? "NEXT LEVEL" : "LEVEL SELECT",
                new Vector2(165, -340), new Vector2(290, 72), () =>
                {
                    if (outcome == GameOutcome.Won && !final) NextCompletedLevel();
                    else ShowLevelSelection();
                });
        }

        private void ShowLevelSelection()
        {
            ClearResultOverlay();
            var shade = CreatePanel(_hudSafeRoot, "Level selection", new Color(0.08f, 0.12f, 0.19f, 0.9f));
            _resultOverlay = shade.gameObject;
            _displayedOutcome = _session.Outcome;
            SetAnchors(shade, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            shade.offsetMin = shade.offsetMax = Vector2.zero;
            for (int i = 0; i < _levels.Length; i++)
            {
                int index = i;
                CreateButton(shade, "Select level " + (i + 1), "LEVEL " + (i + 1),
                    new Vector2(0, -260 - i * 88), new Vector2(300, 72), () => SelectLevel(index));
            }
        }

        private CarView GetCarView(Car car)
        {
            if (_carViews.TryGetValue(car.Id, out var existing)) return existing;
            var carObject = new GameObject("Car " + car.Id);
            carObject.transform.SetParent(_boardRoot.transform, false);
            var view = carObject.AddComponent<CarView>();
            view.Initialize(car, _art);
            _carViews.Add(car.Id, view);
            return view;
        }

        private void RemoveStaleCarViews(HashSet<int> liveCarIds)
        {
            var stale = new List<int>();
            foreach (var pair in _carViews)
                if (!liveCarIds.Contains(pair.Key)) stale.Add(pair.Key);

            for (var i = 0; i < stale.Count; i++)
            {
                var view = _carViews[stale[i]];
                _carViews.Remove(stale[i]);
                if (view != null)
                {
                    view.gameObject.SetActive(false);
                    Destroy(view.gameObject);
                }
            }
        }

        private void UpdateHud()
        {
            if (_statusText == null) return;
            _statusText.color = _theme.PrimaryText;
            var title = _currentLevel == null
                ? "GARAGE SORT"
                : "LEVEL " + (_currentLevelIndex + 1) + "  •  " + _currentLevel.DisplayName;
            if (_session == null)
            {
                _statusText.text = title + "\n" + (_feedback ?? "Select a level to begin.");
                return;
            }

            IsCompletionDisplayed = GoalsSatisfied();
            ShowResult(_session.Outcome);
            string status;
            if (IsCompletionDisplayed)
            {
                status = "LEVEL COMPLETE — every car is in a completed garage.";
            }
            else if (Time.unscaledTime < _feedbackExpiresAt && !string.IsNullOrEmpty(_feedback))
            {
                status = _feedback;
            }
            else
            {
                _statusText.color = _theme.SecondaryText;
                status = "Tap a garage to release its exit-side color batch.";
            }

            _statusText.text = title + "\n" + status;
        }

        private void SetFeedback(string message, float duration = 3.2f)
        {
            _feedback = message;
            _feedbackExpiresAt = Time.unscaledTime + duration;
            UpdateHud();
        }

        private void BuildHud()
        {
            var canvasObject = new GameObject("Gameplay HUD", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            if (EventSystem.current == null)
            {
                var eventSystemObject = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                eventSystemObject.transform.SetParent(canvasObject.transform, false);
            }

            _hudSafeRoot = new GameObject("Safe area", typeof(RectTransform)).GetComponent<RectTransform>();
            _hudSafeRoot.SetParent(canvasObject.transform, false);
            ApplySafeArea();
            var topPanel = CreatePanel(_hudSafeRoot, "Top controls", _theme.Panel);
            SetAnchors(topPanel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            topPanel.sizeDelta = new Vector2(0f, 164f);
            topPanel.anchoredPosition = Vector2.zero;

            CreateButton(topPanel, "Previous level", "PREVIOUS", new Vector2(-196f, -118f),
                new Vector2(168f, 58f), () => ChangeLevel(-1));
            CreateButton(topPanel, "Next level", "NEXT", new Vector2(0f, -118f),
                new Vector2(150f, 58f), () => ChangeLevel(1));
            CreateButton(topPanel, "Restart level", "RESTART", new Vector2(196f, -118f),
                new Vector2(168f, 58f), RestartLevel);

            var bottomPanel = CreatePanel(_hudSafeRoot, "Status panel", _theme.Panel);
            SetAnchors(bottomPanel, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            bottomPanel.sizeDelta = new Vector2(0f, 220f);
            bottomPanel.anchoredPosition = Vector2.zero;

            _statusText = CreateText(bottomPanel, "Gameplay status", 30, FontStyle.Bold, TextAnchor.MiddleCenter);
            SetAnchors(_statusText.rectTransform, new Vector2(0.03f, 0.05f), new Vector2(0.97f, 0.98f),
                new Vector2(0.5f, 0.5f));
            _statusText.rectTransform.offsetMin = new Vector2(24f, 8f);
            _statusText.rectTransform.offsetMax = new Vector2(-24f, -8f);
            _statusText.color = _theme.PrimaryText;
            _statusText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _statusText.verticalOverflow = VerticalWrapMode.Truncate;
        }

        private void ApplySafeArea()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;
            _safeArea = Screen.safeArea;
            var normalized = new Rect(_safeArea.x / Screen.width, _safeArea.y / Screen.height,
                _safeArea.width / Screen.width, _safeArea.height / Screen.height);
            _camera.rect = normalized;
            if (_hudSafeRoot)
            {
                _hudSafeRoot.anchorMin = normalized.min;
                _hudSafeRoot.anchorMax = normalized.max;
                _hudSafeRoot.offsetMin = _hudSafeRoot.offsetMax = Vector2.zero;
            }
            if (_boardRoot) FitCameraToBoard();
        }

        private static RectTransform CreatePanel(Transform parent, string objectName, Color color)
        {
            var panelObject = new GameObject(objectName, typeof(RectTransform), typeof(Image));
            panelObject.transform.SetParent(parent, false);
            panelObject.GetComponent<Image>().color = color;
            return panelObject.GetComponent<RectTransform>();
        }

        private static Text CreateText(Transform parent, string objectName, int size,
            FontStyle style, TextAnchor anchor)
        {
            var textObject = new GameObject(objectName, typeof(RectTransform), typeof(Text));
            textObject.transform.SetParent(parent, false);
            var text = textObject.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.fontStyle = style;
            text.alignment = anchor;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        private static void SetAnchors(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
        }

        private void CreateButton(Transform parent, string objectName, string label,
            Vector2 anchoredPosition, Vector2 size, Action action)
        {
            var buttonObject = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(parent, false);
            var rect = buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;

            var image = buttonObject.GetComponent<Image>();
            image.sprite = _art.Round;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 3;
            image.color = _theme.Action;
            var button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => action());

            var text = CreateText(buttonObject.transform, "Button label", 30, FontStyle.Bold, TextAnchor.MiddleCenter);
            SetAnchors(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            text.text = label;
            text.fontSize = 24;
            text.color = Color.white;
        }

        private void FitCameraToBoard()
        {
            if (_camera == null || _nodePositions.Count == 0) return;
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            foreach (var pair in _nodePositions)
            {
                min = Vector2.Min(min, pair.Value);
                max = Vector2.Max(max, pair.Value);
            }
            foreach (var pair in _garageViews)
            {
                var position = (Vector2)pair.Value.transform.position;
                min = Vector2.Min(min, position - new Vector2(GarageView.Length/2, 2f));
                max = Vector2.Max(max, position + new Vector2(GarageView.Length/2, 2f));
            }

            const float margin = 0.55f;
            _aspect = _camera.aspect;
            var center = (min + max) * 0.5f;
            var aspect = Mathf.Max(_camera.aspect, 0.35f);
            var verticalHalf = (max.y - min.y) * 0.5f + margin;
            var horizontalHalf = (max.x - min.x) * 0.5f + margin;
            _camera.orthographicSize = Mathf.Max(verticalHalf / 0.72f, horizontalHalf / aspect);
            _camera.transform.position = new Vector3(center.x, center.y, -10f);
        }

        private void DestroyBoardObjects()
        {
            if (_boardRoot != null)
            {
                _boardRoot.SetActive(false);
                Destroy(_boardRoot);
            }
            _boardRoot = null;
            IsCompletionDisplayed = false;
            _nodePositions.Clear();
            _roadSegmentViews.Clear();
            _garageViews.Clear();
            _garagesByCollider.Clear();
            _carViews.Clear();
            _gateViews.Clear();
        }

        private static bool TryGetPointerPress(out Vector2 screenPosition, out int pointerId)
        {
            if (Input.touchCount > 0)
            {
                for (var i = 0; i < Input.touchCount; i++)
                {
                    var touch = Input.GetTouch(i);
                    if (touch.phase != TouchPhase.Began) continue;
                    screenPosition = touch.position;
                    pointerId = touch.fingerId;
                    return true;
                }
                screenPosition = Vector2.zero;
                pointerId = -1;
                return false;
            }

            if (Input.GetMouseButtonDown(0))
            {
                screenPosition = Input.mousePosition;
                pointerId = -1;
                return true;
            }

            screenPosition = Vector2.zero;
            pointerId = -1;
            return false;
        }
    }
}
