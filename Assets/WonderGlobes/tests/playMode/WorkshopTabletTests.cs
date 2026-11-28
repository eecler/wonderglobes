#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace WonderGlobes.Tests
{
    public sealed class WorkshopTabletTests
    {
        private string workshopKey;

        [SetUp]
        public void IsolateProfile()
        {
            workshopKey = WorkshopProfile.SaveKey;
            WorkshopProfile.SaveKey = "WonderGlobes.Test." + Guid.NewGuid();
        }

        [TearDown]
        public void DeleteTestProfile()
        {
            WorkshopProfile.ReleaseTestProfile();
            PlayerPrefs.DeleteKey(WorkshopProfile.SaveKey);
            WorkshopProfile.SaveKey = workshopKey;
            PlayerPrefs.Save();
        }

        [UnityTest]
        public IEnumerator ARealOrderFundsDecorationAndSurvivesReturningToMenu()
        {
            yield return EditorSceneManager.LoadSceneInPlayMode("Assets/WonderGlobes/Evening.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return Wait();
            Assert.That(FindButton("Продолжить").interactable, Is.False);
            yield return ClickButton("Новая игра");
            yield return WaitForScene(WorkshopMenu.WorkshopScene);
            var game = Object.FindAnyObjectByType<WorkshopGame>();
            Assert.That(game.DayScreenVisible, Is.True);
            Assert.That(VisibleText("День 1"), Is.True);
            game.AdvanceDay(30f);
            Assert.That(game.Profile.elapsedSeconds, Is.Zero);
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.That(game.DayScreenVisible, Is.False);
            Assert.That(game.Working, Is.True);
            Assert.That(game.visitor.gameObject.activeSelf, Is.True);
            var guest = game.visitor.GetComponentInChildren<SpriteRenderer>();
            Assert.That(guest.sprite, Is.SameAs(game.Current.portrait));
            AssertHud(game.Profile.Clock, "День 1", "0");

            var walkthrough = game.gameObject.AddComponent<WorkshopWalkthrough>();
            yield return walkthrough.OpenIntroduction(game);
            game.SendMessage("OnApplicationPause", true);
            Assert.That(WorkshopProfile.Open(false), Is.True);
            yield return EditorSceneManager.LoadSceneInPlayMode("Assets/WonderGlobes/Workshop.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return Wait();
            game = Object.FindAnyObjectByType<WorkshopGame>();
            Assert.That(game.Dialogue, Is.EqualTo(Dialogue.Introduction));
            Assert.That(game.DialogueText, Is.EqualTo(game.catalog.openingWish.introduction));
            walkthrough = game.gameObject.AddComponent<WorkshopWalkthrough>();
            yield return walkthrough.DeliverOpeningOrder(game);

            Assert.That(WorkshopProfile.Open(false), Is.True);
            yield return EditorSceneManager.LoadSceneInPlayMode("Assets/WonderGlobes/Workshop.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return Wait();
            game = Object.FindAnyObjectByType<WorkshopGame>();
            game.ExternalPointer = true;
            Assert.That(game.Dialogue, Is.EqualTo(Dialogue.Thanks));
            Assert.That(game.DialogueText, Is.EqualTo(game.catalog.openingWish.success));
            Assert.That(game.Assembly.Closed, Is.True);
            Assert.That(game.Profile.ledger, Is.Empty);
            WorldClick(game, game.overlay.Center(Control.Proceed));
            yield return Wait();
            Assert.That(game.OrderIndex, Is.Zero);
            Assert.That(game.Current, Is.SameAs(game.catalog.wishes[0]));
            Assert.That(game.Assembly.Closed, Is.False);
            guest = game.visitor.GetComponentInChildren<SpriteRenderer>();
            walkthrough = game.gameObject.AddComponent<WorkshopWalkthrough>();
            yield return walkthrough.CompleteFirstOrder(game);
            Assert.That(game.OrderIndex, Is.EqualTo(1));
            Assert.That(guest.sprite, Is.SameAs(game.Current.portrait));
            Assert.That(game.Profile.Completed, Is.EqualTo(1));
            Assert.That(game.Profile.Balance, Is.EqualTo(WorkshopProfile.orderPay));
            Assert.That(game.Profile.ledger[0].message, Is.EqualTo(game.catalog.wishes[0].success));
            Assert.That(game.Profile.Clock, Is.Not.EqualTo("09:00"));
            AssertHud(game.Profile.Clock, "День 1", "24");

            yield return walkthrough.BeginNextOrder();
            Assert.That(game.Assembly[Slot.Base]?.id, Is.EqualTo("alder"));
            Physics.SyncTransforms();
            var tabletPoint = (Vector2)game.eyes.WorldToScreenPoint(game.tablet.target.hitbox.bounds.center);
            game.ProcessPointer(tabletPoint, false, false, false);
            Assert.That(game.HoverLabel, Is.EqualTo("Открыть планшет"));
            Assert.That(game.tablet.target.marker.activeSelf, Is.True);
            var before = game.eyes.transform.position;
            WorldClick(game, tabletPoint);
            Assert.That(game.ViewState, Is.EqualTo(CameraState.TabletFocus));
            Assert.That(game.eyes.transform.position, Is.EqualTo(before));
            yield return Wait();
            Assert.That(game.tablet.IsOpen, Is.True);
            AssertButtonLabelFits("Достижения");
            Assert.That(VisibleButton("Начать день") || VisibleButton("Завершить день") || VisibleButton("Итоги дня"), Is.False);
            Assert.That(VisibleText("Wonder Globes"), Is.False);
            Assert.That(GameObject.Find("statusStrip"), Is.Null);
            Assert.That(Vector3.Distance(game.eyes.transform.position, game.tablet.focus.position), Is.LessThan(.02f));
            WorldClick(game, game.overlay.Center(Control.Restart));
            Assert.That(game.Dialogue, Is.EqualTo(Dialogue.None));
            yield return ClickButton("Отзывы");
            Assert.That(VisibleText(game.catalog.wishes[0].visitor), Is.True);
            Assert.That(VisibleButton("Магазин"), Is.False);
            Assert.That(Object.FindObjectsByType<Image>().Single(image => image.name == "guestPortrait").sprite,
                Is.SameAs(game.catalog.wishes[0].portrait));
            yield return ClickButton("Домой");
            yield return ClickButton("Достижения");
            Assert.That(VisibleText("Первый снежный шар"), Is.True);
            yield return ClickButton("Домой");
            yield return ClickButton("Кошелёк");
            Assert.That(VisibleText("+24"), Is.True);
            yield return ClickButton("Домой");
            yield return ClickButton("Магазин");
            AssertShopPreview();
            yield return ClickButton("Купить");
            Assert.That(game.tablet.decorations[0].placement.activeSelf, Is.True);
            Assert.That(game.Profile.Balance, Is.EqualTo(6));
            Assert.That(FindButton("Куплено").interactable, Is.False);
            yield return ClickButton("Растения");
            Assert.That(FindButton("Недостаточно монет").interactable, Is.False);
            AssertButtonLabelFits("Недостаточно монет");
            yield return ClickButton("Закрыть  ×");
            yield return Wait();
            Assert.That(game.ViewState, Is.EqualTo(CameraState.SeatedLook));
            Assert.That(game.TabletInUse, Is.False);
            Assert.That(Vector3.Distance(game.eyes.transform.position, before), Is.LessThan(.02f));
            AssertHud(game.Profile.Clock, "День 1", "6");

            WorldClick(game, tabletPoint);
            yield return Wait();
            yield return ClickButton("В главное меню");
            yield return WaitForScene(WorkshopMenu.SceneName);
            yield return Wait();
            Assert.That(FindButton("Продолжить").interactable, Is.True);
            yield return ClickButton("Новая игра");
            yield return ClickButton("Назад");
            yield return ClickButton("Продолжить");
            yield return WaitForScene(WorkshopMenu.WorkshopScene);
            game = Object.FindAnyObjectByType<WorkshopGame>();
            Assert.That(game.OrderIndex, Is.EqualTo(1));
            Assert.That(game.Assembly[Slot.Base]?.id, Is.EqualTo("alder"));
            Assert.That(game.Profile.Completed, Is.EqualTo(1));
            Assert.That(game.Profile.Balance, Is.EqualTo(6));
            Assert.That(game.tablet.decorations[0].placement.activeSelf, Is.True);

            game.AdvanceDay(WorkshopProfile.dayDuration);
            yield return Wait();
            Assert.That(VisibleText("День завершён"), Is.True);
            Assert.That(VisibleText("Заказы  1     Выручка  24"), Is.True);
            Assert.That(VisibleText(game.catalog.wishes[0].visitor), Is.False);
            Assert.That(game.Profile.dayState, Is.EqualTo(WorkshopDay.Closed));
            Assert.That(game.visitor.gameObject.activeSelf, Is.False);
            yield return ClickButton("В главное меню");
            yield return WaitForScene(WorkshopMenu.SceneName);
            yield return Wait();
            yield return ClickButton("Продолжить");
            yield return WaitForScene(WorkshopMenu.WorkshopScene);
            game = Object.FindAnyObjectByType<WorkshopGame>();
            Assert.That(game.Profile.dayState, Is.EqualTo(WorkshopDay.Closed));
            Assert.That(game.DayScreenVisible, Is.True);
            Assert.That(VisibleText("День завершён"), Is.True);
            yield return ClickButton("Следующий день");
            Assert.That(VisibleText("День 2"), Is.True);
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.That(game.Profile.dayState, Is.EqualTo(WorkshopDay.Working));
            Assert.That(game.Profile.day, Is.EqualTo(2));
            Assert.That(game.OrderIndex, Is.Zero);
            Assert.That(game.Assembly[Slot.Base], Is.Null);
            Assert.That(game.tablet.decorations[0].placement.activeSelf, Is.True);
            Assert.That(game.Profile.elapsedSeconds, Is.LessThan(2f));
            AssertHud(game.Profile.Clock, "День 2", "6");
        }

        [UnityTest]
        public IEnumerator ClockClosesTheWorkshopAtTenAndShowsTheSummary()
        {
            yield return EditorSceneManager.LoadSceneInPlayMode("Assets/WonderGlobes/Workshop.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            var game = Object.FindAnyObjectByType<WorkshopGame>();
            yield return new WaitForSecondsRealtime(1.5f);
            var lighting = Object.FindAnyObjectByType<WorkshopAmbience>();
            Assert.That(lighting.Night, Is.Zero);
            game.AdvanceDay(270f - game.Profile.elapsedSeconds);
            AssertHud("15:30", "День 1", "0");
            yield return OpenTablet(game);
            yield return ClickButton("Магазин");
            AssertShopPreview();

            game.AdvanceDay(430f - game.Profile.elapsedSeconds);
            yield return Wait();
            Assert.That(lighting.Night, Is.InRange(.6f, .9f));
            game.AdvanceDay(539.9f - game.Profile.elapsedSeconds);
            Assert.That(game.Profile.Clock, Is.EqualTo("21:59"));
            Assert.That(game.Profile.dayState, Is.EqualTo(WorkshopDay.Working));
            game.AdvanceDay(.1f);
            yield return Wait();
            Assert.That(game.Profile.Clock, Is.EqualTo("22:00"));
            Assert.That(game.Profile.dayState, Is.EqualTo(WorkshopDay.Closed));
            Assert.That(lighting.Night, Is.EqualTo(1f));
            Assert.That(game.visitor.gameObject.activeSelf, Is.False);
            Assert.That(game.tablet.IsOpen, Is.False);
            Assert.That(game.DayScreenVisible, Is.True);
            Assert.That(VisibleText("День завершён"), Is.True);
        }

        [UnityTest]
        public IEnumerator FinalGuestClosesTheDayWithoutAButton()
        {
            PlayerPrefs.SetString(WorkshopProfile.SaveKey, "{\"version\":1,\"day\":1,\"checkpoint\":{\"order\":0},\"ledger\":[]}");
            Assert.That(WorkshopProfile.Open(false), Is.True);
            yield return EditorSceneManager.LoadSceneInPlayMode("Assets/WonderGlobes/Workshop.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            var game = Object.FindAnyObjectByType<WorkshopGame>();
            Assert.That(game.Current, Is.SameAs(game.catalog.wishes[0]));
            var catalog = ScriptableObject.CreateInstance<WorkshopCatalog>();
            catalog.parts = game.catalog.parts;
            catalog.wishes = new[] { game.catalog.wishes[0] };
            game.catalog = catalog;
            try
            {
                yield return new WaitForSecondsRealtime(1.5f);
                var walkthrough = game.gameObject.AddComponent<WorkshopWalkthrough>();
                yield return walkthrough.CompleteFirstOrder(game);
                Assert.That(game.FinalGuestReply, Is.True);
                Assert.That(game.overlay.At(game.overlay.Center(Control.Proceed)), Is.EqualTo(Control.None));
                yield return new WaitForSecondsRealtime(3f);
                Assert.That(game.Profile.elapsedSeconds, Is.LessThan(WorkshopProfile.dayDuration));
                Assert.That(game.Profile.dayState, Is.EqualTo(WorkshopDay.Closed));
                Assert.That(game.DayScreenVisible, Is.True);
                Assert.That(VisibleText("Заказы  1     Выручка  24"), Is.True);
            }
            finally
            {
                Object.Destroy(catalog);
            }
        }

        [Test]
        public void RewardsAreOncePerOrderAndPurchasesAreAtomic()
        {
            var profile = new WorkshopProfile();
            var wish = new Wish { title = "Снежный лес", visitor = "Первый гость" };
            var lamp = new WorkshopDecoration { id = "lamp", price = 18 };
            var plant = new WorkshopDecoration { id = "plant", price = 12 };
            Assert.That(profile.Buy(lamp), Is.False);
            profile.Complete(0, wish, "Принято");
            profile.Complete(0, wish, "Повтор");
            Assert.That(profile.Buy(lamp), Is.True);
            Assert.That(profile.Buy(lamp), Is.False);
            Assert.That(profile.Buy(plant), Is.False);
            Assert.That(profile.Balance, Is.EqualTo(6));
            Assert.That(profile.Completed, Is.EqualTo(1));
            profile.day++;
            profile.Complete(0, wish, "Новая смена");
            Assert.That(profile.Completed, Is.EqualTo(2));
        }

        [TestCase(false, "Working")]
        [TestCase(true, "Closed")]
        public void LegacySavesKeepTheirDayAndMoney(bool ended, string expected)
        {
            var old = new WorkshopProfile { version = 1, day = 4 };
            old.checkpoint.ended = ended;
            old.checkpoint.order = 3;
            old.Complete(2, new Wish { visitor = "Гость", title = "Шар" }, "Спасибо");
            var profile = WorkshopProfile.Deserialize(JsonUtility.ToJson(old).Replace("\"dayState\":0,", ""));
            Assert.That(profile.dayState.ToString(), Is.EqualTo(expected));
            Assert.That(profile.day, Is.EqualTo(4));
            Assert.That(profile.checkpoint.order, Is.EqualTo(3));
            Assert.That(profile.Balance, Is.EqualTo(24));
            Assert.That(profile.Clock, Is.EqualTo(ended ? "22:00" : "09:00"));
        }

        private static IEnumerator OpenTablet(WorkshopGame game)
        {
            Physics.SyncTransforms();
            WorldClick(game, game.eyes.WorldToScreenPoint(game.tablet.target.hitbox.bounds.center));
            yield return Wait();
            Assert.That(game.tablet.IsOpen, Is.True);
        }

        private static void AssertHud(string clock, string day, string cash)
        {
            var strip = GameObject.Find("statusStrip");
            Assert.That(strip, Is.Not.Null);
            Assert.That(strip.GetComponentsInChildren<Text>().Select(label => label.text), Is.EqualTo(new[] { clock, day, cash }));
        }

        private static void AssertShopPreview()
        {
            var icon = GameObject.Find("appScreen").GetComponentsInChildren<Image>()
                .Single(image => image.name == "lamp" && image.rectTransform.rect.width == 80f);
            Assert.That(icon.sprite, Is.Not.Null);
            Assert.That(GameObject.Find("previewCamera"), Is.Null);
            Assert.That(GameObject.Find("appScreen").GetComponentInChildren<RawImage>(), Is.Null);
        }

        private static void WorldClick(WorkshopGame game, Vector2 position)
        {
            game.ProcessPointer(position, true, true, false);
            game.ProcessPointer(position, false, false, true);
        }

        private static Button FindButton(string name) => Object.FindObjectsByType<Button>()
            .Single(button => button.name == name);

        private static void AssertButtonLabelFits(string name)
        {
            var label = FindButton(name).GetComponentInChildren<Text>();
            Assert.That(label.preferredWidth, Is.LessThanOrEqualTo(label.rectTransform.rect.width), name);
        }

        private static bool VisibleText(string text) => Object.FindObjectsByType<Text>()
            .Any(label => label.text == text);

        private static bool VisibleButton(string name) => Object.FindObjectsByType<Button>()
            .Any(button => button.name == name);

        private static IEnumerator ClickButton(string name)
        {
            Canvas.ForceUpdateCanvases();
            var button = FindButton(name);
            if (button.GetComponentInParent<Canvas>().name == "tabletUI")
                AssertButtonLabelFits(name);
            var rect = (RectTransform)button.transform;
            var input = new PointerEventData(EventSystem.current)
            {
                button = PointerEventData.InputButton.Left,
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(input, hits);
            Assert.That(hits.Count, Is.GreaterThan(0), name);
            Assert.That(ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, input, ExecuteEvents.pointerClickHandler),
                Is.EqualTo(button.gameObject), name);
            yield return null;
        }

        private static WaitForSecondsRealtime Wait() => new(.87f);

        private static IEnumerator WaitForScene(string name)
        {
            float deadline = Time.realtimeSinceStartup + 10;
            while (SceneManager.GetActiveScene().name != name && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(name));
            yield return null;
        }
    }
}
#endif
