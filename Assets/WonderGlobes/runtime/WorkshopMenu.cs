using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WonderGlobes
{
    public sealed class WorkshopMenu : MonoBehaviour
    {
        public static string SceneName => "Evening";
        public static string WorkshopScene => "Workshop";
        [SerializeField] private WorkshopMenuGlobe preview;

        private const string fullscreenKey = "WonderGlobes.Fullscreen";
        private WorkshopPixelUI ui;
        private RectTransform view;
        private CanvasGroup group;
        private Image fade;
        private bool changingScene;
        private bool fullscreen;
        private Action back;

        private void Awake()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || WG_CAPTURE
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-wg-verify") >= 0)
            {
                SceneManager.LoadSceneAsync(WorkshopScene);
                return;
            }
#endif
            fullscreen = PlayerPrefs.GetInt(fullscreenKey, Screen.fullScreen ? 1 : 0) != 0;
            if (PlayerPrefs.HasKey(fullscreenKey)) Screen.fullScreen = fullscreen;

            ui = new WorkshopPixelUI(transform, "eveningMenu", 10, integerScale: false);
            preview.Fit(ui.Scale);
            var frame = ui.Frame;
            var title = ui.Label(frame, "Wonder\nGlobes", 58, 46, 258, 107, 45, WorkshopPixelUI.paperColor);
            title.lineSpacing = .88f;

            view = WorkshopPixelUI.Rect(frame, "menuPage", 58, 165, 222, 152);
            group = view.gameObject.AddComponent<CanvasGroup>();
            fade = WorkshopPixelUI.Shade(ui.Canvas.transform, WorkshopPixelUI.inkColor);
            fade.transform.SetAsLastSibling();
            fade.gameObject.SetActive(false);
            Home();
        }

        private void Update()
        {
            if (ui == null) return;
            ui.Resize();
            preview.Fit(ui.Scale);
            group.alpha = Mathf.MoveTowards(group.alpha, 1, Time.unscaledDeltaTime * 7);
            if (!changingScene && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                back?.Invoke();
        }

        private void Clear(Action close)
        {
            foreach (Transform child in view)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            group.alpha = .5f;
            back = close;
        }

        private void Home()
        {
            Clear(null);
            bool hasSave = WorkshopProfile.HasSave;
            ui.Click(view, "Продолжить", 0, 0, 180, 29, hasSave ? WorkshopPixelUI.goldColor : WorkshopPixelUI.mistColor,
                () => StartGame(false), 18, textOnly: !hasSave).interactable = hasSave;
            ui.Click(view, "Новая игра", 0, 34, 180, 29, hasSave ? WorkshopPixelUI.paperColor : WorkshopPixelUI.goldColor,
                NewGame, 18, textOnly: hasSave);
            ui.Click(view, "Настройки", 0, 68, 180, 29, WorkshopPixelUI.paperColor, Settings, 18, textOnly: true);
            ui.Click(view, "Выход", 0, 102, 180, 29, WorkshopPixelUI.paperColor, Exit, 18, textOnly: true);
        }

        private void NewGame()
        {
            if (!WorkshopProfile.HasSave)
            {
                StartGame(true);
                return;
            }
            Clear(Home);
            ui.Panel(view, "newGameNote", 0, 0, 222, 140, WorkshopPixelUI.paperColor);
            ui.Label(view, "Начать заново?", 12, 9, 198, 27, 20, WorkshopPixelUI.inkColor);
            ui.Label(view, "Текущая смена и покупки\nбудут сброшены.", 12, 40, 198, 46, 15, WorkshopPixelUI.nightColor);
            ui.Click(view, "Да, начать", 12, 93, 105, 30, WorkshopPixelUI.goldColor, () => StartGame(true));
            ui.Click(view, "Назад", 125, 93, 84, 30, WorkshopPixelUI.mistColor, Home);
        }

        private void Settings()
        {
            Clear(Home);
            ui.Panel(view, "settingsPaper", 0, 0, 222, 118, WorkshopPixelUI.paperColor);
            ui.Label(view, "Настройки", 11, 7, 200, 30, 23, WorkshopPixelUI.inkColor);
            ui.Click(view, fullscreen ? "Полный экран" : "В окне", 12, 42, 196, 27, WorkshopPixelUI.tanColor, () =>
            {
                fullscreen = !fullscreen;
                Screen.fullScreen = fullscreen;
                PlayerPrefs.SetInt(fullscreenKey, fullscreen ? 1 : 0);
                PlayerPrefs.Save();
                Settings();
            });
            ui.Click(view, "Назад", 12, 80, 196, 27, WorkshopPixelUI.mistColor, Home);
        }

        private void StartGame(bool fresh)
        {
            if (changingScene || !WorkshopProfile.Open(fresh)) return;
            changingScene = true;
            preview.enabled = false;
            StartCoroutine(EnterWorkshop());
        }

        private IEnumerator EnterWorkshop()
        {
            fade.color = new Color(WorkshopPixelUI.inkColor.r, WorkshopPixelUI.inkColor.g, WorkshopPixelUI.inkColor.b, 0);
            fade.gameObject.SetActive(true);
            group.interactable = false;
            for (float elapsed = 0; elapsed < .22f; elapsed += Time.unscaledDeltaTime)
            {
                var color = fade.color;
                color.a = elapsed / .22f;
                fade.color = color;
                yield return null;
            }
            fade.color = WorkshopPixelUI.inkColor;
            SceneManager.LoadSceneAsync(WorkshopScene);
        }

        private static void Exit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
