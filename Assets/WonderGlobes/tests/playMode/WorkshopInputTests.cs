#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace WonderGlobes.Tests
{
    public sealed class WorkshopInputTests
    {
        [UnityTest]
        public IEnumerator InterruptedVisitorClickRecoversOnTheNextClick()
        {
            yield return EditorSceneManager.LoadSceneInPlayMode("Assets/WonderGlobes/Workshop.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            var game = Object.FindAnyObjectByType<WorkshopGame>();
            Assert.That(game, Is.Not.Null);
            game.ExternalPointer = true;
            var portrait = game.visitor.GetComponentInChildren<SpriteRenderer>();
            Assert.That(portrait, Is.Not.Null);
            Assert.That(portrait.sprite, Is.SameAs(game.Current.portrait));
            Assert.That(game.visitor.GetComponentsInChildren<MeshRenderer>(), Is.Empty);
            Vector3 arrivalStart = game.visitor.transform.localPosition;
            yield return new WaitForSecondsRealtime(1.5f);
            Vector3 arrivalEnd = game.visitor.transform.localPosition;
            Assert.That(arrivalEnd.x, Is.EqualTo(arrivalStart.x).Within(.001f));
            Assert.That(arrivalEnd.z, Is.EqualTo(arrivalStart.z).Within(.001f));
            Assert.That(arrivalEnd.y - arrivalStart.y, Is.GreaterThan(.7f));
            Physics.SyncTransforms();
            Assert.That(Vector3.Distance(game.eyes.transform.position, game.roomView.position), Is.LessThan(.01f));
            Assert.That(Vector3.Angle(game.eyes.transform.forward, game.roomView.forward), Is.LessThan(.01f));
            var visitorCenter = game.visitor.hitbox.bounds.center;
            var visitorViewport = game.eyes.WorldToViewportPoint(visitorCenter);
            Assert.That(visitorViewport.x, Is.InRange(0f, 1f));
            Assert.That(visitorViewport.y, Is.InRange(0f, 1f));
            Vector2 point = game.eyes.WorldToScreenPoint(visitorCenter);
            Assert.That(Physics.Raycast(game.eyes.ScreenPointToRay(point), out var hit, 8f), Is.True);
            Assert.That(hit.collider.GetComponent<WorkshopTarget>().role, Is.EqualTo(TargetRole.Visitor));
            game.ProcessPointer(point, began: false, down: false, ended: false);
            Assert.That(game.HoverLabel, Is.EqualTo(game.visitor.label));
            game.ProcessPointer(Vector2.one, began: false, down: false, ended: false);
            Assert.That(game.HoverLabel, Is.Empty);

            game.ProcessPointer(point, began: true, down: true, ended: false);
            game.SendMessage("OnApplicationFocus", false);
            game.ProcessPointer(point, began: false, down: false, ended: true);
            Assert.That(game.Dialogue, Is.EqualTo(Dialogue.None));
            Assert.That(game.Held, Is.Null);

            game.SendMessage("OnApplicationFocus", true);
            game.ProcessPointer(point, began: true, down: true, ended: false);
            game.ProcessPointer(point, began: false, down: false, ended: true);
            Assert.That(game.Dialogue, Is.EqualTo(Dialogue.Introduction));
            yield return new WaitForSecondsRealtime(.65f);
            Vector2 proceed = game.overlay.Center(Control.Proceed);
            game.ProcessPointer(proceed, began: true, down: true, ended: false);
            game.ProcessPointer(proceed, began: false, down: false, ended: true);
            Assert.That(game.Dialogue, Is.EqualTo(Dialogue.Request));

            game.ProcessPointer(proceed, began: true, down: true, ended: false);
            game.ProcessPointer(proceed, began: false, down: false, ended: true);
            Assert.That(game.Busy, Is.True);
            game.ProcessPointer(proceed, began: true, down: true, ended: false);
            game.ProcessPointer(proceed, began: false, down: false, ended: true);
            Assert.That(game.Dialogue, Is.EqualTo(Dialogue.None));
            Assert.That(game.Held, Is.Null);
            Assert.That(game.ViewState, Is.EqualTo(CameraState.CraftOverhead));
            yield return new WaitForSecondsRealtime(.65f);
            Assert.That(game.eyes.transform.position.y, Is.LessThan(2f));
            var staging = game.staging.GetComponent<WorkshopTarget>();
            Vector2 worktop = game.eyes.WorldToScreenPoint(staging.hitbox.bounds.center);
            game.ProcessPointer(worktop, false, false, false);
            Assert.That(game.HoverLabel, Is.Empty);

            float yaw = game.eyes.transform.eulerAngles.y;
            game.ProcessPointer(point, false, false, false, rightDown: true);
            yield return new WaitForSecondsRealtime(.22f);
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(yaw, game.eyes.transform.eulerAngles.y)), Is.LessThan(.5f));
            var dragEnd = point + Vector2.right * (130f * Mathf.Max(360, Screen.height) / 720f);
            game.ProcessPointer(dragEnd, false, false, false, rightDown: true);
            game.ProcessPointer(dragEnd, false, false, false);
            yield return new WaitForSecondsRealtime(.65f);
            Assert.That(game.ViewState, Is.EqualTo(CameraState.CraftOverhead));
            Assert.That(Mathf.DeltaAngle(yaw, game.eyes.transform.eulerAngles.y), Is.GreaterThan(12f));
        }
    }
}
#endif
