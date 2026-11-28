using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WonderGlobes
{
    public enum Dialogue { None, Request, Amendment, Retry, Thanks, Restart, Introduction }
    public enum Control { None, Proceed, Back, Return, Remove, Open, Restart, Handoff, Leave, Clarify, Stock, Note }
    public enum CameraState { SeatedLook, StationFocus, HeldInspect, CraftOverhead, GlobeInspect, TabletFocus }

    public sealed partial class WorkshopGame : MonoBehaviour
    {
        public WorkshopCatalog catalog;
        public Camera eyes;
        public Transform roomView;
        public Transform benchView;
        public Transform windowView;
        public Transform storageView;
        public Transform toolsView;
        public Transform globeView;
        public Transform staging;
        [SerializeField, Min(.1f)] private float cameraEase = .48f;
        [SerializeField, Min(.05f)] private float lookSensitivity = .24f;
        [SerializeField, Min(.05f)] private float inspectionScale = .40f;
        public Transform[] shelf;
        public WorkshopTarget[] sockets;
        public WorkshopTarget notebook;
        public WorkshopTarget dome;
        public WorkshopTarget globe;
        public WorkshopTarget tray;
        public Transform domeSeat;
        public TextMesh pageTitle;
        public TextMesh pageNote;
        public TextMesh pageUpdate;
        public WorkshopTarget visitor;
        public Renderer ground;
        public Material grainMaterial;
        public Light globeLight;
        public WorkshopOverlay overlay;
        public WorkshopTablet tablet;

        private readonly Dictionary<Part, WorkshopTarget> pieces = new();
        private MaterialPropertyBlock appearance;
        private WorkshopTarget held;
        private WorkshopTarget hover;
        private WorkshopTarget pressedTarget;
        private Transform view;
        private CameraState cameraState;
        private Quaternion seatedRotation;
        private float yaw;
        private float pitch;
        private Vector2 rightStart;
        private Vector2 rightLast;
        private bool rightTracking;
        private bool rightDragged;
        private bool staged;
        private Quaternion heldRotation;
        private Quaternion pickedRotation;
        private Vector2 pressPosition;
        private Vector2 lastPosition;
        private Control pressedControl;
        private Dialogue beforeRestart;
        private OrderResult result;
        private bool pressed;
        private bool dragged;
        private bool busy;
        private bool greeted;
        private bool shiftEnded;
        private float tipUntil;
        private float viewUntil;
        private float visitorAt;
        private Vector3 visitorHome;
        private string tip;

        private const int openingOrder = -1;
        public int OrderIndex { get; private set; }
        private bool HasOpeningWish => !string.IsNullOrWhiteSpace(catalog.openingWish?.request);
        internal bool IsOpeningOrder => OrderIndex == openingOrder;
        public bool Revised { get; private set; }
        public Dialogue Dialogue { get; private set; }
        public Wish Current => IsOpeningOrder ? catalog.openingWish : catalog.wishes[OrderIndex];
        public GlobeAssembly Assembly { get; } = new();
        public WorkshopTarget Held => ReadingNote ? notebook : held;
        public bool ReadingNote { get; private set; }
        public bool Busy => busy || Time.unscaledTime < viewUntil;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || WG_CAPTURE
        internal bool ExternalPointer { get; set; }
#endif
        public bool CanRemove => !pouring && held != null && held.Part != null && Assembly[held.Part.slot] == held.Part &&
            Assembly.CanRemove(held.Part.slot);
        public CameraState ViewState => ReadingNote ? CameraState.HeldInspect : cameraState;
        public bool ShiftEnded => shiftEnded;
        public bool CanClarify => Dialogue == Dialogue.Request && !Revised && !string.IsNullOrEmpty(Current.clarification);
        public bool IsOverhead => view == benchView;
        public bool CanLeave => held == null && cameraState != CameraState.SeatedLook;
        public bool CanFaceStock => held == null && IsOverhead && !Assembly.Closed && !shiftEnded;
        public bool CanHandoff => held == globe ? view != windowView : held != null && !staged;
        public string HandoffLabel => held == globe ? "К гостю" : "На верстак";
        public bool CanOpen => Working && held == null && Assembly.Closed && IsOverhead;
        public Vector2 PointerPosition { get; private set; }
        public string HoverLabel
        {
            get
            {
                if (held != null || hover == null) return "";
                if (hover.role == TargetRole.Mat && IsOverhead ||
                    hover.role == TargetRole.Storage && view == storageView ||
                    hover.role == TargetRole.Tools && view == toolsView) return "";
                if (hover.role == TargetRole.Cradle && Assembly.Closed) return "Снять стеклянный купол";
                return hover.Part?.label ?? hover.label;
            }
        }
        public string Speaker => Dialogue == Dialogue.Restart ? "Мастерская" : Current.visitor;
        public string DialogueText => Dialogue switch
        {
            Dialogue.Introduction => Current.introduction,
            Dialogue.Request => Revised ? (string.IsNullOrEmpty(Current.clarification) ? Current.revision : Current.clarification) : Current.request,
            Dialogue.Amendment => Current.revision,
            Dialogue.Retry or Dialogue.Thanks => result.Feedback,
            Dialogue.Restart => "Начать смену с первого гостя? Текущий шар придётся собрать заново.",
            _ => ""
        };

        public string ProceedLabel => Dialogue switch
        {
            Dialogue.Introduction => "Дальше",
            Dialogue.Request => greeted ? "К верстаку" : "Взяться за заказ",
            Dialogue.Amendment => "К верстаку",
            Dialogue.Retry => "Вернуть на верстак",
            Dialogue.Thanks when !FinalGuestReply => "Следующий гость",
            Dialogue.Restart => "Начать смену заново",
            _ => ""
        };

        public string Hint
        {
            get
            {
                if (ReadingNote || Dialogue != Dialogue.None || busy)
                    return "";
                if (Time.unscaledTime < tipUntil)
                    return tip;
                if (shiftEnded && held == null) return "На столе осталась записка прежнего мастера";
                if (!greeted && held == null) return "Нажмите ЛКМ на гостя, чтобы подойти";
                if (held != null)
                {
                    if (held == globe) return "ЛКМ — встряхнуть · ПКМ — повернуть · колесо — зум";
                    if (held == dome) return IsOverhead ? "Щёлкните по шару, чтобы опустить купол" : "Перенесите купол на верстак";
                    if (!staged) return held.Part.label + " · ПКМ — осмотреть";
                    if (held.Part.slot == Slot.Filling)
                        return pouring
                            ? Assembly.FillingAmount >= 1f ? "Шар заполнен. Отпустите ЛКМ." : "Отпустите ЛКМ, чтобы перестать сыпать"
                            : "Удерживайте ЛКМ над открытым шаром";
                    if (IsPlacingFigurine)
                        return "ЛКМ — поставить или повернуть · ПКМ — обзор · колесо — зум";
                    if (Fits(hover)) return SlotAction(held.Part.slot);
                    return held.Part.label + "  ·  " + SlotName(held.Part.slot);
                }
                if (!IsOverhead || !string.IsNullOrEmpty(HoverLabel)) return "";
                if (Assembly[Slot.Base] == null) return "Возьмите подставку с полки и поставьте её на круг";
                if (Assembly.Closed) return "Поднимите шар и рассмотрите его перед выдачей";
                if (Assembly[Slot.Center] == null || Assembly[Slot.Accent] == null) return "Поставьте две фигурки на подставку";
                if (Assembly[Slot.Filling] == null) return "Возьмите баночку и насыпьте смесь в шар";
                return "Можно добавить свет или закрыть шар куполом";
            }
        }

        private void Awake()
        {
            appearance = new MaterialPropertyBlock();
            catalog.Validate(shelf.Length);
            for (int i = 0; i < catalog.parts.Length; i++)
            {
                var part = catalog.parts[i];
                var piece = Instantiate(part.prefab, shelf[i].position, shelf[i].rotation, shelf[i]).GetComponent<WorkshopTarget>();
                piece.name = part.prefab.name;
                piece.Part = part;
                piece.RememberHome();
                pieces.Add(part, piece);
            }
            notebook.RememberHome();
            dome.RememberHome();
            globe.RememberHome();
            visitorHome = visitor.transform.localPosition;
            InitializeGuestPicture();
            SetUpFilling();
            SetUpPlacement();
            RestartSession();
            RestoreCheckpoint();
            if (tablet != null) tablet.Initialize(this);
            InitializeDay();
        }

        private void Update()
        {
            dayScreen.Tick(Time.unscaledDeltaTime);
            AdvanceDay(Time.unscaledDeltaTime);
            UpdateDayLight(Time.unscaledDeltaTime);
            UpdateView();
            UpdateEffects();
            if (TabletInUse || DayScreenVisible || Working && Profile.elapsedSeconds >= WorkshopProfile.dayDuration) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || WG_CAPTURE
            if (ExternalPointer) return;
#endif
            var mouse = Mouse.current;
            if (mouse == null)
            {
                EndPour();
                return;
            }
            AdjustZoom(mouse.scroll.ReadValue().y);
            ProcessPointer(mouse.position.ReadValue(), mouse.leftButton.wasPressedThisFrame, mouse.leftButton.isPressed,
                mouse.leftButton.wasReleasedThisFrame, mouse.rightButton.wasPressedThisFrame, mouse.rightButton.isPressed);
        }

        internal void ProcessPointer(Vector2 point, bool began, bool down, bool ended, bool rightBegan = false, bool rightDown = false)
        {
            if (TabletInUse || DayScreenVisible) return;
            PointerPosition = point;
            var control = overlay.At(point);
            if (control == Control.None && !ReadingNote && CanClarify && !Busy && PointAt(point)?.role == TargetRole.Bell)
                control = Control.Clarify;
            bool worldInput = !ReadingNote && Dialogue == Dialogue.None && !Busy;
            var target = control == Control.None && worldInput ? PointAt(point) : null;
            bool inView = point.x >= 0 && point.x < Screen.width && point.y >= 0 && point.y < Screen.height;
            if (pouring && (!down || rightDown || !inView))
            {
                EndPour();
                pressed = false;
                return;
            }
            SetHover(rightDown ? null : target);
            UpdatePlacement(point, control == Control.None && worldInput && inView);

            bool canTrack = rightDown && inView;
            if (canTrack && (!rightTracking || rightBegan))
            {
                rightStart = rightLast = point;
                rightDragged = false;
                pressed = false;
            }
            rightTracking = canTrack;

            if (rightTracking && worldInput)
                DragRight(point);
            else if (rightTracking)
                rightLast = point;

            if (began && !rightDown && inView)
            {
                pressed = true;
                dragged = false;
                pressPosition = lastPosition = point;
                pressedTarget = target;
                pressedControl = control;
                if (staged && OverOpenGlobe(target))
                    BeginPour();
            }

            if (pressed && down && pressedControl == Control.None && worldInput)
            {
                dragged |= (point - pressPosition).sqrMagnitude > 36f;
                Vector2 delta = point - lastPosition;
                if (dragged && held == globe && delta.sqrMagnitude > 4f)
                    Stir(delta);
                if (dragged && IsPlacingFigurine)
                    heldRotation = Quaternion.AngleAxis(delta.x * .48f, Vector3.up) * heldRotation;
                lastPosition = point;
            }

            if (ended)
            {
                if (pressed && !dragged)
                {
                    bool noteControl = control == Control.Note || ReadingNote && control == Control.Return;
                    if (control != Control.None && control == pressedControl && (noteControl || !busy && (!Busy || Dialogue != Dialogue.None)))
                        UseControl(control);
                    else if (IsPlacingFigurine && worldInput && target != notebook && control == Control.None && pressedControl == Control.None)
                    {
                        if (placementValid) StartCoroutine(Place(held.Part.slot));
                        else Tell("Выберите свободное место внутри стекла.");
                    }
                    else if (!Busy && target != null && target == pressedTarget && pressedControl == Control.None)
                        UseTarget(target);
                }
                pressed = false;
            }
        }

        private void DragRight(Vector2 point)
        {
            Vector2 delta = point - rightLast;
            rightLast = point;
            rightDragged |= (point - rightStart).sqrMagnitude > 16f;
            if (!rightDragged) return;
            if (IsOverhead && held != globe)
            {
                OrbitBench(delta);
                return;
            }
            if (held != null)
            {
                heldRotation = staged
                    ? Quaternion.AngleAxis(-delta.x * .65f, Vector3.up) * heldRotation
                    : Quaternion.AngleAxis(-delta.x * .5f, eyes.transform.up) *
                      Quaternion.AngleAxis(delta.y * .5f, eyes.transform.right) * heldRotation;
                return;
            }
            if (cameraState != CameraState.SeatedLook)
                LeaveStation();
            float scale = lookSensitivity * 720f / Mathf.Max(360, Screen.height);
            yaw = Mathf.Repeat(yaw + delta.x * scale + 180f, 360f) - 180f;
            pitch = Mathf.Clamp(pitch - delta.y * scale, -32f, 49f);
            seatedRotation = Quaternion.Euler(pitch, yaw, 0);
        }

        private void LeaveStation()
        {
            yaw = view.rotation.eulerAngles.y;
            pitch = Mathf.DeltaAngle(0, view.rotation.eulerAngles.x);
            if (view == benchView) pitch = 12f;
            seatedRotation = Quaternion.Euler(Mathf.Clamp(pitch, -32f, 49f), yaw, 0);
            Focus(roomView);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused) return;
            EndPour();
            pressed = false;
            dragged = false;
            rightTracking = false;
            SetHover(null);
            placementValid = false;
        }

        private WorkshopTarget PointAt(Vector2 point)
        {
            if (point.x < 0 || point.x >= Screen.width || point.y < 0 || point.y >= Screen.height)
                return null;
            if (!Physics.Raycast(eyes.ScreenPointToRay(point), out var hit, 8f)) return null;
            var target = hit.collider.GetComponent<WorkshopTarget>();
            return target != null && target.role == TargetRole.Tablet && held != null ? null : target;
        }

        private void SetHover(WorkshopTarget target)
        {
            if (hover == target)
                return;
            if (hover != null && hover.marker != null && hover.role != TargetRole.Socket)
                hover.marker.SetActive(false);
            hover = target;
            if (hover != null && hover.marker != null && hover.role != TargetRole.Socket && (held == null || Fits(hover)))
                hover.marker.SetActive(true);
        }

        private void UseTarget(WorkshopTarget target)
        {
            if (target == notebook)
            {
                SetReadingNote(true);
                return;
            }
            if (!Working && target.role is TargetRole.Globe or TargetRole.Dome or TargetRole.Piece or TargetRole.Cradle or TargetRole.Tray)
            {
                Tell("Сначала начните день в планшете.");
                return;
            }
            if (held != null)
            {
                if (held == globe && target == tray)
                    StartCoroutine(Deliver());
                else if (held == globe && target.role == TargetRole.Visitor)
                    Focus(windowView);
                else if (held == globe && target.role == TargetRole.Mat)
                    ReturnHeld(false);
                else if (!staged && held == dome && IsOverhead &&
                    (target.role is TargetRole.Mat or TargetRole.Socket || IsOnGlobe(target)))
                    StartCoroutine(Seal());
                else if (!staged && target.role is TargetRole.Mat or TargetRole.Socket)
                    Handoff();
                else if (held == dome && Fits(target))
                    StartCoroutine(Seal());
                else if (held.Part != null && Fits(target))
                    StartCoroutine(Place(held.Part.slot));
                else
                    Tell("Сюда это не подходит. Выберите место на верстаке.");
                return;
            }

            switch (target.role)
            {
                case TargetRole.Tablet:
                    OpenTablet();
                    break;
                case TargetRole.Visitor:
                case TargetRole.Bell:
                    if (!Working || shiftEnded) return;
                    Focus(windowView);
                    Dialogue = !greeted && !string.IsNullOrWhiteSpace(Current.introduction) ? Dialogue.Introduction : Dialogue.Request;
                    break;
                case TargetRole.Storage:
                    Focus(storageView);
                    break;
                case TargetRole.Tools:
                    Focus(toolsView);
                    break;
                case TargetRole.Cradle:
                    if (Assembly.Closed) StartCoroutine(Unseal());
                    break;
                case TargetRole.Dome:
                    if (Assembly.CanSeal) Lift(target, IsOverhead);
                    else Tell("Прежде чем закрыть купол, поставьте подставку, две фигурки и добавьте наполнитель.");
                    break;
                case TargetRole.Globe:
                    Focus(globeView);
                    Lift(target);
                    break;
                case TargetRole.Piece:
                    if (!greeted || shiftEnded) Tell("Сначала поговорите с гостем у окна.");
                    else if (IsOnGlobe(target) && !Assembly.CanRemove(target.Part.slot))
                        Tell("Возьмите другую подставку с полки, чтобы заменить эту.");
                    else
                    {
                        bool atBench = IsOnGlobe(target);
                        if (!atBench) Focus(storageView);
                        Lift(target, atBench);
                    }
                    break;
                case TargetRole.Mat:
                case TargetRole.Socket:
                    Focus(benchView);
                    break;
                case TargetRole.Tray:
                    Tell("Поднимите готовый шар и поставьте его сюда.");
                    break;
            }
        }

        private void UseControl(Control control)
        {
            switch (control)
            {
                case Control.Return:
                    if (ReadingNote)
                    {
                        SetReadingNote(false);
                        if (!Working) ShowEndScreen(true);
                    }
                    else ReturnHeld(false);
                    break;
                case Control.Handoff: Handoff(); break;
                case Control.Leave: LeaveStation(); break;
                case Control.Stock: Focus(storageView); break;
                case Control.Note: SetReadingNote(!ReadingNote); break;
                case Control.Clarify:
                    Revised = true;
                    WriteNotebook();
                    break;
                case Control.Remove: ReturnHeld(true); break;
                case Control.Open: StartCoroutine(Unseal()); break;
                case Control.Restart:
                    beforeRestart = Dialogue;
                    Dialogue = Dialogue.Restart;
                    break;
                case Control.Back: Dialogue = beforeRestart; break;
                case Control.Proceed: ContinueDialogue(); break;
            }
        }

        private void ContinueDialogue()
        {
            if (FinalGuestReply) return;
            var last = Dialogue;
            Dialogue = Dialogue.None;
            switch (last)
            {
                case Dialogue.Introduction:
                    Dialogue = Dialogue.Request;
                    WriteNotebook();
                    break;
                case Dialogue.Request:
                    greeted = true;
                    WriteNotebook();
                    Focus(benchView);
                    if (Assembly[Slot.Base] == null) Tell("Подставки и фигурки на полках напротив");
                    break;
                case Dialogue.Amendment:
                    if (Assembly.Closed) StartCoroutine(Unseal());
                    else Focus(benchView);
                    break;
                case Dialogue.Retry:
                    StartCoroutine(ReturnFromTray());
                    break;
                case Dialogue.Thanks:
                    OrderIndex++;
                    PrepareOrder();
                    SaveCheckpoint();
                    break;
                case Dialogue.Restart:
                    RestartSession();
                    SaveCheckpoint();
                    break;
            }
        }

        private bool Fits(WorkshopTarget target)
        {
            if (held == null || target == null || !staged) return false;
            if (held == dome)
                return Assembly.CanSeal && (target.role is TargetRole.Mat or TargetRole.Socket || IsOnGlobe(target));
            if (held.Part == null) return false;
            Slot slot = held.Part.slot;
            if (slot == Slot.Filling) return false;
            if (slot == Slot.Light)
                return Assembly.CanPlace(held.Part, slot) &&
                    (target == globe || target.role == TargetRole.Socket && target.slot == slot);
            return Assembly.CanPlace(held.Part, slot) &&
                (target.role == TargetRole.Socket && target.slot == slot ||
                 target.role == TargetRole.Mat && slot == Slot.Base ||
                 IsOnGlobe(target) && target.Part.slot == slot);
        }

        private bool IsOnGlobe(WorkshopTarget target) =>
            target.Part != null && target.Part.slot <= Slot.Accent && Assembly[target.Part.slot] == target.Part;

        private void Lift(WorkshopTarget target, bool atBench = false)
        {
            SetHover(null);
            tipUntil = 0f;
            held = target;
            savedPlacement = target.transform.localPosition;
            staged = atBench && target != dome;
            UpdateState();
            heldRotation = pickedRotation = target.transform.rotation;
            inspectZoom = 1f;
            UpdateHitboxes();
        }

        private void Handoff()
        {
            if (held == globe)
            {
                Focus(windowView);
                return;
            }
            Focus(benchView);
            staged = true;
            heldRotation = staging.rotation;
            UpdateState();
            UpdateHitboxes();
        }

        private Pose SocketPose(Slot slot) => new(sockets[(int)slot].transform.position, globe.transform.rotation);

        private void ReturnHeld(bool remove)
        {
            var target = held;
            if (target == null)
                return;
            if (remove && CanRemove)
            {
                Assembly.Remove(target.Part.slot);
                ApplyFill();
            }
            bool mounted = IsOnGlobe(target);
            if (!mounted)
                target.transform.SetParent(target.HomeParent, true);
            var pose = mounted ? new Pose(globe.transform.TransformPoint(savedPlacement), pickedRotation) : target.Home;
            held = null;
            staged = false;
            placementValid = false;
            UpdateState();
            if (target == globe) Focus(benchView);
            StartCoroutine(Park(target, pose, mounted ? target.transform.localScale : target.HomeScale));
        }

        private IEnumerator Park(WorkshopTarget target, Pose destination, Vector3? scale = null)
        {
            busy = true;
            yield return Move(target.transform, destination, .36f, scale);
            busy = false;
            UpdateHitboxes();
        }

        private IEnumerator Place(Slot slot)
        {
            busy = true;
            tipUntil = 0f;
            var piece = held;
            Vector3 selectedPosition = placementPosition;
            held = null;
            staged = false;
            placementValid = false;
            UpdateState();
            var previous = Assembly[slot];
            if (slot <= Slot.Accent)
            {
                if (previous != null && previous != piece.Part)
                {
                    var replaced = pieces[previous];
                    replaced.transform.SetParent(replaced.HomeParent, true);
                    StartCoroutine(Move(replaced.transform, replaced.Home, .28f, replaced.HomeScale));
                }
                piece.transform.SetParent(globe.transform, true);
                var snap = SocketPose(slot);
                if (slot != Slot.Base) snap = new Pose(selectedPosition, heldRotation);
                yield return Move(piece.transform, snap, .32f, slot == Slot.Base ? piece.HomeScale : MiniatureScale(piece));
            }
            else
            {
                var pourPoint = domeSeat.position + new Vector3(-.102f, .215f, -.024f);
                var rotation = Quaternion.Euler(12f, -15f, -104f);
                yield return Move(piece.transform, new Pose(pourPoint, rotation), .33f);
            }

            Assembly.Place(piece.Part, slot);
            ApplyFill();
            if (slot == Slot.Light)
                yield return Move(piece.transform, piece.Home, .4f);
            busy = false;
            UpdateHitboxes();
        }

        private IEnumerator Seal()
        {
            busy = true;
            held = null;
            staged = false;
            UpdateState();
            dome.transform.SetParent(globe.transform, true);
            yield return Move(dome.transform, new Pose(domeSeat.position, domeSeat.rotation), .48f);
            Assembly.Seal();
            if (!Revised && Current.interruptOnFill == Theme.None && !string.IsNullOrWhiteSpace(Current.revision) && OrderEvaluator.Match(Current, Assembly, false).Accepted)
            {
                Revised = true;
                WriteNotebook();
                Dialogue = Dialogue.Amendment;
                Focus(windowView);
            }
            busy = false;
            UpdateHitboxes();
        }

        private IEnumerator Unseal()
        {
            busy = true;
            Focus(benchView);
            dome.transform.SetParent(dome.HomeParent, true);
            yield return Move(dome.transform, new Pose(dome.transform.position + Vector3.up * .16f, dome.transform.rotation), .18f);
            yield return Move(dome.transform, dome.Home, .4f);
            Assembly.Open();
            busy = false;
            UpdateHitboxes();
        }

        private IEnumerator Deliver()
        {
            busy = true;
            held = null;
            Focus(windowView);
            yield return Move(globe.transform, new Pose(tray.transform.position, tray.transform.rotation), .46f);
            result = OrderEvaluator.Match(Current, Assembly, Revised);
            Dialogue = result.Accepted ? Dialogue.Thanks : Dialogue.Retry;
            if (FinalGuestReply) finalReplyUntil = Time.unscaledTime + finalReplyDuration;
            busy = false;
            if (result.Accepted && !IsOpeningOrder) Profile.Complete(OrderIndex, Current, result.Feedback);
            SaveCheckpoint();
        }

        private IEnumerator ReturnFromTray()
        {
            Focus(benchView);
            yield return Park(globe, globe.Home);
        }

        private void RestartSession()
        {
            OrderIndex = IsOpeningOrder ? openingOrder : 0;
            PrepareOrder();
            eyes.transform.SetPositionAndRotation(roomView.position, seatedRotation);
            viewUntil = 0;
        }

        private void PrepareOrder()
        {
            Dialogue = Dialogue.None;
            Revised = greeted = pressed = busy = shiftEnded = false;
            tipUntil = 0;
            ResetFilling();
            SetHover(null);
            held = null;
            staged = false;
            placementValid = false;
            ReadingNote = false;
            benchOrbit = Vector2.zero;
            benchZoom = 0f;
            seatedRotation = roomView.rotation;
            yaw = seatedRotation.eulerAngles.y;
            pitch = Mathf.DeltaAngle(0, seatedRotation.eulerAngles.x);
            Assembly.Reset();
            globe.gameObject.SetActive(true);
            globe.RestoreHome();
            dome.RestoreHome();
            notebook.RestoreHome();
            foreach (var piece in pieces.Values)
                piece.RestoreHome();
            ArriveGuest();
            WriteNotebook();
            ApplyFill();
            UpdateHitboxes();
            Focus(roomView);
        }

        private void WriteNotebook()
        {
            bool hasRequest = greeted || Dialogue == Dialogue.Request;
            pageTitle.text = shiftEnded ? "Записка мастера" : hasRequest ? Current.title : "Первая смена";
            pageNote.text = WrapSlip(shiftEnded
                ? "Если придёт человек с часами, не отдавай ему первый попавшийся шар."
                : !Working ? "Мастерская закрыта до следующего дня."
                : hasRequest ? Revised && !string.IsNullOrEmpty(Current.revisedNote) ? Current.revisedNote : Current.notebook
                : "Поговорите с гостем у окна. Для шара нужны подставка, две фигурки, наполнитель и купол.");
            pageUpdate.text = hasRequest && !shiftEnded ? Current.visitor : "";
        }

        private void Focus(Transform destination)
        {
            if (view == destination) return;
            if (held == globe || held == dome)
                heldRotation = destination.rotation * Quaternion.Inverse(view.rotation) * heldRotation;
            view = destination;
            UpdateState();
            viewUntil = destination == roomView ? 0f : Time.unscaledTime + cameraEase;
        }

        private void UpdateState()
        {
            cameraState = held == globe ? CameraState.GlobeInspect :
                held != null && !staged ? CameraState.HeldInspect :
                tablet != null && view == tablet.focus ? CameraState.TabletFocus :
                view == benchView ? CameraState.CraftOverhead :
                view != roomView ? CameraState.StationFocus : CameraState.SeatedLook;
        }

        private void UpdateView()
        {
            float step = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 4.6f / cameraEase);
            var cameraTransform = eyes.transform;
            var destination = IsOverhead ? BenchPose() : new Pose(view.position, view == roomView ? seatedRotation : view.rotation);
            var targetAngles = destination.rotation.eulerAngles;
            var angles = cameraTransform.eulerAngles;
            var rotation = Quaternion.Euler(Mathf.LerpAngle(angles.x, targetAngles.x, step),
                Mathf.LerpAngle(angles.y, targetAngles.y, step), 0);
            cameraTransform.SetPositionAndRotation(Vector3.Lerp(cameraTransform.position, destination.position, step), rotation);
            float vertical = cameraState == CameraState.TabletFocus ? 43f : view == benchView ? Mathf.Max(pouring ? 47f : 31f, 53f - benchZoom) :
                view == storageView ? 57f : view == roomView ? 59f : 55f;
            float aspect = Mathf.Clamp(eyes.aspect, 1.23f, 1.778f);
            eyes.fieldOfView = Mathf.Lerp(eyes.fieldOfView,
                2f * Mathf.Atan(Mathf.Tan(vertical * Mathf.Deg2Rad / 2f) * 1.778f / aspect) * Mathf.Rad2Deg, step);
            placementRing.SetActive(placementValid && IsPlacingFigurine);
            UpdateNotePose(step);
            if (held == null) return;

            var box = (BoxCollider)held.hitbox;
            Vector3 position;
            if (pouring)
            {
                var pose = PourPose();
                position = pose.position;
                heldRotation = pose.rotation;
            }
            else if (staged)
            {
                if (jarAngle > 0f) heldRotation = staging.rotation;
                position = staging.position + Vector3.up * .035f;
                if (IsPlacingFigurine && placementValid)
                    position = placementPosition + Vector3.up * .039f;
                else if (Fits(hover) && held.Part?.slot == Slot.Base)
                    position = hover.transform.position + Vector3.up * .105f;
            }
            else
            {
                float size = Mathf.Max(box.size.y, box.size.x * .67f);
                float scale = inspectionScale * inspectZoom;
                float halfFov = Mathf.Tan(eyes.fieldOfView * Mathf.Deg2Rad / 2f);
                float depth = Mathf.Clamp(size / (2f * scale * halfFov), .24f, .90f);
                var offset = held == globe ? shakeOffset : Vector2.zero;
                if (ReadingNote)
                {
                    depth = Mathf.Max(depth, .76f);
                    offset = new Vector2(depth * halfFov * eyes.aspect * .67f, -depth * halfFov * .24f);
                }
                else if (held == globe)
                    depth = Mathf.Max(depth, GlobeFramingDepth(box.size * .5f, halfFov, offset));
                position = cameraTransform.TransformPoint(offset.x, offset.y, depth) - heldRotation * box.center;
            }
            held.SetPose(new Pose(Vector3.Lerp(held.transform.position, position, step),
                Quaternion.Slerp(held.transform.rotation, heldRotation, step)));
            held.transform.localScale = Vector3.Lerp(held.transform.localScale, IsPlacingFigurine ? MiniatureScale(held) : held.HomeScale, step);
        }

        private IEnumerator Move(Transform moving, Pose destination, float seconds, Vector3? scale = null)
        {
            var start = new Pose(moving.position, moving.rotation);
            Vector3 startScale = moving.localScale;
            Vector3 finalScale = scale ?? startScale;
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / seconds);
                var position = Vector3.Lerp(start.position, destination.position, t);
                position.y += Mathf.Sin(t * Mathf.PI) * .035f;
                moving.SetPositionAndRotation(position, Quaternion.Slerp(start.rotation, destination.rotation, t));
                moving.localScale = Vector3.Lerp(startScale, finalScale, t);
                yield return null;
            }
            moving.SetPositionAndRotation(destination.position, destination.rotation);
            moving.localScale = finalScale;
        }

        private void UpdateHitboxes()
        {
            globe.hitbox.enabled = (Assembly.Closed || held?.Part?.slot == Slot.Light) && held != globe;
            dome.hitbox.enabled = !Assembly.Closed && held != dome;
            foreach (var piece in pieces.Values)
                piece.hitbox.enabled = held != piece && (!Assembly.Closed || !IsOnGlobe(piece));
            foreach (var socket in sockets)
            {
                socket.hitbox.enabled = !Assembly.Closed && (socket.slot == Slot.Base || Assembly[Slot.Base] != null);
                socket.marker.SetActive(!busy && staged && held != null && held.Part != null && !IsPlacingFigurine &&
                    socket.slot == held.Part.slot && Assembly.CanPlace(held.Part, socket.slot));
            }
        }

        private void UpdateEffects()
        {
            float now = Time.unscaledTime;
            UpdateGuestArrival(now);
            UpdateFilling();
            var light = Assembly[Slot.Light];
            bool flickering = light != null && (light.themes & Theme.Flickering) != 0;
            float shimmer = flickering ? .52f + Mathf.Sin(now * 5f) * .46f : 1f;
            globeLight.enabled = light != null;
            if (light != null)
            {
                globeLight.color = light.tint;
                globeLight.intensity = .049f * shimmer;
            }
        }

        private void Tell(string message)
        {
            tip = message;
            tipUntil = Time.unscaledTime + 3.1f;
        }

        private static string SlotName(Slot slot) => slot switch
        {
            Slot.Base => "Поставьте на большой круг", Slot.Center or Slot.Accent => "Поставьте на свободное место под куполом",
            Slot.Filling => "Удерживайте ЛКМ над открытым шаром",
            _ => "Поставьте баночку на круг «Свет» или щёлкните по шару"
        };

        private static string SlotAction(Slot slot) => slot switch
        {
            Slot.Base => "Поставить подставку", Slot.Center or Slot.Accent => "Поставить фигурку",
            Slot.Filling => "Насыпать наполнитель", _ => "Добавить свет в шар"
        };
    }
}
