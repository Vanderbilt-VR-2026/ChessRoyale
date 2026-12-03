using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace ChessRoyale.Home
{
    /// <summary>
    /// Provides an angled homepage view and mouse dragging in the editor without a headset.
    /// Does nothing on device.
    /// </summary>
    public sealed class HomepageMouseDrag : MonoBehaviour
    {
        private HomepagePiece dragged;
        private Vector3 planeNormal;
        private Vector3 planePoint;

        private void Update()
        {
            // Only when no real headset is tracking (XR can be "active" in the editor without one).
            if (!Application.isEditor || InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid)
                return;

            Mouse mouse = Mouse.current;
            Camera camera = Camera.main;
            if (camera == null)
                return;

            Vector3 viewPosition = new Vector3(1.2f, 5.45f, -1.8f);
            Vector3 viewTarget = new Vector3(0f, 0.7f, 2.8f);
            camera.transform.SetPositionAndRotation(viewPosition, Quaternion.LookRotation(viewTarget - viewPosition));

            if (mouse == null)
                return;

            Ray ray = camera.ScreenPointToRay(mouse.position.ReadValue());
            if (mouse.leftButton.wasPressedThisFrame && Physics.Raycast(ray, out RaycastHit hit, 50f))
            {
                HomepagePiece piece = hit.collider.GetComponentInParent<HomepagePiece>();
                if (piece != null && !piece.IsBusy)
                {
                    dragged = piece;
                    planeNormal = piece.transform.parent.up;
                    planePoint = piece.transform.position;
                    dragged.BeginHold();
                }
            }

            if (dragged == null)
                return;

            Plane plane = new Plane(planeNormal, planePoint);
            if (plane.Raycast(ray, out float distance))
                dragged.MoveHeldTo(ray.GetPoint(distance) + planeNormal * 0.15f);

            if (mouse.leftButton.wasReleasedThisFrame)
            {
                dragged.EndHold();
                dragged = null;
            }
        }
    }
}
