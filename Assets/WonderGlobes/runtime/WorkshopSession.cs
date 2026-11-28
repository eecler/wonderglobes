using System;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WonderGlobes
{
    public sealed partial class WorkshopGame
    {
        private const float finalReplyDuration = 2.4f;
        private const float guestRiseDuration = .7f;
        private const float guestRiseDistance = .95f;
        private Transform viewBeforeTablet;
        private float tabletReturnUntil;
        private bool returningToMenu;
        private WorkshopDayScreen dayScreen;
        private WorkshopAmbience ambience;
        private SpriteRenderer guestPicture;
        private float finalReplyUntil;
        internal bool TabletInUse => viewBeforeTablet != null || Time.unscaledTime < tabletReturnUntil;
        internal bool DayScreenVisible => dayScreen?.Visible == true;
        internal WorkshopProfile Profile { get; private set; }
        internal bool Working => Profile?.dayState == WorkshopDay.Working;
        internal bool HasActiveOrder => greeted;
        internal bool FinalGuestReply => Dialogue == Dialogue.Thanks && OrderIndex + 1 == catalog.wishes.Length;
        internal Sprite CurrentPortrait => Current.portrait != null ? Current.portrait : catalog.wishes[0].portrait;

        private void InitializeDay()
        {
            ambience = FindAnyObjectByType<WorkshopAmbience>();
            dayScreen = new WorkshopDayScreen(this, BeginDay, ReadEndNote);
            if (Profile.dayState == WorkshopDay.Ready) BeginDay();
            else if (!Working) ShowEndScreen(false);
            UpdateDayLight(1f);
        }

        private void InitializeGuestPicture()
        {
            guestPicture = new GameObject("guestPortrait").AddComponent<SpriteRenderer>();
            guestPicture.transform.SetParent(visitor.transform, false);
        }

        private void ArriveGuest()
        {
            var portrait = CurrentPortrait;
            guestPicture.sprite = portrait;
            if (portrait != null)
            {
                var size = portrait.bounds.size;
                float scale = Mathf.Min(.83f / size.x, .88f / size.y);
                guestPicture.transform.localScale = Vector3.one * scale;
                guestPicture.transform.localPosition = new Vector3(0f, -.70f + size.y * scale * .5f, -.02f);
            }
            visitorAt = Time.unscaledTime;
            visitor.transform.localPosition = visitorHome - Vector3.up * guestRiseDistance;
            visitor.gameObject.SetActive(true);
        }

        private void UpdateGuestArrival(float now)
        {
            if (!visitor.gameObject.activeSelf) return;
            if (dayScreen.HoldingIntro) visitorAt = now;
            float arrival = Mathf.SmoothStep(0f, 1f, (now - visitorAt) / guestRiseDuration);
            visitor.transform.localPosition = visitorHome - Vector3.up * ((1f - arrival) * guestRiseDistance);
        }

        private void BeginDay()
        {
            if (Working || returningToMenu) return;
            if (Profile.dayState == WorkshopDay.Closed) Profile.day++;
            Profile.dayState = WorkshopDay.Working;
            Profile.elapsedSeconds = 0f;
            OrderIndex = Profile.day == 1 && HasOpeningWish ? openingOrder : 0;
            PrepareOrder();
            dayScreen.ShowIntro(Profile.day);
            UpdateDayLight(1f);
            SaveCheckpoint();
        }

        internal void AdvanceDay(float seconds)
        {
            if (!Working || DayScreenVisible || returningToMenu) return;
            int previousMinute = Profile.GameMinute;
            Profile.elapsedSeconds = Mathf.Min(WorkshopProfile.dayDuration, Profile.elapsedSeconds + seconds);
            if (Profile.GameMinute != previousMinute && tablet != null) tablet.RefreshClock();
            bool finalGuestFinished = FinalGuestReply && Time.unscaledTime >= finalReplyUntil;
            if (busy || !finalGuestFinished && Profile.elapsedSeconds < WorkshopProfile.dayDuration) return;
            bool finishedOrders = Profile.OrdersToday >= catalog.wishes.Length;
            if (!finalGuestFinished && (Held != null || Dialogue != Dialogue.None)) PrepareOrder();
            FinishDay(finishedOrders);
        }

        private void FinishDay(bool finishedOrders)
        {
            Profile.dayState = WorkshopDay.Closed;
            Dialogue = Dialogue.None;
            if (ReadingNote) SetReadingNote(false);
            shiftEnded = finishedOrders;
            visitor.gameObject.SetActive(false);
            if (finishedOrders) globe.gameObject.SetActive(false);
            SetHover(null);
            WriteNotebook();
            SaveCheckpoint();
            rightTracking = pressed = false;
            tablet?.Dismiss();
            viewBeforeTablet = null;
            tabletReturnUntil = 0f;
            ShowEndScreen(true);
        }

        private void ShowEndScreen(bool fade)
        {
            dayScreen.ShowEnd(Profile.OrdersToday, Profile.Today.Where(receipt => receipt.amount > 0).Sum(receipt => receipt.amount),
                shiftEnded, fade);
        }

        private void ReadEndNote()
        {
            dayScreen.Hide();
            Focus(toolsView);
            SetReadingNote(true);
        }

        private void UpdateDayLight(float seconds)
        {
            if (ambience == null) return;
            float desired = Working ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(16 * 60, 21 * 60, Profile.GameMinute)) : 1f;
            float night = Mathf.MoveTowards(ambience.Night, desired, seconds * 2f);
            if (Mathf.Approximately(night, ambience.Night)) return;
            ambience.Night = night;
            if (guestPicture != null)
                guestPicture.color = Color.Lerp(Color.white, new Color(.69f, .77f, .96f), night);
        }

        private void OpenTablet()
        {
            if (tablet == null || !Working || DayScreenVisible || Held != null || Busy || Dialogue != Dialogue.None) return;
            SetHover(null);
            rightTracking = pressed = false;
            viewBeforeTablet = view;
            Focus(tablet.focus);
            tablet.Open();
        }

        internal void CloseTablet()
        {
            if (viewBeforeTablet == null) return;
            Focus(viewBeforeTablet);
            viewBeforeTablet = null;
            tabletReturnUntil = Time.unscaledTime + cameraEase;
            viewUntil = tabletReturnUntil;
        }

        internal void ReturnToMainMenu()
        {
            if (returningToMenu) return;
            returningToMenu = true;
            SaveCheckpoint();
            SceneManager.LoadSceneAsync(WorkshopMenu.SceneName);
        }

        private void OnApplicationQuit() => SaveCheckpoint();

        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveCheckpoint();
        }

        private void SaveCheckpoint()
        {
            if (Profile == null) return;
            var checkpoint = new WorkshopProfile.Checkpoint
            {
                order = OrderIndex,
                greeted = greeted,
                revised = Revised,
                ended = shiftEnded,
                closed = Assembly.Closed,
                dialogue = Dialogue == Dialogue.Restart ? beforeRestart : Dialogue,
                filling = Assembly.FillingAmount,
                contents = new WorkshopProfile.MountedPart[5]
            };
            for (int i = 0; i < checkpoint.contents.Length; i++)
            {
                var part = Assembly[(Slot)i];
                if (part == null) continue;
                var piece = pieces[part];
                checkpoint.contents[i] = new WorkshopProfile.MountedPart
                {
                    id = part.id,
                    position = held == piece ? savedPlacement : piece.transform.localPosition,
                    rotation = held == piece ? Quaternion.Inverse(globe.transform.rotation) * pickedRotation : piece.transform.localRotation
                };
            }
            Profile.checkpoint = checkpoint;
            Profile.Save();
        }

        private void RestoreCheckpoint()
        {
            Profile = WorkshopProfile.Active ?? new WorkshopProfile();
            if (Profile.dayState == WorkshopDay.Ready)
            {
                visitor.gameObject.SetActive(false);
                WriteNotebook();
                return;
            }
            var checkpoint = Profile.checkpoint;
            OrderIndex = checkpoint.order == openingOrder && HasOpeningWish && Profile.day == 1
                ? openingOrder
                : Mathf.Clamp(checkpoint.order, 0, catalog.wishes.Length - 1);
            PrepareOrder();
            greeted = checkpoint.greeted;
            Revised = checkpoint.revised;
            if (checkpoint.contents != null)
            {
                for (int i = 0; i < Mathf.Min(5, checkpoint.contents.Length); i++)
                {
                    var stored = checkpoint.contents[i];
                    if (stored == null) continue;
                    var slot = (Slot)i;
                    var part = Array.Find(catalog.parts, candidate => candidate.id == stored.id);
                    if (!Assembly.CanPlace(part, slot)) continue;
                    if (slot == Slot.Filling)
                        Assembly.Pour(part, checkpoint.filling);
                    else
                        Assembly.Place(part, slot);
                    if (slot > Slot.Accent) continue;
                    var piece = pieces[part];
                    piece.transform.SetParent(globe.transform, true);
                    if (slot == Slot.Base)
                        piece.SetPose(SocketPose(slot));
                    else
                    {
                        piece.transform.SetLocalPositionAndRotation(stored.position, stored.rotation);
                        piece.transform.localScale = MiniatureScale(piece);
                    }
                }
            }
            if (checkpoint.closed && Assembly.CanSeal)
            {
                dome.transform.SetParent(globe.transform, true);
                dome.SetPose(new Pose(domeSeat.position, domeSeat.rotation));
                Assembly.Seal();
            }

            shiftEnded = checkpoint.ended;
            Dialogue = checkpoint.dialogue;
            if (Dialogue is Dialogue.Thanks or Dialogue.Retry)
            {
                result = OrderEvaluator.Match(Current, Assembly, Revised);
                if (Assembly.Closed)
                    globe.SetPose(new Pose(tray.transform.position, tray.transform.rotation));
                else
                    Dialogue = Dialogue.None;
            }
            if (FinalGuestReply) finalReplyUntil = Time.unscaledTime + finalReplyDuration;
            if (!Working || shiftEnded) visitor.gameObject.SetActive(false);
            if (shiftEnded)
            {
                globe.gameObject.SetActive(false);
                Focus(toolsView);
            }
            else if (Dialogue != Dialogue.None)
                Focus(windowView);
            else if (greeted)
                Focus(benchView);
            WriteNotebook();
            ApplyFill();
            UpdateHitboxes();
        }
    }
}
