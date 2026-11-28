using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static WonderGlobes.WorkshopPixelUI;

namespace WonderGlobes
{
    public sealed class WorkshopTablet : MonoBehaviour
    {
        public Transform focus;
        public WorkshopTarget target;
        public WorkshopDecoration[] decorations;

        private enum Screen { Home, Workshop, Reviews, Achievements, Wallet, Shop }

        private static readonly string[] appNames =
            { "Мастерская", "Отзывы", "Достижения", "Кошелёк", "Магазин" };
        private static readonly string[] appIcons = { "home", "review", "medal", "coin", "bag" };
        private static readonly Color[] appColors = { fernColor, tanColor, goldColor, mistColor, roseColor };
        private static readonly Color shellColor = ColorOf("4B6971");
        private static readonly Color screenColor = ColorOf("27374C");

        private WorkshopGame game;
        private WorkshopProfile profile;
        private WorkshopPixelUI ui;
        private WorkshopPixelUI hud;
        private RectTransform frame;
        private RectTransform page;
        private CanvasGroup system;
        private CanvasGroup sheet;
        private Image dimmer;
        private Image purchaseSpark;
        private Button homeKey;
        private Text caption;
        private Text timeLabel;
        private Text dayLabel;
        private Text cashLabel;
        private Text hudTime;
        private Text hudDay;
        private Text hudCash;
        private Screen screen;
        private int product;
        private int pageIndex;
        private float showAt;
        private float purchaseUntil;
        private bool requested;

        internal bool IsOpen => ui != null && ui.Canvas.gameObject.activeSelf;

        internal void Initialize(WorkshopGame workshop)
        {
            game = workshop;
            profile = game.Profile;
            RefreshDecorations();
            BuildHud();
            profile.Changed += RefreshStatus;
            RefreshStatus();
        }

        private void OnDestroy()
        {
            if (profile != null) profile.Changed -= RefreshStatus;
        }

        internal void Open()
        {
            requested = true;
            showAt = Time.unscaledTime + .30f;
        }

        internal void Dismiss()
        {
            requested = false;
            if (ui != null) ui.Canvas.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (hud != null)
            {
                bool visible = game.Working && !game.TabletInUse && !game.DayScreenVisible;
                if (hud.Canvas.gameObject.activeSelf != visible) hud.Canvas.gameObject.SetActive(visible);
                if (visible) hud.Resize();
            }
            if (!requested) return;
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                Close();
                return;
            }
            if (Time.unscaledTime < showAt) return;
            if (!IsOpen) Show();
            ui.Resize();
            system.alpha = Mathf.MoveTowards(system.alpha, 1f, Time.unscaledDeltaTime * 7f);
            sheet.alpha = Mathf.MoveTowards(sheet.alpha, 1f, Time.unscaledDeltaTime * 8f);
            frame.anchoredPosition = new Vector2(14, -9 - Mathf.Round((1f - system.alpha) * 7f));
            dimmer.color = new Color(.055f, .059f, .087f, system.alpha * .48f);
            system.interactable = system.alpha > .77f && !game.Busy;
            if (purchaseSpark == null) return;
            float remain = Mathf.Clamp01((purchaseUntil - Time.unscaledTime) / .6f);
            purchaseSpark.color = new Color(1, 1, 1, remain);
        }

        private void Show()
        {
            if (ui == null) Build();
            ui.Canvas.gameObject.SetActive(true);
            system.alpha = 0;
            system.interactable = false;
            SwitchTo(Screen.Home);
        }

        private void Close()
        {
            Dismiss();
            game.CloseTablet();
        }

        private void BuildHud()
        {
            hud = new WorkshopPixelUI(transform, "workshopHUD", 5, false, .78f);
            var strip = Rect(hud.Canvas.transform, "statusStrip", 10, 9, 191, 24);
            hud.Panel(strip, "statusShadow", 0, 2, 191, 24, inkColor);
            hud.Panel(strip, "statusFrame", 0, 0, 191, 24, shellColor);
            hud.Panel(strip, "statusDisplay", 2, 2, 187, 20, screenColor);
            Block(strip, "divider", 61, 6, 1, 12, denimColor);
            Block(strip, "divider", 140, 6, 1, 12, denimColor);
            hudTime = Status(hud, strip, "clock", 5, 0, 40, 24, 13);
            hudDay = Status(hud, strip, "calendar", 66, 0, 56, 24, 13);
            hudCash = Status(hud, strip, "coin", 145, 0, 28, 24, 13);
            Destroy(hud.Canvas.GetComponent<GraphicRaycaster>());
        }

        private void Build()
        {
            ui = new WorkshopPixelUI(transform, "tabletUI", 20, false);
            dimmer = Shade(ui.Canvas.transform, Color.clear);
            frame = Rect(ui.Frame, "tabletFrame", 14, 9, 612, 342);
            system = frame.gameObject.AddComponent<CanvasGroup>();

            ui.Panel(frame, "caseShadow", 0, 5, 612, 337, inkColor);
            ui.Panel(frame, "plasticShell", 0, 0, 612, 337, nightColor);
            ui.Panel(frame, "mouldedEdge", 3, 3, 606, 329, shellColor);
            Block(frame, "topCrease", 13, 5, 586, 1, mistColor);
            Block(frame, "bottomCrease", 13, 330, 586, 1, inkColor);
            ui.Panel(frame, "displayGasket", 9, 9, 594, 293, inkColor);
            ui.Panel(frame, "display", 12, 12, 588, 287, paperColor);

            Block(frame, "statusBar", 14, 14, 584, 33, screenColor);
            caption = ui.Label(frame, "", 25, 14, 248, 33, 18, paperColor, TextAnchor.MiddleLeft);
            timeLabel = Status(ui, frame, "clock", 335, 14, 62, 33, 17);
            dayLabel = Status(ui, frame, "calendar", 428, 14, 66, 33, 17);
            cashLabel = Status(ui, frame, "coin", 524, 14, 49, 33, 17);

            page = Rect(frame, "appScreen", 22, 54, 568, 235);
            sheet = page.gameObject.AddComponent<CanvasGroup>();

            ui.Click(frame, "В главное меню", 22, 308, 145, 23, mistColor, game.ReturnToMainMenu, 14)
                .interactable = Application.CanStreamedLevelBeLoaded(WorkshopMenu.SceneName);
            homeKey = ui.Click(frame, "Домой", 250, 305, 112, 26, tanColor,
                () => SwitchTo(Screen.Home), 16, "home");
            for (int i = 0; i < 7; i++)
                Block(frame, "speakerSlot", 409 + i * 5, 316, 2, 5, inkColor);
            Block(frame, "powerLight", 445, 316, 5, 5, fernColor);
            ui.Click(frame, "Закрыть  ×", 466, 308, 124, 23, goldColor, Close, 15);
        }

        private static Text Status(WorkshopPixelUI pixel, Transform parent, string icon, int x, int y,
            int width, int height, int fontSize)
        {
            Art(parent, icon, x, y + (height - 16) / 2, 16, 16);
            var label = pixel.Label(parent, "", x + 17, y, width, height, fontSize, paperColor, TextAnchor.MiddleLeft);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = fontSize - 4;
            label.resizeTextMaxSize = fontSize;
            return label;
        }

        private void RefreshStatus()
        {
            RefreshClock();
            string day = $"День {profile.day}";
            string cash = profile.Balance.ToString();
            hudDay.text = day;
            hudCash.text = cash;
            if (ui == null) return;
            dayLabel.text = day;
            cashLabel.text = cash;
        }

        internal void RefreshClock()
        {
            string clock = profile.Clock;
            hudTime.text = clock;
            if (timeLabel != null) timeLabel.text = clock;
        }

        private void SwitchTo(Screen next)
        {
            screen = next;
            pageIndex = 0;
            purchaseUntil = 0;
            homeKey.gameObject.SetActive(screen != Screen.Home);
            caption.text = screen == Screen.Home ? "Главная" : appNames[(int)screen - 1];
            RefreshStatus();
            Draw();
        }

        private void Draw(bool animate = true)
        {
            Clear(page);
            sheet.alpha = animate ? .7f : 1;
            var paper = Art(page, "paper", 0, 0, 568, 235);
            paper.type = Image.Type.Tiled;
            switch (screen)
            {
                case Screen.Home: Home(); break;
                case Screen.Workshop: Journal(); break;
                case Screen.Reviews: Reviews(); break;
                case Screen.Achievements: Achievements(); break;
                case Screen.Wallet: Wallet(); break;
                case Screen.Shop: Shop(); break;
            }
        }

        private void Home()
        {
            ui.Panel(page, "launcherBackground", 0, 0, 568, 235, screenColor);
            for (int i = 0; i < appNames.Length; i++)
            {
                var app = (Screen)(i + 1);
                int x = 50 + i % 3 * 156;
                int y = 19 + i / 3 * 105;
                ui.Click(page, appNames[i], x, y, 156, 91, appColors[i],
                    () => SwitchTo(app), 16, appIcons[i], appTile: true);
            }
        }

        private void Journal()
        {
            ui.Panel(page, "orderNote", 8, 8, 345, 218, paperColor);
            if (game.Working && !game.ShiftEnded)
            {
                ui.Label(page, "Текущий заказ", 24, 22, 308, 28, 22, inkColor);
                Portrait(game.CurrentPortrait, 24, 73, 56);
                ui.Label(page, game.Current.visitor, 95, 73, 242, 26, 20, inkColor);
                ui.Label(page, game.Current.title, 95, 103, 234, 44, 19, nightColor);
                ui.Label(page, game.HasActiveOrder ? "Заказ в работе." : "Гость ждёт у окна.",
                    24, 167, 298, 36, 17, nightColor);
            }
            else
            {
                Art(page, "home", 22, 22, 48, 48);
                ui.Label(page, game.ShiftEnded ? "Все заказы готовы" : "Окно закрыто", 85, 28, 250, 50, 24, inkColor);
                ui.Label(page, game.ShiftEnded ? "Загляните в записку прежнего мастера на столе."
                    : "Мастерская откроется на следующий день.",
                    24, 98, 295, 100, 19, nightColor);
            }

            ui.Panel(page, "orderCount", 367, 8, 193, 218, mistColor);
            Art(page, "globe", 438, 34, 50, 50);
            ui.Label(page, $"{profile.OrdersToday} / {game.catalog.wishes.Length}", 379, 98, 169, 45, 35, inkColor, TextAnchor.MiddleCenter);
            ui.Label(page, "Шаров за день", 379, 154, 169, 30, 18, nightColor, TextAnchor.MiddleCenter);
        }

        private void Reviews()
        {
            var reviews = profile.ledger.Where(item => item.rating > 0).Reverse().ToArray();
            ui.Label(page, "Письма от гостей", 12, 6, 535, 28, 24, inkColor);
            if (reviews.Length == 0)
            {
                ui.Panel(page, "emptyLetter", 12, 53, 544, 112, paperColor);
                Art(page, "review", 28, 80, 48, 48);
                ui.Label(page, "Первый отзыв появится после принятого заказа.", 93, 84, 437, 62, 20, nightColor);
                return;
            }

            var review = reviews[pageIndex];
            ui.Panel(page, "guestLetter", 12, 45, 544, 148, paperColor);
            Portrait(game.catalog.wishes.FirstOrDefault(wish => wish.visitor == review.visitor)?.portrait, 29, 65, 62);
            ui.Label(page, review.visitor, 108, 63, 282, 27, 21, inkColor);
            ui.Label(page, $"День {review.day}", 418, 63, 121, 27, 16, nightColor, TextAnchor.MiddleRight);
            Block(page, "letterRule", 108, 95, 431, 1, tanColor);
            ui.Label(page, review.message, 108, 107, 428, 77, 17, inkColor);
            Pager(reviews.Length, 1, 204, 12);
        }

        private void Portrait(Sprite portrait, int x, int y, int size)
        {
            ui.Panel(page, "portraitMat", x, y, size, size, mistColor);
            if (portrait == null) return;
            var image = Block(page, "guestPortrait", x + 4, y + 4, size - 8, size - 8, Color.white);
            image.sprite = portrait;
            image.preserveAspect = true;
        }

        private void Achievements()
        {
            ui.Label(page, "Альбом мастерской", 12, 6, 544, 31, 24, inkColor);
            Badge(12, 47, "globe", "Первый снежный шар", "Сдать первый заказ", profile.Completed, 1, mistColor);
            Badge(291, 47, "calendar", "Первая смена", "Отработать день", profile.dayState == WorkshopDay.Closed ? profile.day : profile.day - 1, 1, tanColor);
            Badge(12, 137, "review", "Десять заказов", "Сдать десять заказов", profile.Completed, 10, fernColor);
            Badge(291, 137, "bag", "Своё место", "Купить украшение", profile.ledger.Count(item => item.amount < 0), 1, goldColor);
        }

        private void Badge(int x, int y, string icon, string title, string detail, int progress, int goal, Color tint)
        {
            bool earned = progress >= goal;
            ui.Panel(page, title, x, y, 265, 79, earned ? tint : paperColor);
            Art(page, earned ? icon : "lock", x + 8, y + 19, 36, 36);
            ui.Label(page, title, x + 50, y + 9, 209, 23, 16, inkColor);
            ui.Label(page, detail, x + 50, y + 34, 207, 20, 14, nightColor);
            ui.Label(page, earned ? "Получено" : $"{progress} из {goal}", x + 50, y + 55, 207, 20, 14, inkColor);
        }

        private void Wallet()
        {
            ui.Panel(page, "coinPocket", 9, 8, 161, 218, shellColor);
            Art(page, "coin", 68, 28, 44, 44);
            ui.Label(page, "В кошельке", 14, 81, 151, 24, 18, paperColor, TextAnchor.MiddleCenter);
            ui.Label(page, profile.Balance.ToString(), 14, 108, 151, 47, 38, paperColor, TextAnchor.MiddleCenter);
            int income = profile.ledger.Where(item => item.amount > 0).Sum(item => item.amount);
            int spending = -profile.ledger.Where(item => item.amount < 0).Sum(item => item.amount);
            ui.Label(page, $"Доход  {income}\nПокупки  {spending}", 14, 164, 151, 48, 16, paperColor, TextAnchor.UpperCenter);
            ui.Label(page, "История операций", 187, 10, 352, 29, 23, inkColor);
            if (profile.ledger.Count == 0)
                ui.Label(page, "Записей пока нет.", 187, 53, 350, 28, 18, nightColor);
            for (int i = 0; i < 4; i++)
            {
                int index = profile.ledger.Count - 1 - pageIndex * 4 - i;
                if (index < 0) break;
                var entry = profile.ledger[index];
                int y = 46 + i * 36;
                ui.Panel(page, "ledgerLine", 181, y, 376, 31, i % 2 == 0 ? paperColor : tanColor);
                ui.Label(page, $"Д{entry.day}", 188, y, 37, 31, 15, nightColor, TextAnchor.MiddleLeft);
                ui.Label(page, entry.title, 235, y, 250, 31, 17, inkColor, TextAnchor.MiddleLeft);
                ui.Label(page, $"{entry.amount:+0;-0}", 484, y, 60, 31, 17, inkColor, TextAnchor.MiddleRight);
            }
            Pager(profile.ledger.Count, 4, 196, 181);
        }

        private void Pager(int count, int pageSize, int y, int x)
        {
            int pages = Mathf.CeilToInt((float)count / pageSize);
            if (pages <= 1) return;
            var prev = ui.Click(page, "‹", x, y, 32, 24, mistColor, () => { pageIndex--; Draw(); });
            var next = ui.Click(page, "›", x + 110, y, 32, 24, mistColor, () => { pageIndex++; Draw(); });
            prev.interactable = pageIndex > 0;
            next.interactable = pageIndex + 1 < pages;
            ui.Label(page, $"{pageIndex + 1} / {pages}", x + 36, y, 70, 24, 16, inkColor, TextAnchor.MiddleCenter);
        }

        private void Shop()
        {
            ui.Label(page, "Украшения", 12, 9, 193, 30, 23, inkColor);
            for (int i = 0; i < decorations.Length; i++)
            {
                int item = i;
                ui.Click(page, decorations[i].category, 12, 48 + i * 35, 190, 29,
                    i == product ? fernColor : tanColor, () => { product = item; Draw(); }, 14, decorations[i].icon);
            }
            var decoration = decorations[product];
            bool owned = profile.Owns(decoration.id);
            bool affordable = profile.Balance >= decoration.price;
            ui.Panel(page, "decorationDetail", 207, 9, 351, 216, nightColor);
            ui.Panel(page, "decorationPaper", 211, 13, 343, 208, paperColor);
            ui.Panel(page, "sampleMount", 223, 35, 122, 124, shellColor);
            Art(page, decoration.icon, 244, 56, 80, 80);
            ui.Label(page, decoration.title, 358, 37, 183, 60, 23, inkColor);
            Art(page, "coin", 359, 117, 19, 19);
            ui.Label(page, $"{decoration.price} монет", 386, 115, 151, 23, 18, inkColor);
            string state = owned ? "Куплено" : affordable ? "Купить" : "Недостаточно монет";
            ui.Click(page, state, 349, 169, 195, 33, owned ? fernColor : goldColor, () => Buy(decoration), 14)
                .interactable = !owned && affordable;
            if (owned)
                ui.Label(page, "В мастерской", 223, 174, 122, 25, 15, nightColor, TextAnchor.MiddleCenter);
            if (purchaseUntil > Time.unscaledTime)
                purchaseSpark = Art(page, "spark", 505, 152, 32, 32);
        }

        private void Buy(WorkshopDecoration decoration)
        {
            if (!profile.Buy(decoration)) return;
            RefreshDecorations();
            purchaseUntil = Time.unscaledTime + .6f;
            Draw(false);
        }

        private void RefreshDecorations()
        {
            foreach (var decoration in decorations)
                decoration.placement.SetActive(profile.Owns(decoration.id));
        }

        private static void Clear(Transform parent)
        {
            foreach (Transform child in parent)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }
    }
}
