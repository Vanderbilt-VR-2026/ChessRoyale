using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace ChessRoyale.Home
{
    /// <summary>
    /// Editor-only testing aid: lets you drag the homepage pieces with the mouse when no headset is active.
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
            if (mouse == null || camera == null)
                return;

            Ray ray = camera.ScreenPointToRay(mouse.position.ReadValue());
            if (mouse.leftButton.wasPressedThisFrame && Physics.Raycast(ray, out RaycastHit hit, 50f))
            {
                HomepagePiece piece = hit.collider.GetComponentInParent<HomepagePiece>();
                if (piece != null && !piece.IsBusy)
                {
                    dragged = piece;
                    // Drag across the (tilted) board plane, a little above the squares.
                    planeNormal = piece.transform.parent.up;
                    planePoint = piece.transform.position + planeNormal * 0.15f;
                    dragged.BeginHold();
                }
            }

            if (dragged == null)
                return;

            Plane plane = new Plane(planeNormal, planePoint);
            if (plane.Raycast(ray, out float distance))
                dragged.MoveHeldTo(ray.GetPoint(distance));

            if (mouse.leftButton.wasReleasedThisFrame)
            {
                dragged.EndHold();
                dragged = null;
            }
        }
    }
}
