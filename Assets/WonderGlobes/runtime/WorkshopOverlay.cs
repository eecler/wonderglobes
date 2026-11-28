using UnityEngine;
using UnityEngine.InputSystem;

namespace WonderGlobes
{
    public sealed class WorkshopOverlay : MonoBehaviour
    {
        public WorkshopGame game;
        public Font bodyFont;

        private GUIStyle title;
        private GUIStyle prose;
        private GUIStyle command;
        private GUIStyle hint;
        private Texture2D leftMouse;
        private Texture2D rightMouse;
        private Texture2D wheelMouse;
        private static readonly Color inkColor = new(.049f, .040f, .032f, .96f);
        private static readonly Color ivoryColor = new(.98f, .92f, .81f);

        private float Scale => Mathf.Max(.01f, Mathf.Min(Screen.height / 720f, Screen.width / 880f));
        private float Width => Screen.width / Scale;
        private float Height => Screen.height / Scale;
        private Rect Card => new((Width - 526f) / 2f, Height - 136f, 526f, 118f);

        public Vector2 Center(Control control)
        {
            var point = Bounds(control).center * Scale;
            point.y = Screen.height - point.y;
            return point;
        }

        private Rect Bounds(Control action) => action switch
        {
            Control.Proceed => new Rect(Card.xMax - 245f, Card.yMax - 36f, 222f, 27f),
            Control.Clarify => new Rect(Card.x + 20f, Card.yMax - 36f, 115f, 27f),
            Control.Back => new Rect(Card.x + 20f, Card.yMax - 36f, 115f, 27f),
            Control.Return => new Rect(28f, Height - 53f, 131f, 31f),
            Control.Remove => new Rect(165f, Height - 53f, 147f, 31f),
            Control.Open => new Rect(Width - 154f, Height - 53f, 126f, 31f),
            Control.Handoff or Control.Stock => new Rect(Width - 164f, Height - 53f, 136f, 31f),
            Control.Leave => new Rect(28f, Height - 53f, 131f, 31f),
            Control.Restart => new Rect(Width - 118f, 19f, 94f, 27f),
            Control.Note => new Rect(Width - 241f, 19f, 115f, 27f),
            _ => default
        };

        public Control At(Vector2 screenPoint)
        {
            var point = new Vector2(screenPoint.x, Screen.height - screenPoint.y) / Scale;
            if (game.Working && !game.FinalGuestReply && Bounds(Control.Note).Contains(point)) return Control.Note;
            if (game.ReadingNote) return Bounds(Control.Return).Contains(point) ? Control.Return : Control.None;
            if (game.Dialogue != Dialogue.None)
            {
                if (game.CanClarify && Bounds(Control.Clarify).Contains(point)) return Control.Clarify;
                if (!game.FinalGuestReply && Bounds(Control.Proceed).Contains(point)) return Control.Proceed;
                if (game.Dialogue == Dialogue.Restart && Bounds(Control.Back).Contains(point)) return Control.Back;
                return Control.None;
            }
            if (game.Working && !game.ShiftEnded && Bounds(Control.Restart).Contains(point)) return Control.Restart;
            if (game.Held != null && Bounds(Control.Return).Contains(point)) return Control.Return;
            if (game.CanRemove && Bounds(Control.Remove).Contains(point)) return Control.Remove;
            if (game.CanFaceStock && Bounds(Control.Stock).Contains(point)) return Control.Stock;
            if (game.CanHandoff && Bounds(Control.Handoff).Contains(point)) return Control.Handoff;
            if (game.CanLeave && Bounds(Control.Leave).Contains(point)) return Control.Leave;
            if (game.CanOpen && Bounds(Control.Open).Contains(point)) return Control.Open;
            return Control.None;
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || game.TabletInUse || game.DayScreenVisible) return;
            if (title == null || title.fontSize == 0) SetType();
            var matrix = GUI.matrix;
            var color = GUI.color;
            GUI.color = Color.white;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f)) * matrix;
            var mouse = Mouse.current;
            var hot = mouse == null ? Control.None : At(mouse.position.ReadValue());

            if (game.Working && !game.FinalGuestReply) Button(Control.Note, "Подсказка", hot);
            if (game.ReadingNote)
                Button(Control.Return, "Положить", hot);
            else if (game.Dialogue != Dialogue.None)
            {
                var card = Card;
                Fill(card, inkColor);
                GUI.Label(new Rect(card.x + 16f, card.y + 6f, card.width - 32f, 20f), game.Speaker, title);
                GUI.Label(new Rect(card.x + 16f, card.y + 27f, card.width - 32f, 58f), game.DialogueText, prose);
                if (!game.FinalGuestReply) Button(Control.Proceed, game.ProceedLabel, hot);
                if (game.CanClarify) Button(Control.Clarify, "Уточнить", hot);
                if (game.Dialogue == Dialogue.Restart)
                    Button(Control.Back, "Продолжить", hot);
            }
            else
            {
                if (game.Working && !game.ShiftEnded) Button(Control.Restart, "Ресет", hot);
                string text = game.Hint;
                if (!string.IsNullOrEmpty(text))
                {
                    Texture2D icon = text.Contains("ЛКМ") ? leftMouse : text.Contains("ПКМ") ? rightMouse :
                        text.Contains("колесо") ? wheelMouse : null;
                    float width = Mathf.Min(hint.CalcSize(new GUIContent(text)).x + (icon != null ? 55f : 27f), Width - 60f);
                    float y = Height - (game.Held != null || game.CanOpen ? 90f : 52f);
                    var strip = new Rect((Width - width) / 2f, y, width, 30f);
                    Fill(strip, inkColor);
                    if (icon != null)
                    {
                        GUI.DrawTexture(new Rect(strip.x + 5f, strip.y + 3f, 24f, 24f), icon, ScaleMode.ScaleToFit);
                        GUI.Label(new Rect(strip.x + 29f, strip.y, strip.width - 29f, strip.height), text, hint);
                    }
                    else GUI.Label(strip, text, hint);
                }
                if (game.Held != null) Button(Control.Return, "Вернуть", hot);
                if (game.CanRemove) Button(Control.Remove,
                    game.Held.Part.slot == Slot.Light ? "Убрать свет" :
                    game.Held.Part.slot == Slot.Filling ? "Вытряхнуть смесь" : "Убрать на полку", hot);
                if (game.CanFaceStock) Button(Control.Stock, "К запасам", hot);
                if (game.CanHandoff) Button(Control.Handoff, game.HandoffLabel, hot);
                if (game.CanLeave) Button(Control.Leave, "Отойти", hot);
                if (game.CanOpen) Button(Control.Open, "Снять купол", hot);
                DrawHover();
            }
            GUI.matrix = matrix;
            GUI.color = color;
        }

        private void DrawHover()
        {
            string text = game.HoverLabel;
            if (string.IsNullOrEmpty(text)) return;
            var point = game.PointerPosition / Scale;
            float width = Mathf.Min(hint.CalcSize(new GUIContent(text)).x + 22f, Width - 16f);
            float x = Mathf.Clamp(point.x + 15f, 8f, Width - width - 8f);
            float y = Mathf.Clamp(Height - point.y - 36f, 8f, Height - 76f);
            var rect = new Rect(x, y, width, 28f);
            Fill(rect, inkColor);
            GUI.Label(rect, text, hint);
        }

        private void SetType()
        {
            leftMouse = Resources.Load<Texture2D>("mouseLeft");
            rightMouse = Resources.Load<Texture2D>("mouseRight");
            wheelMouse = Resources.Load<Texture2D>("mouseWheel");
            command = new GUIStyle(GUI.skin.label);
            command.font = bodyFont;
            command.fontSize = 15;
            command.alignment = TextAnchor.MiddleCenter;
            command.normal.textColor = ivoryColor;
            title = new GUIStyle(command);
            title.fontSize = 16;
            title.fontStyle = FontStyle.Bold;
            title.alignment = TextAnchor.MiddleLeft;
            prose = new GUIStyle(command);
            prose.fontSize = 16;
            prose.wordWrap = true;
            prose.alignment = TextAnchor.UpperLeft;
            hint = new GUIStyle(command);
            hint.fontSize = 17;
        }

        private void Button(Control control, string text, Control hover)
        {
            var rect = Bounds(control);
            Fill(rect, hover == control ? new Color(.23f, .20f, .16f, .98f) : inkColor);
            GUI.Label(rect, text, command);
        }

        private static void Fill(Rect rect, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
