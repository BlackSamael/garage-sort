using System;
using System.Collections;
using System.Collections.Generic;
using GarageSort.Application;
using GarageSort.Data;
using GarageSort.Domain;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GarageSort.Presentation
{
    /// <summary>Loads authored levels and composes their board, input, HUD, and transfer presentation.</summary>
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
        private Transform _transferRoot;
        private Sprite _garageSprite;
        private Sprite _carSprite;
        private Sprite _highlightSprite;
        private Material _lineMaterial;
        private TransferCoordinator _coordinator;
        private LevelDefinition _currentLevel;
        private Text _statusText;
        private int _currentLevelIndex;
        private int? _selectedSourceId;
        private TransferOperationId? _activeOperationId;
        private CarView _activeCarView;
        private Coroutine _transferRoutine;
        private string _feedback;
        private float _feedbackExpiresAt;

        public TransferCoordinator Coordinator => _coordinator;
        public LevelDefinition CurrentLevel => _currentLevel;
        public string StatusMessage => _statusText == null ? string.Empty : _statusText.text;

        /// <summary>Loads one of the scene's authored level definitions.</summary>
        public bool SelectLevel(int levelIndex)
        {
            if (_levels == null || levelIndex < 0 || levelIndex >= _levels.Length) return false;
            LoadLevel(levelIndex);
            return _coordinator != null;
        }

        /// <summary>Routes a garage selection through the same handler used by pointer input.</summary>
        public void SelectGarage(int garageId) => HandleGarageClick(garageId);

        /// <summary>Restarts the current level through TransferCoordinator.</summary>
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
            _camera.backgroundColor = new Color(0.055f, 0.085f, 0.12f);
            CreateRuntimeArt();
            BuildHud();

            if (_levels == null || _levels.Length == 0)
            {
                SetFeedback("Assign at least one LevelDefinition to the gameplay scene.", 60f);
                return;
            }

            LoadLevel(Mathf.Clamp(_startingLevelIndex, 0, _levels.Length - 1));
        }

        private void OnDisable()
        {
            AbortActiveTransfer();
            RefreshBoard();
        }

        private void OnDestroy()
        {
            AbortActiveTransfer();
            DestroyRuntimeArt();
        }

        private void Update()
        {
            if (!string.IsNullOrEmpty(_feedback) && Time.unscaledTime >= _feedbackExpiresAt)
            {
                _feedback = null;
                UpdateHud();
            }

            if (_coordinator == null || _activeOperationId.HasValue) return;
            if (!TryGetPointerPress(out var screenPosition, out var pointerId)) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(pointerId)) return;

            var world = _camera.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y,
                Mathf.Abs(_camera.transform.position.z)));
            var hit = Physics2D.OverlapPoint(world);
            if (hit != null && _garagesByCollider.TryGetValue(hit, out var garage))
            {
                HandleGarageClick(garage.GarageId);
            }
        }

        private void LoadLevel(int levelIndex)
        {
            AbortActiveTransfer();
            DestroyBoardObjects();
            _coordinator = null;
            _selectedSourceId = null;
            _currentLevelIndex = levelIndex;
            _currentLevel = _levels[levelIndex];
            _feedback = null;

            if (_currentLevel == null)
            {
                SetFeedback("The selected level asset is missing.", 60f);
                UpdateHud();
                return;
            }

            var boardResult = _currentLevel.BuildRuntimeBoard();
            if (!boardResult.IsSuccess)
            {
                SetFeedback("Level data error: " + boardResult.Error.Message, 60f);
                UpdateHud();
                return;
            }

            _coordinator = new TransferCoordinator(boardResult.Value);
            _nodePositions.Clear();
            var aspect = _camera.aspect > 0.01f ? _camera.aspect : 1.6f;
            var layout = GraphLayout.Create(_currentLevel, aspect);
            foreach (var pair in layout) _nodePositions.Add(pair.Key, pair.Value);

            _boardRoot = new GameObject("Garage Sort Board");
            _boardRoot.transform.SetParent(transform, false);
            var transferObject = new GameObject("In-transit car");
            transferObject.transform.SetParent(_boardRoot.transform, false);
            _transferRoot = transferObject.transform;

            BuildRoadGraph();
            BuildGarages();
            BuildTrafficGates();
            FitCameraToBoard();
            RefreshBoard();
        }

        private void BuildRoadGraph()
        {
            for (var i = 0; i < _currentLevel.RoadSegments.Count; i++)
            {
                var data = _currentLevel.RoadSegments[i];
                var segmentObject = new GameObject("Road segment " + data.Id);
                segmentObject.transform.SetParent(_boardRoot.transform, false);
                var view = segmentObject.AddComponent<RoadSegmentView>();
                view.Initialize(data.Id, _nodePositions[data.FromNodeId], _nodePositions[data.ToNodeId],
                    data.IsBlocked, _lineMaterial);
                _roadSegmentViews.Add(data.Id, view);
            }

            for (var i = 0; i < _currentLevel.RoadNodes.Count; i++)
            {
                var node = _currentLevel.RoadNodes[i];
                var nodeObject = new GameObject("Road node " + node.Id);
                nodeObject.transform.SetParent(_boardRoot.transform, false);
                nodeObject.transform.position = _nodePositions[node.Id];
                nodeObject.transform.localScale = new Vector3(0.24f, 0.24f, 1f);
                var renderer = nodeObject.AddComponent<SpriteRenderer>();
                renderer.sprite = _highlightSprite;
                renderer.color = new Color(0.9f, 0.93f, 0.97f);
                renderer.sortingOrder = 5;

                var labelObject = new GameObject("Node ID");
                labelObject.transform.SetParent(nodeObject.transform, false);
                labelObject.transform.localPosition = new Vector3(0f, 0.32f, -0.1f);
                var label = labelObject.AddComponent<TextMesh>();
                label.text = node.Id.ToString();
                label.fontSize = 24;
                label.characterSize = 0.075f;
                label.anchor = TextAnchor.MiddleCenter;
                label.alignment = TextAlignment.Center;
                label.color = new Color(0.93f, 0.95f, 0.98f);
                label.GetComponent<MeshRenderer>().sortingOrder = 6;
            }
        }

        private void BuildGarages()
        {
            var connectionById = new Dictionary<int, LevelGarageConnectionData>();
            for (var i = 0; i < _currentLevel.GarageConnections.Count; i++)
                connectionById.Add(_currentLevel.GarageConnections[i].GarageId, _currentLevel.GarageConnections[i]);

            var graphCenter = Vector2.zero;
            for (var i = 0; i < _currentLevel.RoadNodes.Count; i++)
                graphCenter += _nodePositions[_currentLevel.RoadNodes[i].Id];
            graphCenter /= Mathf.Max(1, _currentLevel.RoadNodes.Count);

            for (var i = 0; i < _currentLevel.Garages.Count; i++)
            {
                var garageData = _currentLevel.Garages[i];
                var connection = connectionById[garageData.GarageId];
                var anchor = AverageConnectionNodes(connection);
                var outward = anchor - graphCenter;
                if (outward.sqrMagnitude < 0.001f)
                {
                    var angle = Mathf.PI * 2f * i / _currentLevel.Garages.Count;
                    outward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                }

                outward.Normalize();
                var garagePosition = anchor + outward * 3.45f;
                var exitDirection = (anchor - garagePosition).normalized;
                var garageObject = new GameObject("Garage " + garageData.GarageId);
                garageObject.transform.SetParent(_boardRoot.transform, false);
                var garageView = garageObject.AddComponent<GarageView>();
                garageView.Initialize(garageData.GarageId, garagePosition, exitDirection,
                    _garageSprite, _highlightSprite);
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
            var line = lineObject.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.SetPosition(0, start);
            line.SetPosition(1, end);
            line.startWidth = 0.055f;
            line.endWidth = 0.055f;
            line.startColor = new Color(0.34f, 0.43f, 0.52f);
            line.endColor = new Color(0.34f, 0.43f, 0.52f);
            line.material = _lineMaterial;
            line.sortingOrder = 1;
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
                    _nodePositions[segment.ToNodeId], _lineMaterial);
                _gateViews.Add(gate.GateId, view);
            }
        }

        private void HandleGarageClick(int garageId)
        {
            if (_coordinator == null || _coordinator.Board.HasActiveTransfer) return;
            var selected = _coordinator.Board.GetGarage(garageId);
            if (!selected.IsSuccess) return;

            if (!_selectedSourceId.HasValue)
            {
                if (selected.Value.State == GarageState.Completed || selected.Value.Cars.Count == 0)
                {
                    SetFeedback("Garage " + garageId + " has no available car to send.");
                    UpdateVisualHighlights();
                    return;
                }

                _selectedSourceId = garageId;
                SetFeedback("Source Garage " + garageId + " selected. Tap a highlighted destination.");
                UpdateVisualHighlights();
                return;
            }

            if (_selectedSourceId.Value == garageId)
            {
                _selectedSourceId = null;
                SetFeedback("Source selection cleared.");
                UpdateVisualHighlights();
                return;
            }

            var validation = _coordinator.CanBeginTransfer(_selectedSourceId.Value, garageId);
            if (!validation.IsSuccess)
            {
                SetFeedback(validation.Error.Message);
                UpdateVisualHighlights();
                return;
            }

            var begin = _coordinator.BeginTransfer(_selectedSourceId.Value, garageId);
            if (!begin.IsSuccess)
            {
                SetFeedback(begin.Error.Message);
                UpdateVisualHighlights();
                return;
            }

            StartTransferPresentation(begin.Value);
        }

        private void StartTransferPresentation(TransferSnapshot transfer)
        {
            _selectedSourceId = null;
            _activeOperationId = transfer.OperationId;
            _activeCarView = GetCarView(transfer.Car);
            _activeCarView.transform.SetParent(_transferRoot, true);
            RefreshBoard();
            _transferRoutine = StartCoroutine(AnimateTransfer(transfer));
        }

        private IEnumerator AnimateTransfer(TransferSnapshot transfer)
        {
            var committed = false;
            var operationId = transfer.OperationId;
            try
            {
                if (!_garageViews.TryGetValue(transfer.SourceGarageId, out var sourceView) ||
                    !_garageViews.TryGetValue(transfer.DestinationGarageId, out var destinationView) ||
                    transfer.Route.OrderedNodeIds.Count < 2 ||
                    transfer.Route.OrderedSegmentIds.Count != transfer.Route.OrderedNodeIds.Count - 1)
                {
                    SetFeedback("Transfer presentation could not resolve its authored route.");
                    yield break;
                }

                var firstNodeId = transfer.Route.OrderedNodeIds[0];
                var lastNodeId = transfer.Route.OrderedNodeIds[transfer.Route.OrderedNodeIds.Count - 1];
                var path = new List<Vector2>(3 + transfer.Route.OrderedSegmentIds.Count * 3)
                {
                    sourceView.ConnectionPoint(_nodePositions[firstNodeId]),
                    _nodePositions[firstNodeId]
                };
                for (var i = 0; i < transfer.Route.OrderedSegmentIds.Count; i++)
                {
                    if (!_roadSegmentViews.TryGetValue(transfer.Route.OrderedSegmentIds[i], out var segmentView))
                    {
                        SetFeedback("Transfer presentation could not resolve road segment " +
                            transfer.Route.OrderedSegmentIds[i] + ".");
                        yield break;
                    }

                    path.Add(segmentView.VisualStart);
                    path.Add(segmentView.VisualEnd);
                    path.Add(_nodePositions[transfer.Route.OrderedNodeIds[i + 1]]);
                }
                path.Add(destinationView.ConnectionPoint(_nodePositions[lastNodeId]));

                var carTransform = _activeCarView.transform;
                for (var pathIndex = 0; pathIndex < path.Count; pathIndex++)
                {
                    var start = (Vector2)carTransform.position;
                    var end = path[pathIndex];
                    var delta = end - start;
                    var distance = delta.magnitude;
                    if (distance < 0.015f) continue;

                    var duration = Mathf.Max(0.16f, distance / 4.4f);
                    var elapsed = 0f;
                    while (elapsed < duration)
                    {
                        if (!IsCurrentTransfer(operationId)) yield break;
                        elapsed += Time.deltaTime;
                        var progress = Mathf.Clamp01(elapsed / duration);
                        var eased = progress * progress * (3f - 2f * progress);
                        carTransform.position = Vector3.Lerp(start, end, eased);
                        carTransform.rotation = Quaternion.Euler(0f, 0f,
                            Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg - 90f);
                        yield return null;
                    }
                    carTransform.position = end;
                }

                if (!IsCurrentTransfer(operationId)) yield break;
                var completion = _coordinator.CompleteTransfer(operationId);
                if (completion.IsSuccess)
                {
                    committed = true;
                    SetFeedback("Car " + transfer.Car.Id + " arrived in Garage " + transfer.DestinationGarageId + ".");
                }
                else
                {
                    SetFeedback(completion.Error.Message);
                }
            }
            finally
            {
                if (!committed && IsCurrentTransfer(operationId))
                {
                    var cancelled = _coordinator.CancelTransfer(operationId);
                    if (!cancelled.IsSuccess && cancelled.Error.Code != DomainErrorCode.NoActiveTransfer)
                        _feedback = "Transfer stopped: " + cancelled.Error.Message;
                }

                if (_activeOperationId.HasValue && _activeOperationId.Value == operationId)
                {
                    _activeOperationId = null;
                    _activeCarView = null;
                    _transferRoutine = null;
                    RefreshBoard();
                }
            }
        }

        private bool IsCurrentTransfer(TransferOperationId operationId)
        {
            if (!_activeOperationId.HasValue || _activeOperationId.Value != operationId || _coordinator == null)
                return false;
            var active = _coordinator.ActiveTransfer;
            return active != null && active.OperationId == operationId;
        }

        private void AbortActiveTransfer()
        {
            var operationId = _activeOperationId;
            _activeOperationId = null;
            _activeCarView = null;
            if (_transferRoutine != null)
            {
                StopCoroutine(_transferRoutine);
                _transferRoutine = null;
            }

            if (operationId.HasValue && _coordinator != null)
            {
                var cancellation = _coordinator.CancelTransfer(operationId.Value);
                if (!cancellation.IsSuccess && cancellation.Error.Code != DomainErrorCode.NoActiveTransfer)
                    _feedback = "Transfer stopped: " + cancellation.Error.Message;
            }
        }

        private void RestartLevel()
        {
            if (_coordinator == null) return;
            AbortActiveTransfer();
            _coordinator.Restart();
            _selectedSourceId = null;
            SetFeedback("Level restarted from its authored initial state.");
            RefreshBoard();
        }

        private void ChangeLevel(int direction)
        {
            if (_levels == null || _levels.Length == 0) return;
            var next = (_currentLevelIndex + direction + _levels.Length) % _levels.Length;
            SelectLevel(next);
        }

        private void RefreshBoard()
        {
            if (_coordinator == null || _boardRoot == null) return;
            var garages = _coordinator.Board.GetGarages();
            var liveCarIds = new HashSet<int>();
            for (var garageIndex = 0; garageIndex < garages.Count; garageIndex++)
            {
                var snapshot = garages[garageIndex];
                for (var carIndex = 0; carIndex < snapshot.Cars.Count; carIndex++)
                    liveCarIds.Add(snapshot.Cars[carIndex].Id);

                var isSelected = _selectedSourceId.HasValue && _selectedSourceId.Value == snapshot.GarageId;
                var canReceive = _selectedSourceId.HasValue && !_coordinator.Board.HasActiveTransfer &&
                    _selectedSourceId.Value != snapshot.GarageId &&
                    _coordinator.CanBeginTransfer(_selectedSourceId.Value, snapshot.GarageId).IsSuccess;
                var reservation = _coordinator.Board.GetReservedCapacity(snapshot.GarageId);
                _garageViews[snapshot.GarageId].Refresh(snapshot, GetCarView, isSelected, canReceive,
                    reservation.IsSuccess ? reservation.Value : 0);
            }

            var activeTransfer = _coordinator.ActiveTransfer;
            if (activeTransfer != null) liveCarIds.Add(activeTransfer.Car.Id);
            RemoveStaleCarViews(liveCarIds);

            for (var i = 0; i < _currentLevel.TrafficGates.Count; i++)
            {
                var gateId = _currentLevel.TrafficGates[i].GateId;
                var gateState = _coordinator.Board.IsTrafficGateOpen(gateId);
                if (gateState.IsSuccess) _gateViews[gateId].SetOpen(gateState.Value);
            }

            UpdateHud();
        }

        private void UpdateVisualHighlights()
        {
            if (_coordinator == null) return;
            var garages = _coordinator.Board.GetGarages();
            for (var i = 0; i < garages.Count; i++)
            {
                var snapshot = garages[i];
                var isSelected = _selectedSourceId.HasValue && _selectedSourceId.Value == snapshot.GarageId;
                var canReceive = _selectedSourceId.HasValue && !_coordinator.Board.HasActiveTransfer &&
                    _selectedSourceId.Value != snapshot.GarageId &&
                    _coordinator.CanBeginTransfer(_selectedSourceId.Value, snapshot.GarageId).IsSuccess;
                var reservation = _coordinator.Board.GetReservedCapacity(snapshot.GarageId);
                _garageViews[snapshot.GarageId].Refresh(snapshot, GetCarView, isSelected, canReceive,
                    reservation.IsSuccess ? reservation.Value : 0);
            }
            UpdateHud();
        }

        private CarView GetCarView(Car car)
        {
            if (_carViews.TryGetValue(car.Id, out var existing)) return existing;
            var carObject = new GameObject("Car " + car.Id);
            carObject.transform.SetParent(_transferRoot, false);
            var view = carObject.AddComponent<CarView>();
            view.Initialize(car, _carSprite, _highlightSprite);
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
                if (view != null) Destroy(view.gameObject);
            }
        }

        private void UpdateHud()
        {
            if (_statusText == null) return;
            var title = _currentLevel == null
                ? "GARAGE SORT"
                : "LEVEL " + (_currentLevelIndex + 1) + "  •  " + _currentLevel.DisplayName;
            if (_coordinator == null)
            {
                _statusText.text = title + "\n" + (_feedback ?? "Select a level to begin.");
                return;
            }

            string status;
            if (_coordinator.Board.IsWon)
            {
                status = "LEVEL COMPLETE — every car is in a completed garage.";
            }
            else if (_coordinator.Board.HasActiveTransfer && _coordinator.ActiveTransfer != null)
            {
                status = "Car " + _coordinator.ActiveTransfer.Car.Id + " is travelling on its authored route…";
            }
            else if (_coordinator.Board.IsLost)
            {
                status = "NO LEGAL MOVES — restart this level to try again.";
            }
            else if (Time.unscaledTime < _feedbackExpiresAt && !string.IsNullOrEmpty(_feedback))
            {
                status = _feedback;
            }
            else if (_selectedSourceId.HasValue)
            {
                status = "Source Garage " + _selectedSourceId.Value + " selected — tap a green destination.";
            }
            else
            {
                status = "Tap a garage with cars. Green garages accept the next car.";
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

            var topPanel = CreatePanel(canvasObject.transform, "Top controls", new Color(0.055f, 0.085f, 0.12f, 0.94f));
            SetAnchors(topPanel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            topPanel.sizeDelta = new Vector2(0f, 164f);
            topPanel.anchoredPosition = Vector2.zero;

            CreateButton(topPanel, "Previous level", "PREVIOUS", new Vector2(-260f, -118f),
                new Vector2(168f, 58f), () => ChangeLevel(-1));
            CreateButton(topPanel, "Next level", "NEXT", new Vector2(-75f, -118f),
                new Vector2(150f, 58f), () => ChangeLevel(1));
            CreateButton(topPanel, "Restart level", "RESTART", new Vector2(110f, -118f),
                new Vector2(168f, 58f), RestartLevel);

            var bottomPanel = CreatePanel(canvasObject.transform, "Status panel", new Color(0.055f, 0.085f, 0.12f, 0.94f));
            SetAnchors(bottomPanel, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            bottomPanel.sizeDelta = new Vector2(0f, 220f);
            bottomPanel.anchoredPosition = Vector2.zero;

            _statusText = CreateText(bottomPanel, "Gameplay status", 22, FontStyle.Bold, TextAnchor.MiddleCenter);
            SetAnchors(_statusText.rectTransform, new Vector2(0.03f, 0.05f), new Vector2(0.97f, 0.98f),
                new Vector2(0.5f, 0.5f));
            _statusText.rectTransform.offsetMin = new Vector2(24f, 8f);
            _statusText.rectTransform.offsetMax = new Vector2(-24f, -8f);
            _statusText.color = new Color(0.93f, 0.96f, 0.99f);
            _statusText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _statusText.verticalOverflow = VerticalWrapMode.Truncate;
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

        private static void CreateButton(Transform parent, string objectName, string label,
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
            image.color = new Color(0.17f, 0.36f, 0.52f, 1f);
            var button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => action());

            var text = CreateText(buttonObject.transform, "Button label", 22, FontStyle.Bold, TextAnchor.MiddleCenter);
            SetAnchors(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            text.text = label;
            text.color = new Color(0.97f, 0.98f, 1f);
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
                min = Vector2.Min(min, position - new Vector2(2.2f, 2.4f));
                max = Vector2.Max(max, position + new Vector2(2.2f, 2.4f));
            }

            const float margin = 1.1f;
            var center = (min + max) * 0.5f;
            var aspect = Mathf.Max(_camera.aspect, 0.35f);
            var verticalHalf = (max.y - min.y) * 0.5f + margin;
            var horizontalHalf = (max.x - min.x) * 0.5f + margin;
            _camera.orthographicSize = Mathf.Max(verticalHalf, horizontalHalf / aspect);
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
            _transferRoot = null;
            _nodePositions.Clear();
            _roadSegmentViews.Clear();
            _garageViews.Clear();
            _garagesByCollider.Clear();
            _carViews.Clear();
            _gateViews.Clear();
        }

        private void CreateRuntimeArt()
        {
            _garageSprite = CreateRoundedSprite(96, 128, 18, 100f);
            _carSprite = CreateRoundedSprite(64, 104, 14, 100f);
            _highlightSprite = CreateRoundedSprite(64, 64, 22, 100f);
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null) _lineMaterial = new Material(shader);
        }

        private static Sprite CreateRoundedSprite(int width, int height, int cornerRadius, float pixelsPerUnit)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[width * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var nearestX = Mathf.Clamp(x, cornerRadius, width - cornerRadius - 1);
                    var nearestY = Mathf.Clamp(y, cornerRadius, height - cornerRadius - 1);
                    var delta = new Vector2(x - nearestX, y - nearestY);
                    pixels[y * width + x] = delta.sqrMagnitude <= cornerRadius * cornerRadius
                        ? Color.white : new Color(1f, 1f, 1f, 0f);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, false);
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), pixelsPerUnit);
        }

        private void DestroyRuntimeArt()
        {
            if (_garageSprite != null)
            {
                var texture = _garageSprite.texture;
                Destroy(_garageSprite);
                if (texture != null) Destroy(texture);
            }
            if (_carSprite != null)
            {
                var texture = _carSprite.texture;
                Destroy(_carSprite);
                if (texture != null) Destroy(texture);
            }
            if (_highlightSprite != null)
            {
                var texture = _highlightSprite.texture;
                Destroy(_highlightSprite);
                if (texture != null) Destroy(texture);
            }
            if (_lineMaterial != null) Destroy(_lineMaterial);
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
