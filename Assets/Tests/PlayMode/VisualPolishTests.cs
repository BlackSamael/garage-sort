using System.Collections;
using System.Collections.Generic;
using GarageSort.Domain;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GarageSort.Presentation.Tests
{
    public sealed class VisualPolishTests
    {
        [UnityTest]
        public IEnumerator DynamicBaysPreserveOrderOrientationAndCompletedColor()
        {
            var theme = ScriptableObject.CreateInstance<GarageSortVisualTheme>();
            var art = new VisualArt(theme);
            var root = new GameObject("Visual test fixtures");
            try
            {
                foreach (int capacity in new[] { 1, 2, 6 })
                    foreach (CarColor color in System.Enum.GetValues(typeof(CarColor)))
                        foreach (var direction in new[] { Vector2.left, Vector2.right })
                        {
                            var cars = new List<Car>();
                            for (int i = 0; i < capacity; i++) cars.Add(new Car(i + 1, color));
                            var garage = Garage.Create(new GarageConfiguration(1, capacity,
                                GarageState.Completed, color, cars)).Value;
                            var view = new GameObject("Bay").AddComponent<GarageView>();
                            view.transform.SetParent(root.transform);
                            view.Initialize(1, capacity, Vector2.zero, direction, art);
                            var views = new List<CarView>();
                            view.Refresh(garage.CaptureSnapshot(), car =>
                            {
                                var carView = new GameObject("Car").AddComponent<CarView>();
                                carView.Initialize(car, art);
                                views.Add(carView);
                                return carView;
                            }, true, true, 0);
                            Assert.That(view.SlotCount, Is.EqualTo(capacity));
                            Assert.That(view.BorderColor, Is.EqualTo(theme.For(color)));
                            Assert.That(view.BackgroundColor, Is.EqualTo(Color.Lerp(theme.Mixed, theme.For(color), theme.CompletedTint)));
                            Assert.That(view.IsCompleted, Is.True);
                            Assert.That(view.transform.Find("Highlight").GetComponent<SpriteRenderer>().enabled, Is.False);
                            for (int i = 0; i < views.Count; i++)
                            {
                                Assert.That(views[i].CarId, Is.EqualTo(i + 1));
                                Assert.That(Vector2.Dot(views[i].transform.up, direction), Is.GreaterThan(0.99f));
                                if (i > 0) Assert.That(Vector2.Distance(views[i].transform.position, view.ExitPoint),
                                    Is.GreaterThan(Vector2.Distance(views[i - 1].transform.position, view.ExitPoint)));
                            }
                        }
                yield return null;
            }
            finally
            {
                Object.Destroy(root);
                art.Dispose();
                Object.Destroy(theme);
            }
        }

        [UnityTest]
        public IEnumerator RoadSurfacesCoverEveryAuthoredSegmentAndGarageOpening()
        {
            SceneManager.LoadScene("GarageSortGameplay");
            yield return null;
            var game = Object.FindFirstObjectByType<GameplayBootstrapper>();
            for (int level = 0; level < 3; level++)
            {
                Assert.That(game.SelectLevel(level), Is.True);
                yield return null;
                var roads = Object.FindFirstObjectByType<RoadNetworkView>();
                var segments = Object.FindObjectsByType<RoadSegmentView>(FindObjectsSortMode.None);
                Assert.That(segments.Length, Is.EqualTo(game.CurrentLevel.RoadSegments.Count));
                foreach (var segment in segments)
                    for (int sample = 0; sample <= 20; sample++)
                        Assert.That(roads.Contains(Vector2.Lerp(segment.VisualStart, segment.VisualEnd, sample / 20f)), Is.True);
                foreach (var garage in Object.FindObjectsByType<GarageView>(FindObjectsSortMode.None))
                    Assert.That(roads.Contains(garage.ExitPoint), Is.True);
                foreach (var gate in Object.FindObjectsByType<TrafficGateView>(FindObjectsSortMode.None))
                {
                    Assert.That(gate.IsOpen, Is.False);
                    Assert.That(Quaternion.Angle(gate.BarrierRotation, Quaternion.identity), Is.LessThan(0.01f));
                    gate.SetOpen(true);
                    Assert.That(Quaternion.Angle(gate.BarrierRotation, Quaternion.identity), Is.EqualTo(90).Within(0.01f));
                    game.RestartCurrentLevel();
                    Assert.That(gate.IsOpen, Is.False);
                }
                Assert.That(game.Theme.CarBody, Is.Not.Null);
                Assert.That(game.Theme.CarDetails, Is.Not.Null);
                Assert.That(game.Theme.CarShadow, Is.Not.Null);
                Assert.That(game.Theme.GateBase, Is.Not.Null);
                Assert.That(game.Theme.Barrier, Is.Not.Null);
            }
        }
    }
}
