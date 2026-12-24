#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GarageSort.Presentation.Tests
{
    public sealed class Milestone5BCapture
    {
        [UnityTest]
        public IEnumerator Capture()
        {
            Directory.CreateDirectory("Screenshots/5B");
            foreach (var size in new[] {new Vector2Int(720,1280), new Vector2Int(1080,1920), new Vector2Int(1080,2400)})
            {
                SetSize(size.x, size.y);
                yield return null;
                yield return null;
                SceneManager.LoadScene("GarageSortGameplay");
                yield return null;
                var game = Object.FindFirstObjectByType<GameplayBootstrapper>();
                string suffix = "-" + size.x + "x" + size.y;
                for (int level = 0; level < 3; level++)
                {
                    Assert.That(game.SelectLevel(level), Is.True);
                    yield return null;
                    yield return Shot("Level" + (level+1) + suffix, size);
                }
                yield return Shot("Closed" + suffix, size);
                for (int i = 0; i < 4; i++)
                {
                    var step = game.CurrentLevel.WinningTransfers[i];
                    game.SelectGarage(step.SourceGarageId);
                    if (i == 0) yield return Shot("Selected" + suffix, size);
                    game.SelectGarage(step.DestinationGarageId);
                    var transfer = game.Coordinator.ActiveTransfer;
                    Assert.That(transfer, Is.Not.Null);
                    var car = FindCar(transfer.Car.Id);
                    bool cornerCaptured = false;
                    var previousUp = car.transform.up;
                    float start = Time.realtimeSinceStartup;
                    while (game.Coordinator.Board.HasActiveTransfer)
                    {
                        Assert.That(Time.realtimeSinceStartup - start, Is.LessThan(30));
                        if (i == 0 && !cornerCaptured && Vector3.Dot(previousUp, car.transform.up) < 0.9f)
                        {
                            yield return Shot("Corner" + suffix, size);
                            cornerCaptured = true;
                        }
                        previousUp = car.transform.up;
                        yield return null;
                    }
                    if (i == 0) yield return Shot("Partial" + suffix, size);
                }
                yield return Shot("Completed" + suffix, size);
                yield return Shot("Open" + suffix, size);
            }
        }

        private static CarView FindCar(int id)
        {
            foreach (var car in Object.FindObjectsByType<CarView>(FindObjectsSortMode.None))
                if (car.CarId == id) return car;
            return null;
        }

        private static IEnumerator Shot(string name, Vector2Int size)
        {
            yield return null;
            Assert.That(Screen.width, Is.EqualTo(size.x));
            Assert.That(Screen.height, Is.EqualTo(size.y));
            var path = Path.GetFullPath(Path.Combine("Screenshots", "5B", name + ".png"));
            if (File.Exists(path)) File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
            for (int frame = 0; frame < 120 && (!File.Exists(path) || new FileInfo(path).Length < 24); frame++)
                yield return null;
            Assert.That(File.Exists(path), Is.True, "Screenshot was not written: " + path);
            var header = File.ReadAllBytes(path);
            Assert.That(header.Length, Is.GreaterThanOrEqualTo(24));
            Assert.That(ReadPngInt32(header, 16), Is.EqualTo(size.x));
            Assert.That(ReadPngInt32(header, 20), Is.EqualTo(size.y));
        }

        private static int ReadPngInt32(byte[] bytes, int offset)
        {
            return (bytes[offset] << 24) | (bytes[offset + 1] << 16) |
                   (bytes[offset + 2] << 8) | bytes[offset + 3];
        }

        public static void SetSize(int width, int height)
        {
            var assembly = typeof(Editor).Assembly;
            var sizesType = assembly.GetType("UnityEditor.GameViewSizes");
            var singleton = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
            var sizes = singleton.GetProperty("instance").GetValue(null);
            var groupType = assembly.GetType("UnityEditor.GameViewSizeGroupType");
            var group = sizesType.GetMethod("GetGroup").Invoke(sizes, new[] {System.Enum.Parse(groupType,"Android")});
            var sizeType = assembly.GetType("UnityEditor.GameViewSize");
            var modeType = assembly.GetType("UnityEditor.GameViewSizeType");
            var entry = System.Activator.CreateInstance(sizeType, new object[]{System.Enum.Parse(modeType,"FixedResolution"),width,height,"5B verification"});
            group.GetType().GetMethod("AddCustomSize").Invoke(group,new[]{entry});
            int count = (int)group.GetType().GetMethod("GetTotalCount").Invoke(group,null);
            var gameViewType = assembly.GetType("UnityEditor.GameView");
            var view = EditorWindow.GetWindow(gameViewType);
            gameViewType.GetProperty("selectedSizeIndex",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).SetValue(view,count-1);
            view.Show();
            view.Focus();
        }
    }
}
#endif


