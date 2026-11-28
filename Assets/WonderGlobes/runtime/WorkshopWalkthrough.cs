#if UNITY_EDITOR || DEVELOPMENT_BUILD || WG_CAPTURE
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WonderGlobes
{
    internal sealed class WorkshopWalkthrough : MonoBehaviour
    {
        private WorkshopGame game;
        private bool pointerDown;
        private string evidence;
        private int checks;
        private bool failed;
        private bool spatialOnly;
        private Vector2Int captureSize = new(1280, 720);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Launch()
        {
            string[] args = Environment.GetCommandLineArgs();
            int flag = Array.IndexOf(args, "-wg-verify");
            if (flag < 0 || flag + 1 >= args.Length) return;

            var game = FindAnyObjectByType<WorkshopGame>();
            if (game == null)
            {
                SceneManager.sceneLoaded += StartInWorkshop;
                return;
            }
            StartTour(game, args, flag);
        }

        private static void StartInWorkshop(Scene scene, LoadSceneMode mode)
        {
            var game = FindAnyObjectByType<WorkshopGame>();
            if (game == null) return;
            SceneManager.sceneLoaded -= StartInWorkshop;
            string[] args = Environment.GetCommandLineArgs();
            StartTour(game, args, Array.IndexOf(args, "-wg-verify"));
        }

        private static void StartTour(WorkshopGame game, string[] args, int flag)
        {
            var tour = game.gameObject.AddComponent<WorkshopWalkthrough>();
            tour.game = game;
            tour.spatialOnly = Array.IndexOf(args, "-wg-spatial-review") >= 0;
            tour.evidence = Path.GetFullPath(args[flag + 1]);
            Directory.CreateDirectory(tour.evidence);
            Application.logMessageReceived += tour.ObserveError;
            Application.runInBackground = true;
            tour.StartCoroutine(tour.Run());
        }

#if UNITY_EDITOR
        internal IEnumerator CompleteFirstOrder(WorkshopGame workshop)
        {
            game = workshop;
            game.ExternalPointer = true;
            yield return Request();
            yield return Mount("walnut", Slot.Base);
            yield return Mount("cottage", Slot.Center);
            yield return Mount("spruce", Slot.Accent);
            yield return Pour("snow", .84f);
            yield return CloseGlobe();
            yield return Submit(true);
            if (!game.FinalGuestReply) yield return Click(Control.Proceed);
        }

        internal IEnumerator BeginNextOrder()
        {
            yield return Request();
            yield return Mount("alder", Slot.Base);
            yield return Click(Control.Leave);
            yield return Turn(Mathf.DeltaAngle(game.benchView.eulerAngles.y, game.roomView.eulerAngles.y), -12f);
        }

#endif

        internal IEnumerator OpenIntroduction(WorkshopGame workshop)
        {
            game = workshop;
            game.ExternalPointer = true;
            yield return Click(game.visitor);
            Expect(game.IsOpeningOrder && game.Speaker == "Виктор" && game.Dialogue == Dialogue.Introduction,
                "Viktor introduces himself at the window");
            yield return Frame("01a-victor-introduction");
        }

        internal IEnumerator DeliverOpeningOrder(WorkshopGame workshop)
        {
            game = workshop;
            game.ExternalPointer = true;
            yield return Click(Control.Proceed);
            Expect(game.Dialogue == Dialogue.Request && game.DialogueText == game.catalog.openingWish.request,
                "Viktor asks for any globe");
            yield return Frame("01b-victor-request");
            yield return Click(Control.Proceed);
            yield return Mount("alder", Slot.Base);
            yield return Mount("lighthouse", Slot.Center);
            yield return Mount("rocks", Slot.Accent);
            yield return Pour("sand", .78f);
            yield return CloseGlobe();
            yield return Submit(true, "01c-victor-reply");
            Expect(game.DialogueText == game.catalog.openingWish.success && game.Profile.OrdersToday == 0 &&
                game.Profile.ledger.Count == 0, "Viktor's taunt completes the introduction without a receipt");
        }

        private IEnumerator FaceTarget(WorkshopTarget target)
        {
            if (game.CanLeave) yield return Click(Control.Leave);
            Physics.SyncTransforms();
            var eyes = game.eyes.transform;
            var facing = Quaternion.LookRotation(target.hitbox.bounds.center - eyes.position).eulerAngles;
            yield return Turn(Mathf.DeltaAngle(eyes.eulerAngles.y, facing.y), Mathf.DeltaAngle(eyes.eulerAngles.x, facing.x));
        }

        private IEnumerator ClickScreenButton(string label)
        {
            var button = FindObjectsByType<Button>().Single(item => item.name == label);
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            yield return Wait(.85f);
        }

        private IEnumerator Run()
        {
            game.ExternalPointer = true;
            Cursor.visible = false;
            yield return Frame("00-day-intro");
            yield return WaitForOpenDay();
            if (spatialOnly)
            {
                yield return SpatialReview();
                Finish();
                yield break;
            }
            yield return Frame("01-seated");
            yield return Click(Control.Note);
            Expect(game.Held == game.notebook && game.pageTitle.text == "Первая смена",
                "The help slip can be read before meeting the first visitor");
            yield return Click(Control.Note);
            if (game.IsOpeningOrder)
            {
                yield return OpenIntroduction(game);
                yield return DeliverOpeningOrder(game);
                yield return Click(Control.Proceed);
                Expect(game.OrderIndex == 0 && game.Current == game.catalog.wishes[0],
                    "The first regular guest follows Viktor");
            }
            yield return Request("02-first-request");
            yield return Stock();
            var cottage = Piece("cottage");
            yield return Pick(cottage);
            yield return Frame("03-held-figurine");
            Quaternion initial = cottage.transform.rotation;
            RightDrag(new Vector2(58, -20));
            yield return Wait(.28f);
            Expect(Quaternion.Angle(initial, cottage.transform.rotation) > 18f, "RMB rotates the held figurine");
            Quaternion inspected = cottage.transform.rotation;
            yield return Click(Control.Note);
            Expect(game.Held == game.notebook && game.ViewState == CameraState.HeldInspect, "The slip can be lifted with a piece in hand");
            yield return Frame("03c-slip-with-piece");
            yield return Click(Control.Return);
            Expect(game.Held == cottage && Quaternion.Angle(inspected, cottage.transform.rotation) < 3f,
                "Closing the slip restores the same piece and rotation");
            yield return Click(Control.Return);
            Expect(cottage.transform.parent == cottage.HomeParent && game.Held == null, "Cancel returns the only instance");

            yield return Mount("walnut", Slot.Base);
            yield return Mount("cottage", Slot.Center, "04-placement");
            yield return Mount("spruce", Slot.Accent);
            yield return Reposition(cottage);
            yield return Click(Control.Note);
            Expect(game.Held == game.notebook && game.pageNote.text == WorkshopGame.WrapSlip(game.Current.notebook),
                "The bench shortcut lifts the concrete recipe hint");
            yield return Frame("04c-order-slip");
            yield return Click(Control.Return);
            Expect(game.IsOverhead && game.Held == null, "Putting down the slip preserves the bench view");
            yield return Pour("snow", .84f, "06-pouring");
            yield return CloseGlobe();
            yield return Frame("07-closed");
            yield return Pick(game.globe);
            Expect(game.ViewState == CameraState.GlobeInspect, "Closed globe lifts into inspection");
            yield return Frame("08-globe-inspect");
            Vector2 shake = new(Screen.width * .5f, Screen.height * .55f);
            Send(shake, true);
            yield return null;
            for (int i = 0; i < 5; i++)
            {
                Send(shake + Vector2.right * (i % 2 == 0 ? 70f : -63f), true);
                yield return Wait(.065f);
            }
            Send(shake);
            var system = game.globe.GetComponentInChildren<ParticleSystem>();
            var particles = new ParticleSystem.Particle[system.main.maxParticles];
            int visible = system.GetParticles(particles);
            Expect(game.ShakeEnergy > .72f && particles.Take(visible).Count(flake => flake.position.y > .10f) > 30,
                "LMB drag lifts the poured grains inside the dome");
            Expect(particles.Take(visible).All(flake => flake.position.y >= .079f &&
                flake.position.y <= .261f && new Vector2(flake.position.x, flake.position.z).magnitude <=
                WorkshopGame.DomeRadius(flake.position.y) + .0001f), "Shaken grains remain bounded");
            yield return Frame("09-globe-shake");
            yield return Wait(3.15f);
            visible = system.GetParticles(particles);
            Expect(game.ShakeEnergy < .01f && visible == 0 && game.ground.enabled,
                "Settled grains leave only the textured filling");
            yield return Frame("10-globe-settled");
            Send(shake, true);
            yield return null;
            float repeatDrag = 125f * Mathf.Max(540, Screen.height) / 1080f;
            Send(shake + Vector2.left * repeatDrag, true);
            yield return Wait(.25f);
            Send(shake);
            Expect(game.ShakeEnergy > .4f && system.GetParticles(particles) <= Mathf.CeilToInt(system.main.maxParticles *
                game.Assembly.FillingAmount), "Repeated shaking reuses the same fill");
            yield return Frame("10b-globe-reshake");
            yield return Click(Control.Return);
            Expect(game.Assembly.Closed && game.Held == null && game.IsOverhead, "The shaken globe can return to the bench");
            yield return Submit(true, "11-first-delivery");
            yield return Click(Control.Proceed);

            yield return Request();
            yield return Mount("alder", Slot.Base);
            yield return Mount("cottage", Slot.Center);
            yield return Mount("two-pines", Slot.Accent);
            yield return Pour("snow", .56f);
            yield return CloseGlobe();
            yield return Submit(false, "12-missing-warmth");
            yield return Click(Control.Proceed);
            yield return Click(Control.Open);
            yield return Mount("flicker", Slot.Light);
            yield return CloseGlobe();
            yield return Submit(true);
            yield return Click(Control.Proceed);

            yield return Request();
            yield return Mount("walnut", Slot.Base);
            yield return Mount("lighthouse", Slot.Center);
            yield return Mount("rocks", Slot.Accent);
            yield return Pour("tide", .66f);
            Expect(game.Revised && game.Dialogue == Dialogue.Amendment, "Water triggers the visitor's updated condition");
            Expect(!OrderEvaluator.Match(game.Current, game.Assembly, true).Accepted, "The changed request rejects water");
            yield return Frame("13-water-exclusion");
            yield return Click(Control.Proceed);
            yield return Click(Control.Leave);
            yield return Turn(90, 11);
            yield return Click(Station(TargetRole.Tools));
            yield return Pick(game.notebook);
            Expect(game.pageNote.text == WorkshopGame.WrapSlip(game.Current.revisedNote), "The order slip shows the new exclusion");
            yield return Frame("14-notebook-exclusion");
            yield return Click(Control.Return);
            yield return FaceTarget(Workbench());
            yield return Click(Workbench());
            yield return Pour("sand", .73f);
            Expect(game.Assembly[Slot.Filling]?.id == "sand", "A new filling replaces the excluded water");
            yield return CloseGlobe();
            yield return Submit(true, "15-dry-shore");
            yield return Click(Control.Proceed);

            yield return Click(game.visitor);
            Expect(game.CanClarify, "The odd wish has an optional clarification");
            yield return Frame("16-clock-request");
            yield return Click(Station(TargetRole.Bell));
            Expect(game.Revised && !game.CanClarify && game.DialogueText == game.Current.clarification, "A single clarification changes the dialogue");
            yield return Frame("17-clock-clarification");
            yield return Click(Control.Proceed);
            yield return Mount("alder", Slot.Base);
            yield return Mount("watch", Slot.Center);
            yield return Mount("constellation", Slot.Accent);
            yield return Pour("night", .66f);
            yield return CloseGlobe();
            yield return Submit(true, "18-clock-delivery");

            if (game.catalog.wishes.Length > 4)
            {
                yield return Click(Control.Proceed);
                yield return ExtraOrders();
            }

            Expect(game.FinalGuestReply && string.IsNullOrEmpty(game.ProceedLabel), "The last guest has no manual end action");
            yield return Wait(3f);
            Expect(game.ShiftEnded && game.Profile.dayState == WorkshopDay.Closed && game.DayScreenVisible && !game.tablet.IsOpen &&
                game.Profile.elapsedSeconds < WorkshopProfile.dayDuration,
                "The last guest brings up the summary before 22:00");
            yield return Frame("20-day-summary");
            yield return ClickScreenButton("Записка мастера");
            Expect(game.pageTitle.text == "Записка мастера" && game.ReadingNote, "The end screen leads to the physical note");
            yield return Frame("20b-end-notebook");
            yield return Click(Control.Return);
            yield return ClickScreenButton("Следующий день");
            yield return Frame("20c-next-day-intro");
            yield return WaitForOpenDay();
            Expect(game.OrderIndex == 0 && game.Held == null && !game.Assembly.Closed && game.Assembly.FillingAmount == 0f &&
                cottage.transform.parent == cottage.HomeParent, "Mouse-only restart restores the original workroom");

            captureSize = new Vector2Int(960, 720);
            Screen.SetResolution(captureSize.x, captureSize.y, FullScreenMode.Windowed);
            yield return Wait(.65f);
            yield return Click(game.visitor);
            yield return Frame("21-narrow-dialogue");
            yield return Click(Control.Proceed);
            yield return Mount("alder", Slot.Base);
            yield return Frame("22-narrow-overhead");
            yield return Click(Control.Restart);
            yield return Click(Control.Proceed);
            captureSize = new Vector2Int(1440, 640);
            Screen.SetResolution(captureSize.x, captureSize.y, FullScreenMode.Windowed);
            yield return Wait(.65f);
            yield return Click(game.visitor);
            yield return Frame("23-wide-dialogue");
            Finish();
        }

        private IEnumerator WaitForOpenDay()
        {
            float deadline = Time.unscaledTime + 12f;
            while (game.DayScreenVisible && Time.unscaledTime < deadline) yield return null;
            Expect(game.Working && !game.DayScreenVisible, "The day begins automatically after its title");
        }

        private IEnumerator SpatialReview()
        {
            Expect(game.ViewState == CameraState.SeatedLook, "Starts in the seated view");
            yield return Frame("01-seated-hatch");
            yield return Request("02-customer");
            yield return Click(Control.Leave);
            yield return Turn(180, 9);
            yield return Frame("03-storage-seated");
            yield return Click(Station(TargetRole.Storage));
            Expect(game.ViewState == CameraState.StationFocus, "Storage focus");
            yield return Frame("04-storage-focus");
            var spruce = Piece("spruce");
            yield return Pick(spruce);
            Expect(game.ViewState == CameraState.HeldInspect, "Held inspection");
            Vector3 center = game.eyes.WorldToViewportPoint(spruce.transform.TransformPoint(((BoxCollider)spruce.hitbox).center));
            Expect(Vector2.Distance(center, new Vector2(.5f, .5f)) < .025f, "The shelf object lifts exactly to the center");
            yield return Frame("05-figurine-center");
            yield return Click(Control.Handoff);
            Expect(game.ViewState == CameraState.CraftOverhead && game.Held == spruce, "Original object arrives at the workbench");
            yield return Frame("06-overhead-handoff");
            yield return Click(Control.Return);
            Expect(game.Held == null && Vector3.Distance(spruce.transform.position, spruce.Home.position) < .01f, "Return preserves its original shelf position");
            yield return Click(Control.Leave);
            yield return Turn(90, 9);
            yield return Frame("07-tools-seated");
            yield return Click(Station(TargetRole.Tools));
            yield return Frame("08-tools-focus");
            yield return Pick(game.notebook);
            yield return Frame("09-notebook-held");
            yield return Click(Control.Return);
            yield return Click(Control.Leave);
            yield return Turn(-90, 8);
            yield return Frame("10-bench-seated");
            yield return Click(Workbench());
            yield return Frame("11-bench-overhead");
        }

        private IEnumerator ExtraOrders()
        {
            Expect(game.OrderIndex == 4, "The fifth wish loads from catalog data");
            yield return Request("19-park-order");
            yield return Mount("alder", Slot.Base);
            yield return Mount("moon", Slot.Center);
            yield return Mount("two-pines", Slot.Accent);
            yield return Pour("night", 1.12f, "19b-glitter-stream");
            yield return Mount("steady", Slot.Light);
            yield return CloseGlobe();
            yield return Pick(game.globe);
            Vector2 point = new(Screen.width * .5f, Screen.height * .52f);
            Send(point, true);
            Send(point + Vector2.left * 185f, true);
            yield return Wait(.32f);
            Send(point);
            yield return Frame("19c-glitter-swirl");
            yield return Submit(true);
            yield return Click(Control.Proceed);

            yield return Request("19d-lighthouse-order");
            yield return Mount("walnut", Slot.Base);
            yield return Mount("lighthouse", Slot.Center);
            yield return Mount("dune", Slot.Accent);
            yield return Pour("tide", .87f);
            yield return Mount("steady", Slot.Light);
            yield return CloseGlobe();
            yield return Submit(true, "19e-lighthouse-delivery");
        }

        private IEnumerator Reposition(WorkshopTarget target)
        {
            Vector3 start = target.transform.localPosition;
            yield return Pick(target);
            var neighbor = Piece("spruce");
            yield return Click(game.eyes.WorldToScreenPoint(neighbor.transform.position));
            Expect(game.Held == target, "An occupied spot is rejected");
            yield return Click(Control.Return);
            Expect(Vector3.Distance(target.transform.localPosition, start) < .0001f, "Cancel restores the previous position");

            yield return Pick(target);
            Vector3 destination = new(-.044f, .066f, -.037f);
            Vector2 Project() => game.eyes.WorldToScreenPoint(game.globe.transform.TransformPoint(destination));
            Send(Project());
            yield return Wait(.4f);
            yield return Frame("04b-free-placement");
            yield return Click(Project());
            Expect(game.Held == null && Vector3.Distance(target.transform.localPosition, destination) < .001f,
                "An off-socket pose persists on the globe");
        }

        private WorkshopTarget Station(TargetRole role) => FindObjectsByType<WorkshopTarget>()
            .First(target => target.role == role);

        private IEnumerator Turn(float degrees, float tilt = 0f)
        {
            int swipes = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(degrees) / 60f));
            Vector2 from = new(Screen.width * .5f, Screen.height * .63f);
            var movement = new Vector2(degrees, -tilt) * Mathf.Max(360, Screen.height) / (720f * .24f * swipes);
            for (int i = 0; i < swipes; i++)
            {
                game.ProcessPointer(from, false, false, false, true, true);
                game.ProcessPointer(from + movement, false, false, false, false, true);
                game.ProcessPointer(from + movement, false, false, false);
                yield return null;
            }
            yield return Wait(.7f);
        }

        private void Finish()
        {
            File.WriteAllText(Path.Combine(evidence, "result.txt"), $"PASS: {checks} assertions");
            Application.Quit(0);
        }

        private IEnumerator Request(string capture = null)
        {
            yield return Click(game.visitor);
            Expect(game.Dialogue == Dialogue.Request, "Mouse opens visitor dialogue");
            yield return Click(Control.Note);
            Expect(game.ReadingNote && game.Dialogue == Dialogue.Request &&
                game.pageNote.text == WorkshopGame.WrapSlip(game.Current.notebook), "The recipe is available before accepting the request");
            if (game.OrderIndex == 1) yield return Frame("12a-interpretive-hint");
            yield return Click(Control.Return);
            Expect(!game.ReadingNote && game.Dialogue == Dialogue.Request, "Closing the hint resumes the same conversation");
            if (capture != null) yield return Frame(capture);
            yield return Click(Control.Proceed);
        }

        private IEnumerator Stock()
        {
            yield return Click(Control.Stock);
            Expect(game.ViewState == CameraState.StationFocus, "Storage opens from the workbench");
        }

        private WorkshopTarget Workbench() => FindObjectsByType<WorkshopTarget>()
            .First(target => target.name == "workbenchTarget");

        private IEnumerator Mount(string name, Slot slot, string frame = null)
        {
            yield return Stock();
            if (frame != null) yield return Frame("03b-storage");
            var target = Piece(name);
            yield return Pick(target);
            yield return Click(Control.Handoff);
            Expect(game.Held == target && game.IsOverhead, "The same selected piece reaches the staging cloth");
            Vector2 position = slot is Slot.Center or Slot.Accent
                ? game.eyes.WorldToScreenPoint(game.sockets[(int)slot].transform.position)
                : Aim(game.sockets[(int)slot]);
            Quaternion placement = target.transform.rotation;
            if (frame != null)
            {
                Send(position, true);
                Send(position + Vector2.right * 38f, true);
                Send(position + Vector2.right * 38f);
                Send(position);
                yield return Wait(.36f);
                placement = target.transform.rotation;
                yield return Frame(frame);
            }
            yield return Click(position);
            Expect(game.Assembly[slot]?.id == name, "The piece snaps into its typed socket: " + name);
            if (frame != null)
                Expect(Quaternion.Angle(placement, target.transform.rotation) < 2f, "The miniature retains the chosen rotation");
        }

        private IEnumerator Pour(string name, float duration, string frame = null)
        {
            yield return Stock();
            yield return Pick(Piece(name));
            if (frame != null) yield return Frame("05-held-jar");
            yield return Click(Control.Handoff);
            var position = Aim(game.sockets[(int)Slot.Filling]);
            Send(position, true);
            yield return Wait(.28f);
            float first = game.Assembly.FillingAmount;
            if (frame != null)
            {
                yield return Wait(.23f);
                yield return Frame(frame);
            }
            yield return Wait(duration - (frame == null ? .28f : .51f));
            float amount = game.Assembly.FillingAmount;
            Expect(game.Pouring && first > 0f && amount > first + .10f && amount <= 1f, "Sustained hold adds measurable filling");
            Send(position);
            yield return Wait(.7f);
            Expect(!game.Pouring && game.Assembly.FillingAmount == amount && game.Held == null, "Release stops the pour and parks the jar");
        }

        private IEnumerator CloseGlobe()
        {
            yield return Pick(game.dome);
            yield return Click(Piece(game.Assembly[Slot.Center].id));
            Expect(game.Assembly.Closed, "The dome closes over complete contents");
        }

        private IEnumerator Submit(bool accepted, string frame = null)
        {
            if (game.Held != game.globe)
                yield return Pick(game.globe);
            yield return Click(Control.Handoff);
            yield return Click(game.tray);
            Expect(game.Dialogue == (accepted ? Dialogue.Thanks : Dialogue.Retry), "The window returns a contextual order result");
            if (frame != null) yield return Frame(frame);
        }

        private void RightDrag(Vector2 offset)
        {
            var from = new Vector2(Screen.width * .5f, Screen.height * .5f);
            game.ProcessPointer(from, false, false, false, true, true);
            game.ProcessPointer(from + offset, false, false, false, false, true);
            game.ProcessPointer(from + offset, false, false, false);
        }

        private IEnumerator Pick(WorkshopTarget target)
        {
            yield return Click(target);
            Expect(game.Held == target, $"{target.name} can be picked up (held {game.Held?.name}, sealable {game.Assembly.CanSeal}, {game.Dialogue}, hint {game.Hint})");
        }

        private WorkshopTarget Piece(string id)
        {
            foreach (var target in FindObjectsByType<WorkshopTarget>())
                if (target.Part?.id == id) return target;
            throw new InvalidOperationException("Cannot find " + id);
        }

        private Vector2 Aim(WorkshopTarget target)
        {
            Physics.SyncTransforms();
            var bounds = target.hitbox.bounds;
            float[] samples = { 0f, -.6f, .6f, -.92f, .92f };
            foreach (float x in samples)
            foreach (float y in samples)
            foreach (float z in samples)
            {
                var position = bounds.center + Vector3.Scale(bounds.extents, new Vector3(x, y, z));
                var projected = game.eyes.WorldToScreenPoint(position);
                if (projected.z <= 0f || projected.x < 8f || projected.x >= Screen.width - 8f ||
                    projected.y < 8f || projected.y >= Screen.height - 8f || game.overlay.At(projected) != Control.None)
                    continue;
                if (Physics.Raycast(game.eyes.ScreenPointToRay(projected), out var hit, 8f) && hit.collider == target.hitbox)
                    return projected;
            }
            throw new InvalidOperationException($"No visible hit on {target.name} at {Screen.width}x{Screen.height}, screen center {game.eyes.WorldToScreenPoint(bounds.center)}.");
        }

        private IEnumerator Click(WorkshopTarget target) => Click(Aim(target));
        private IEnumerator Click(Control control) => Click(game.overlay.Center(control));

        private IEnumerator Click(Vector2 point)
        {
            Expect(!game.Busy, "Click started in a settled interaction");
            Send(point, true);
            Send(point);
            yield return Wait(.84f);
        }

        private void Send(Vector2 point, bool down = false)
        {
            game.ProcessPointer(point, began: down && !pointerDown, down: down, ended: !down && pointerDown);
            pointerDown = down;
        }

        private static WaitForSecondsRealtime Wait(float seconds) => new(seconds);

        private IEnumerator Frame(string name)
        {
            if (evidence == null) yield break;
            if ((Screen.width != captureSize.x || Screen.height != captureSize.y) && !game.Pouring)
            {
                Screen.SetResolution(captureSize.x, captureSize.y, FullScreenMode.Windowed);
                yield return Wait(.55f);
            }
            yield return new WaitForEndOfFrame();
            var frame = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(evidence, name + ".png"), frame.EncodeToPNG());
            Destroy(frame);
            Debug.Log($"Workshop capture {name}: {Screen.width}x{Screen.height}");
        }

        private void Expect(bool success, string description)
        {
            if (!success) throw new InvalidOperationException(description + " failed.");
            checks++;
        }

        private void ObserveError(string message, string stack, LogType type)
        {
            if (failed || type is not (LogType.Error or LogType.Exception or LogType.Assert)) return;
            failed = true;
            File.WriteAllText(Path.Combine(evidence, "result.txt"), $"FAIL after {checks} assertions\n{message}\n{stack}");
            Application.Quit(1);
        }
    }
}
#endif
