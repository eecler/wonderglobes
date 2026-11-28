using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace WonderGlobes
{
    internal sealed class WorkshopPixelUI
    {
        internal static readonly Color inkColor = ColorOf("222A40");
        internal static readonly Color nightColor = ColorOf("333F59");
        internal static readonly Color denimColor = ColorOf("647C95");
        internal static readonly Color mistColor = ColorOf("ABBFCD");
        internal static readonly Color fernColor = ColorOf("B3BE9C");
        internal static readonly Color paperColor = ColorOf("F5E8C8");
        internal static readonly Color tanColor = ColorOf("E4CCA6");
        internal static readonly Color goldColor = ColorOf("F0B77C");
        internal static readonly Color roseColor = ColorOf("C78373");

        private readonly CanvasScaler scaler;
        private readonly Font font;
        private readonly Sprite plate;
        private readonly bool integerScale;
        private readonly float scaleMultiplier;
        private int width;
        private int height;
        internal Canvas Canvas { get; }
        internal RectTransform Frame { get; }

        internal WorkshopPixelUI(Transform parent, string name, int sorting,
            bool integerScale = true, float scaleMultiplier = 1f)
        {
            this.integerScale = integerScale;
            this.scaleMultiplier = scaleMultiplier;
            font = Resources.Load<Font>("workshopUI/PixeloidSans");
            plate = Resources.Load<Sprite>("workshopUI/plate");
            var root = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(parent, false);
            Canvas = root.GetComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder = sorting;
            Canvas.pixelPerfect = true;
            scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            Frame = Rect(root.transform, "uiFrame", 0, 0, 640, 360);
            Frame.anchorMin = Frame.anchorMax = Frame.pivot = new Vector2(.5f, .5f);
            Frame.anchoredPosition = Vector2.zero;
            Resize();
            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                var events = new GameObject("mouseInput", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(parent, false);
                events.GetComponent<EventSystem>().sendNavigationEvents = false;
            }
        }

        internal void Resize()
        {
            if (width == Screen.width && height == Screen.height) return;
            width = Screen.width;
            height = Screen.height;
            float fit = Mathf.Min(width / 640f, height / 360f);
            scaler.scaleFactor = (integerScale && fit >= 1f ? Mathf.Floor(fit) : fit) * scaleMultiplier;
        }

        internal float Scale => scaler.scaleFactor;

        internal static Color ColorOf(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var color);
            return color;
        }

        internal static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        internal Image Panel(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var image = Block(parent, name, x, y, w, h, color);
            image.sprite = plate;
            image.type = Image.Type.Sliced;
            return image;
        }

        internal static Image Block(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var image = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        internal static Image Art(Transform parent, string asset, float x, float y, float w, float h)
        {
            var image = Block(parent, asset, x, y, w, h, Color.white);
            image.sprite = Resources.Load<Sprite>("workshopUI/" + asset);
            image.enabled = image.sprite != null;
            return image;
        }

        internal Text Label(Transform parent, string value, float x, float y, float w, float h,
            int size, Color color, TextAnchor anchor = TextAnchor.UpperLeft)
        {
            var label = Rect(parent, value, x, y, w, h).gameObject.AddComponent<Text>();
            label.font = font;
            label.text = value;
            label.fontSize = size;
            label.color = color;
            label.alignment = anchor;
            label.lineSpacing = 1f;
            label.raycastTarget = false;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }

        internal Button Click(Transform parent, string value, float x, float y, float w, float h,
            Color color, Action action, int fontSize = 16, string icon = null, bool textOnly = false, bool appTile = false)
        {
            var rect = Rect(parent, value, x, y, w, h);
            float iconX = Mathf.Floor((w - 58) * .5f);
            if (appTile)
            {
                Block(rect, "buttonHitArea", 0, 0, w, h, Color.clear).raycastTarget = true;
                Panel(rect, "buttonShadow", iconX, 4, 58, 58, inkColor);
            }
            else if (!textOnly) Panel(rect, "buttonShadow", 0, 2, w, h, inkColor);
            var face = appTile ? Panel(rect, "appIconTile", iconX, 1, 58, 58, color)
                : textOnly ? Block(rect, "buttonHitArea", 0, 0, w, h, Color.clear)
                : Panel(rect, "buttonFace", 0, 0, w, h, color);
            face.raycastTarget = true;
            var key = rect.gameObject.AddComponent<Button>();
            key.navigation = new Navigation { mode = Navigation.Mode.None };
            key.colors = new ColorBlock
            {
                normalColor = appTile ? new Color(.95f, .95f, .95f) : Color.white,
                highlightedColor = appTile ? Color.white : new Color(1.13f, 1.13f, 1.13f),
                pressedColor = new Color(.8f, .79f, .76f),
                selectedColor = Color.white,
                disabledColor = textOnly ? new Color(.5f, .54f, .6f) : new Color(.62f, .66f, .71f),
                colorMultiplier = 1f,
                fadeDuration = .075f
            };
            if (!textOnly) Block(face.transform, "Top highlight", 5, 3, (appTile ? 58 : w) - 10, 1, new Color(1, 1, 1, .31f));
            if (appTile) Art(face.transform, icon, 8, 8, 42, 42);
            else if (icon != null) Art(face.transform, icon, 8, Mathf.Floor((h - 16) * .5f), 16, 16);
            float inset = appTile ? 4 : icon == null ? (textOnly ? 9 : 2) : 28;
            var label = Label(appTile ? rect : face.transform, value, inset, appTile ? 64 : 0, w - inset - 4,
                appTile ? h - 64 : h - 1, fontSize, appTile ? paperColor : textOnly ? color : inkColor,
                appTile || icon == null && !textOnly ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft);
            key.targetGraphic = textOnly ? label : face;
            key.onClick.AddListener(() => action());
            return key;
        }

        internal static Image Shade(Transform parent, Color color)
        {
            var shade = Block(parent, "Shade", 0, 0, 0, 0, color);
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
            shade.transform.SetAsFirstSibling();
            shade.raycastTarget = true;
            return shade;
        }
    }
}
