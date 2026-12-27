using System.Collections;
using GarageSort.Application;
using GarageSort.Data;
using GarageSort.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace GarageSort.Presentation.Tests
{
    public sealed class OutcomeFlowTests
    {
        private static GameplayBootstrapper Game => Object.FindFirstObjectByType<GameplayBootstrapper>();
        private static void Press(string name) => GameObject.Find(name).GetComponent<Button>().onClick.Invoke();

        private static void Win(GameplayBootstrapper game)
        {
            foreach (var tap in game.CurrentLevel.WinningTaps)
            {
                Assert.That(game.Session.TapGarage(tap.GarageId).IsSuccess, Is.True);
                Assert.That(game.Session.AdvanceTicks(tap.TicksAfterTap).IsSuccess, Is.True);
            }
            Assert.That(game.Session.Outcome, Is.EqualTo(GameOutcome.Won));
        }

        [UnityTest]
        public IEnumerator VictoryRestartProgressionAndFinalSelection()
        {
            SceneManager.LoadScene("GarageSortGameplay");
            yield return null;
            var game = Game;
            game.SelectLevel(0);
            game.SetPaused(true);
            int events = 0;
            game.Session.OutcomeChanged += outcome => { if (outcome == GameOutcome.Won) events++; };
            Win(game);
            game.Session.AdvanceTicks(2);
            yield return null;
            Assert.That(events, Is.EqualTo(1));
            Assert.That(GameObject.Find("Level result"), Is.Not.Null);
            Press("Restart result");
            Assert.That(game.Session.Outcome, Is.EqualTo(GameOutcome.Playing));
            Win(game);
            yield return null;
            Press("Continue result");
            Assert.That(game.CurrentLevel.LevelId, Is.EqualTo(2));
            Assert.That(game.Session.GetTrafficCars(), Is.Empty);
            game.SetPaused(true);
            Win(game);
            yield return null;
            Press("Continue result");
            Assert.That(game.CurrentLevel.LevelId, Is.EqualTo(3));
            game.SetPaused(true);
            Win(game);
            yield return null;
            Assert.That(GameObject.Find("Result title").GetComponent<Text>().text, Does.Contain("All levels"));
            Assert.That(game.NextCompletedLevel(), Is.False);
            Press("Continue result");
            Assert.That(GameObject.Find("Level selection"), Is.Not.Null);
            Press("Select level 1");
            Assert.That(game.CurrentLevel.LevelId, Is.EqualTo(1));
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator GenuineQuiescentLossOffersRestartAndLevelSelection()
        {
            SceneManager.LoadScene("GarageSortGameplay");
            yield return null;
            var game = Game;
            var assets = new SerializedObject(game);
            var levels = assets.FindProperty("_levels");
            var original = (LevelDefinition)levels.GetArrayElementAtIndex(0).objectReferenceValue;
            var blocked = Object.Instantiate(original);
            var data = new SerializedObject(blocked);
            var garages = data.FindProperty("_garages");
            for (int i = 0; i < garages.arraySize; i++)
                garages.GetArrayElementAtIndex(i).FindPropertyRelative("_releaseStagingCapacity").intValue = 1;
            data.ApplyModifiedPropertiesWithoutUndo();
            levels.GetArrayElementAtIndex(0).objectReferenceValue = blocked;
            assets.ApplyModifiedPropertiesWithoutUndo();
            game.SelectLevel(0);
            game.SetPaused(true);
            game.Session.AdvanceTicks(1);
            Assert.That(game.Session.Outcome, Is.EqualTo(GameOutcome.Lost));
            yield return null;
            Assert.That(GameObject.Find("Result title").GetComponent<Text>().text, Does.Contain("No moves"));
            Press("Restart result");
            Assert.That(game.Session.Outcome, Is.EqualTo(GameOutcome.Playing));
            game.Session.AdvanceTicks(1);
            yield return null;
            Press("Continue result");
            Assert.That(GameObject.Find("Level selection"), Is.Not.Null);
            Press("Select level 2");
            Assert.That(game.CurrentLevel.LevelId, Is.EqualTo(2));
            levels.GetArrayElementAtIndex(0).objectReferenceValue = original;
            assets.ApplyModifiedPropertiesWithoutUndo();
            Object.Destroy(blocked);
        }
#endif
    }
}
