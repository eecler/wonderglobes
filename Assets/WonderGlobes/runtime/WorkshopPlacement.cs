using System.Collections.Generic;
using UnityEngine;

namespace WonderGlobes
{
    public sealed partial class WorkshopGame
    {
        private static readonly Vector2[] glassProfile =
        {
            new(.001f, .151f), new(.023f, .151f), new(.056f, .150f), new(.092f, .145f),
            new(.128f, .135f), new(.16f, .117f), new(.183f, .095f), new(.199f, .067f),
            new(.209f, .033f), new(.211f, 0f)
        };

        private readonly Dictionary<WorkshopTarget, Vector3[]> miniatureShape = new();
        private GameObject placementRing;
        private Vector3 placementPosition;
        private Vector3 savedPlacement;
        private bool placementValid;
        private Vector2 benchOrbit;
        private float benchZoom;
        private float inspectZoom = 1f;

        internal bool IsPlacingFigurine => IsOverhead && staged && held?.Part?.slot is Slot.Center or Slot.Accent;

        private void SetUpPlacement()
        {
            placementRing = Instantiate(sockets[(int)Slot.Accent].marker, globe.transform);
            placementRing.name = "Free placement";
            placementRing.SetActive(false);
            var vertices = new List<Vector3>();
            var unique = new HashSet<Vector3>();
            foreach (var piece in pieces.Values)
            {
                if (piece.Part.slot is not (Slot.Center or Slot.Accent)) continue;
                unique.Clear();
                foreach (var filter in piece.GetComponentsInChildren<MeshFilter>())
                {
                    if (!filter.sharedMesh.isReadable) continue;
                    filter.sharedMesh.GetVertices(vertices);
                    var toPiece = piece.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                    foreach (var vertex in vertices)
                        unique.Add(toPiece.MultiplyPoint3x4(vertex));
                }
                var shape = new Vector3[unique.Count];
                unique.CopyTo(shape);
                miniatureShape.Add(piece, shape);
            }
        }

        private void UpdatePlacement(Vector2 point, bool available)
        {
            placementValid = false;
            if (!available || !IsPlacingFigurine || !Assembly.CanPlace(held.Part, held.Part.slot)) return;
            var ray = eyes.ScreenPointToRay(point);
            float height = sockets[(int)held.Part.slot].transform.localPosition.y;
            var plane = new Plane(globe.transform.up, globe.transform.TransformPoint(Vector3.up * height));
            if (!plane.Raycast(ray, out float depth)) return;

            Vector3 local = globe.transform.InverseTransformPoint(ray.GetPoint(depth));
            Vector3 original = sockets[(int)held.Part.slot].transform.localPosition;
            bool nearDefault = (local - original).sqrMagnitude < .017f * .017f;
            if (nearDefault) local = original;
            Slot neighborSlot = held.Part.slot == Slot.Center ? Slot.Accent : Slot.Center;
            var neighbor = Assembly[neighborSlot];
            var other = neighbor == null ? null : pieces[neighbor];
            var orientation = Quaternion.Inverse(globe.transform.rotation) * heldRotation;
            if (!ValidMiniaturePosition(local, orientation, other) &&
                (!nearDefault || !FindNearbyPosition(original, orientation, other, out local))) return;

            placementValid = true;
            placementPosition = globe.transform.TransformPoint(local);
            placementRing.transform.localPosition = local + Vector3.up * .016f;
            placementRing.transform.localScale = Vector3.one * ((Footprint(held) + .012f) / .049f);
        }

        private bool FindNearbyPosition(Vector3 origin, Quaternion rotation, WorkshopTarget other, out Vector3 local)
        {
            for (int ring = 1; ring <= 3; ring++)
            for (int spoke = 0; spoke < 12; spoke++)
            {
                float angle = spoke * Mathf.PI / 6f;
                local = origin + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * (.009f * ring);
                if (ValidMiniaturePosition(local, rotation, other)) return true;
            }
            local = origin;
            return false;
        }

        private bool ValidMiniaturePosition(Vector3 local, Quaternion rotation, WorkshopTarget other)
        {
            float footprint = Footprint(held);
            float limit = .147f - footprint;
            if (local.x * local.x + local.z * local.z > limit * limit) return false;
            if (other != null)
            {
                float spacing = footprint + Footprint(other);
                if ((local - other.transform.localPosition).sqrMagnitude < spacing * spacing) return false;
            }
            Vector3 scale = MiniatureScale(held);
            foreach (var vertex in miniatureShape[held])
            {
                var point = local + rotation * Vector3.Scale(vertex, scale);
                float radius = ShellRadius(point.y) + .001f;
                if (point.x * point.x + point.z * point.z > radius * radius) return false;
            }
            return true;
        }

        private static float ShellRadius(float height)
        {
            float aboveSeal = height - .064f;
            for (int index = 1; index < glassProfile.Length; index++)
            {
                var upper = glassProfile[index];
                if (aboveSeal > upper.x) continue;
                var lower = glassProfile[index - 1];
                return Mathf.Lerp(lower.y, upper.y, Mathf.InverseLerp(lower.x, upper.x, aboveSeal));
            }
            return 0f;
        }

        private static float Footprint(WorkshopTarget target)
        {
            var size = Vector3.Scale(((BoxCollider)target.hitbox).size, MiniatureScale(target));
            return Mathf.Max(size.x, size.z) * .41f;
        }

        private static Vector3 MiniatureScale(WorkshopTarget target)
        {
            var size = Vector3.Scale(((BoxCollider)target.hitbox).size, target.HomeScale);
            return target.HomeScale * Mathf.Min(1f, .133f / Mathf.Max(size.x, size.z));
        }

        private void OrbitBench(Vector2 delta)
        {
            float scale = 720f / Mathf.Max(360, Screen.height);
            benchOrbit.x = Mathf.Clamp(benchOrbit.x + delta.x * scale * .22f, -48f, 48f);
            benchOrbit.y = Mathf.Clamp(benchOrbit.y - delta.y * scale * .13f, -22f, 11f);
        }

        private Pose BenchPose()
        {
            var rotation = Quaternion.AngleAxis(benchOrbit.x, Vector3.up) *
                Quaternion.AngleAxis(benchOrbit.y, benchView.right);
            var pivot = globe.Home.position + Vector3.up * .08f;
            return new Pose(pivot + rotation * (benchView.position - pivot), rotation * benchView.rotation);
        }

        private void AdjustZoom(float wheel)
        {
            if (wheel == 0f || ReadingNote || Busy || Dialogue != Dialogue.None || pouring) return;
            float step = Mathf.Clamp(wheel, -1f, 1f);
            if (IsOverhead && (held == null || staged))
                benchZoom = Mathf.Clamp(benchZoom + step * 5f, -8f, 22f);
            else if (held != null)
                inspectZoom = Mathf.Clamp(inspectZoom + step * .12f, .78f, 1.48f);
        }

        private void SetReadingNote(bool open)
        {
            EndPour();
            ReadingNote = open;
            placementValid = false;
            SetHover(null);
            if (open)
            {
                notebook.hitbox.enabled = false;
                WriteNotebook();
            }
        }

        private void UpdateNotePose(float step)
        {
            var pose = notebook.Home;
            if (ReadingNote)
            {
                var cameraTransform = eyes.transform;
                var box = (BoxCollider)notebook.hitbox;
                var rotation = Quaternion.LookRotation(cameraTransform.up, -cameraTransform.forward);
                float halfFov = Mathf.Tan(eyes.fieldOfView * Mathf.Deg2Rad / 2f);
                float depth = Mathf.Clamp(box.size.z * .96f / (.86f * halfFov), .24f, .90f);
                pose = new Pose(cameraTransform.TransformPoint(0, 0, depth) - rotation * box.center, rotation);
            }
            else if (notebook.hitbox.enabled)
                return;
            else if ((notebook.transform.position - pose.position).sqrMagnitude < .000004f)
            {
                notebook.SetPose(pose);
                notebook.hitbox.enabled = true;
                return;
            }
            notebook.SetPose(new Pose(Vector3.Lerp(notebook.transform.position, pose.position, step),
                Quaternion.Slerp(notebook.transform.rotation, pose.rotation, step)));
        }

        private float GlobeFramingDepth(Vector3 halfBounds, float halfFov, Vector2 offset)
        {
            var orientation = Quaternion.Inverse(eyes.transform.rotation) * heldRotation;
            float depth = 0f;
            for (int corner = 0; corner < 8; corner++)
            {
                var point = orientation * new Vector3(
                    (corner & 1) == 0 ? halfBounds.x : -halfBounds.x,
                    (corner & 2) == 0 ? halfBounds.y : -halfBounds.y,
                    (corner & 4) == 0 ? halfBounds.z : -halfBounds.z);
                float vertical = Mathf.Abs(point.y + offset.y) / (halfFov * .90f);
                float horizontal = Mathf.Abs(point.x + offset.x) / (halfFov * eyes.aspect * .90f);
                depth = Mathf.Max(depth, Mathf.Max(vertical, horizontal) - point.z);
            }
            return depth;
        }

        internal static string WrapSlip(string text)
        {
            var result = new System.Text.StringBuilder();
            int length = 0;
            foreach (string word in text.Split(new[] { ' ', '\n' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                if (length > 0)
                {
                    if (length + word.Length >= 29)
                    {
                        result.Append('\n');
                        length = 0;
                    }
                    else
                    {
                        result.Append(' ');
                        length++;
                    }
                }
                result.Append(word);
                length += word.Length;
            }
            return result.ToString();
        }
    }
}
