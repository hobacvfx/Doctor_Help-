using UnityEngine;
using UnityEngine.UI;

namespace DoctorHelp
{
    // Maps ordinary editable UI vertices to the photographed tray's four perspective corners.
    [DisallowMultipleComponent]
    public sealed class PerspectiveUiWarp : BaseMeshEffect
    {
        [SerializeField] private RectTransform surface;
        [SerializeField] private Vector2 bottomLeft, bottomRight, topRight, topLeft;
        private readonly Vector3[] focusCorners = new Vector3[4];

        // Tutorial focus must follow the warped readout, rather than its unwarped UI rectangle.
        internal bool TryGetScreenBounds(Camera camera, out Rect bounds)
        {
            bounds = default;
            if (!IsActive() || surface == null || camera == null || surface.rect.width <= 0 || surface.rect.height <= 0)
                return false;
            ((RectTransform)transform).GetWorldCorners(focusCorners);
            Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            foreach (var corner in focusCorners)
            {
                var local = surface.InverseTransformPoint(corner);
                var mapped = Project((local.x - surface.rect.xMin) / surface.rect.width,
                    (local.y - surface.rect.yMin) / surface.rect.height);
                var screen = camera.WorldToScreenPoint(surface.TransformPoint(mapped));
                if (screen.z <= 0) return false;
                min = Vector2.Min(min, screen);
                max = Vector2.Max(max, screen);
            }
            bounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return bounds.width > 0 && bounds.height > 0;
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || surface == null) return;
            Rect rect = surface.rect;
            if (rect.width <= 0 || rect.height <= 0) return;
            UIVertex vertex = default;
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref vertex, i);
                Vector3 point = surface.InverseTransformPoint(transform.TransformPoint(vertex.position));
                Vector2 mapped = Project((point.x - rect.xMin) / rect.width, (point.y - rect.yMin) / rect.height);
                vertex.position = transform.InverseTransformPoint(surface.TransformPoint(mapped));
                mesh.SetUIVertex(vertex, i);
            }
        }

        internal Vector2 Project(float u, float v)
        {
            var a = bottomLeft; var b = bottomRight; var c = topRight; var d = topLeft;
            float dx1 = b.x-c.x, dx2 = d.x-c.x, dx3 = a.x-b.x+c.x-d.x;
            float dy1 = b.y-c.y, dy2 = d.y-c.y, dy3 = a.y-b.y+c.y-d.y;
            float denominator = dx1*dy2-dx2*dy1;
            float g = 0, h = 0;
            if (Mathf.Abs(denominator) > .00001f)
            {
                g = (dx3*dy2-dx2*dy3) / denominator;
                h = (dx1*dy3-dx3*dy1) / denominator;
            }
            float divisor = g*u+h*v+1;
            return new Vector2(((b.x-a.x+g*b.x)*u+(d.x-a.x+h*d.x)*v+a.x)/divisor,
                ((b.y-a.y+g*b.y)*u+(d.y-a.y+h*d.y)*v+a.y)/divisor);
        }
    }
}
