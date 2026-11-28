#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace WonderGlobes.Tests
{
    public sealed class WorkshopMenuTests
    {
        [UnityTest]
        public IEnumerator SettingsApplyAndPersistDisplayMode()
        {
            const string screenKey = "WonderGlobes.Fullscreen";
            bool hadScreen = PlayerPrefs.HasKey(screenKey);
            int savedScreen = PlayerPrefs.GetInt(screenKey);
            bool wasFullscreen = Screen.fullScreen;
            try
            {
                PlayerPrefs.SetInt(screenKey, 0);
                yield return EditorSceneManager.LoadSceneInPlayMode("Assets/WonderGlobes/Evening.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                Click("Настройки");
                yield return null;
                Click("В окне");
                Assert.That(PlayerPrefs.GetInt(screenKey), Is.EqualTo(1));
                Click("Полный экран");
                Assert.That(PlayerPrefs.GetInt(screenKey), Is.Zero);
                Click("Назад");
                yield return null;
                Assert.That(Object.FindObjectsByType<Button>().Any(button => button.name == "Настройки"), Is.True);
            }
            finally
            {
                if (hadScreen) PlayerPrefs.SetInt(screenKey, savedScreen);
                else PlayerPrefs.DeleteKey(screenKey);
                PlayerPrefs.Save();
                Screen.fullScreen = wasFullscreen;
            }
        }

        [UnityTest]
        public IEnumerator OnlyALeftDragStartingOnTheGlobeRotatesIt()
        {
            yield return EditorSceneManager.LoadSceneInPlayMode("Assets/WonderGlobes/Evening.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var preview = Object.FindAnyObjectByType<WorkshopMenuGlobe>();
            var camera = Camera.main;
            Assert.That(preview, Is.Not.Null);
            var pivot = preview.transform.Find("globePivot");
            var dome = preview.GetComponent<SphereCollider>();
            Vector2 globe = camera.WorldToScreenPoint(dome.bounds.center);
            var outside = new Vector2(Screen.width - 8, Screen.height - 8);
            var original = pivot.localRotation;
            preview.ProcessPointer(outside, began: true, down: true);
            preview.ProcessPointer(globe, began: false, down: true);
            preview.ProcessPointer(globe + Vector2.right * 36, began: false, down: true);
            Assert.That(Quaternion.Angle(original, pivot.localRotation), Is.LessThan(.1f));
            preview.ProcessPointer(globe, began: false, down: false);

            preview.ProcessPointer(globe, began: true, down: true);
            preview.ProcessPointer(globe + new Vector2(64, 180), began: false, down: true);
            Assert.That(Quaternion.Angle(original, pivot.localRotation), Is.GreaterThan(10f));
            Assert.That(Mathf.DeltaAngle(0, pivot.localEulerAngles.x), Is.EqualTo(22f).Within(.01f));
            var rotated = pivot.localRotation;
            preview.SendMessage("OnApplicationFocus", false);
            preview.ProcessPointer(globe + new Vector2(120, 180), began: false, down: true);
            Assert.That(Quaternion.Angle(rotated, pivot.localRotation), Is.LessThan(.1f));

            preview.ProcessPointer(globe, began: true, down: true);
            preview.ProcessPointer(globe + Vector2.left * 40, began: false, down: true);
            Assert.That(Quaternion.Angle(rotated, pivot.localRotation), Is.GreaterThan(10f));
            rotated = pivot.localRotation;
            preview.ProcessPointer(globe, began: false, down: false);
            preview.ProcessPointer(globe + Vector2.left * 60, began: false, down: true);
            Assert.That(Quaternion.Angle(rotated, pivot.localRotation), Is.LessThan(.1f));
        }

        private static void Click(string name) =>
            Object.FindObjectsByType<Button>().Single(button => button.name == name).onClick.Invoke();
    }
}
#endif
