using UnityEngine;

namespace WonderGlobes
{
    public enum TargetRole { Piece, Socket, Mat, Notebook, Dome, Cradle, Globe, Tray, Visitor, Storage, Tools, Bell, Tablet }

    public sealed class WorkshopTarget : MonoBehaviour
    {
        public TargetRole role;
        public Slot slot;
        public string label;
        public Collider hitbox;
        public GameObject marker;
        public Part Part { get; set; }
        public Pose Home { get; private set; }
        public Transform HomeParent { get; private set; }
        public Vector3 HomeScale { get; private set; }

        public void RememberHome()
        {
            Home = new Pose(transform.position, transform.rotation);
            HomeParent = transform.parent;
            HomeScale = transform.localScale;
        }

        public void RestoreHome()
        {
            transform.SetParent(HomeParent, true);
            SetPose(Home);
            transform.localScale = HomeScale;
        }

        public void SetPose(Pose pose) => transform.SetPositionAndRotation(pose.position, pose.rotation);
    }
}
