using UnityEngine;
using UnityEngine.UI;
using static WonderGlobes.WorkshopPixelUI;

namespace WonderGlobes
{
    internal sealed class WorkshopDayScreen
    {
        private readonly WorkshopPixelUI ui;
        private readonly CanvasGroup cover;
        private readonly CanvasGroup outcome;
        private readonly Text title;
        private readonly Text totals;
        private readonly Button note;
        private readonly Button menu;
        private float introHold;
        private bool opening;

        internal bool Visible => ui.Canvas.gameObject.activeSelf;
        internal bool HoldingIntro => Visible && opening && introHold > 0f;

        internal WorkshopDayScreen(WorkshopGame game, System.Action nextDay, System.Action readNote)
        {
            ui = new WorkshopPixelUI(game.transform, "dayScreen", 30, false);
            Shade(ui.Canvas.transform, ColorOf("18243A"));
            cover = ui.Canvas.gameObject.AddComponent<CanvasGroup>();
            title = ui.Label(ui.Frame, "", 20, 144, 600, 72, 35, paperColor, TextAnchor.MiddleCenter);

            var content = Rect(ui.Frame, "dayOutcome", 0, 0, 640, 360);
            outcome = content.gameObject.AddComponent<CanvasGroup>();
            totals = ui.Label(content, "", 24, 137, 592, 29, 17, mistColor, TextAnchor.MiddleCenter);
            ui.Click(content, "Следующий день", 217, 193, 206, 35, goldColor, nextDay, 17);
            note = ui.Click(content, "Записка мастера", 108, 247, 209, 31, paperColor, readNote, 15, textOnly: true);
            menu = ui.Click(content, "В главное меню", 325, 247, 206, 31, mistColor, game.ReturnToMainMenu, 15, textOnly: true);
            menu.interactable = Application.CanStreamedLevelBeLoaded(WorkshopMenu.SceneName);
            note.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleCenter;
            menu.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleCenter;
            Hide();
        }

        internal void ShowIntro(int day)
        {
            opening = true;
            introHold = .9f;
            cover.alpha = 1f;
            cover.interactable = false;
            title.rectTransform.anchoredPosition = new Vector2(20, -144);
            title.text = $"День {day}";
            outcome.gameObject.SetActive(false);
            ui.Canvas.gameObject.SetActive(true);
        }

        internal void ShowEnd(int orders, int earnings, bool hasNote, bool fade)
        {
            opening = false;
            cover.alpha = fade ? 0f : 1f;
            cover.interactable = !fade;
            title.rectTransform.anchoredPosition = new Vector2(20, -64);
            title.text = "День завершён";
            totals.text = $"Заказы  {orders}     Выручка  {earnings}";
            note.gameObject.SetActive(hasNote);
            ((RectTransform)menu.transform).anchoredPosition = new Vector2(hasNote ? 325 : 217, -247);
            outcome.gameObject.SetActive(true);
            ui.Canvas.gameObject.SetActive(true);
        }

        internal void Hide() => ui.Canvas.gameObject.SetActive(false);

        internal void Tick(float seconds)
        {
            if (!Visible) return;
            ui.Resize();
            seconds = Mathf.Min(seconds, .05f);
            if (opening && introHold > 0f)
            {
                introHold -= seconds;
                return;
            }
            cover.alpha = Mathf.MoveTowards(cover.alpha, opening ? 0f : 1f, seconds * (opening ? 2.3f : 1.7f));
            if (opening && cover.alpha == 0f) Hide();
            else if (!opening) cover.interactable = cover.alpha == 1f;
        }
    }
}
