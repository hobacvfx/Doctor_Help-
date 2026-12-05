using System.Collections.Generic;
using UnityEngine;

namespace DoctorHelp
{
    // A code-native bubble variant: same cream/outline styling, with a centred bottom tail.
    // The existing SpriteRenderer remains the layout bounds; an authored child draws this geometry.
    [DefaultExecutionOrder(200), RequireComponent(typeof(SpriteRenderer))]
    public sealed class CenteredDialogueBubble : MonoBehaviour
    {
        [SerializeField] private MeshFilter surface;
        [SerializeField] private MeshRenderer surfaceRenderer;
        [SerializeField] private Color fill = new Color(.867f, .820f, .773f, 1f);
        [SerializeField] private Color outline = new Color(.43f, .39f, .36f, 1f);
        [SerializeField, Min(.001f)] private float border = .035f;
        [SerializeField, Min(.01f)] private float cornerRadius = .25f;
        [SerializeField, Min(.01f)] private float tailWidth = .48f;
        [SerializeField, Min(.01f)] private float tailHeight = .30f;
        [SerializeField, Min(0)] private float headGap = .15f;
        [SerializeField] private Vector4 contentInsetPixels = new Vector4(22, 20, 22, 20);
        private SpriteRenderer source;
        private Mesh mesh;
        private Vector2 previousSize;
        internal float HeadGap => headGap;
        internal Vector4 ContentInsetPixels => contentInsetPixels;
        internal Vector2 TailOffset(Vector2 size) => new Vector2(0, -size.y * .5f - tailHeight);
        private void Awake()
        {
            source = GetComponent<SpriteRenderer>();
            source.forceRenderingOff = true;
            mesh = new Mesh { name = "Centered dialogue outline", hideFlags = HideFlags.DontSave };
            if (surface != null) surface.sharedMesh = mesh;
            Refresh();
        }
        private void LateUpdate() => Refresh();
        private void Refresh()
        {
            if (source == null || mesh == null || surfaceRenderer == null) return;
            surfaceRenderer.sortingLayerID = source.sortingLayerID;
            surfaceRenderer.sortingOrder = source.sortingOrder;
            if (source.size == previousSize && mesh.vertexCount > 0) return;
            previousSize = source.size;
            var vertices = new List<Vector3>(); var colors = new List<Color>(); var indices = new List<int>();
            AddShape(source.size, cornerRadius, tailWidth, tailHeight, outline, vertices, colors, indices);
            AddShape(source.size - Vector2.one * border * 2, Mathf.Max(.001f, cornerRadius - border),
                Mathf.Max(.01f, tailWidth - border * 2), Mathf.Max(.01f, tailHeight - border), fill, vertices, colors, indices);
            mesh.Clear(); mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(indices, 0); mesh.RecalculateBounds();
        }
        private static void AddShape(Vector2 size, float radius, float width, float height, Color color,
            List<Vector3> vertices, List<Color> colors, List<int> indices)
        {
            float x = Mathf.Max(.01f, size.x * .5f), y = Mathf.Max(.01f, size.y * .5f);
            float r = Mathf.Min(radius, x, y), halfTail = Mathf.Min(width * .5f, x - r);
            var path = new List<Vector3>();
            Arc(path, new Vector2(-x + r, y - r), r, 90);
            Arc(path, new Vector2(-x + r, -y + r), r, 180);
            path.Add(new Vector3(-halfTail, -y)); path.Add(new Vector3(0, -y - height)); path.Add(new Vector3(halfTail, -y));
            Arc(path, new Vector2(x - r, -y + r), r, 270);
            Arc(path, new Vector2(x - r, y - r), r, 0);
            int center = vertices.Count; vertices.Add(Vector3.zero); colors.Add(color);
            foreach (var point in path) { vertices.Add(point); colors.Add(color); }
            for (int i = 0; i < path.Count; i++) { indices.Add(center); indices.Add(center + i + 1); indices.Add(center + (i + 1) % path.Count + 1); }
        }
        private static void Arc(List<Vector3> path, Vector2 center, float radius, float degrees)
        {
            for (int i = 0; i <= 8; i++) { float a = (degrees + i * 90f / 8f) * Mathf.Deg2Rad; path.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius); }
        }
        private void OnDestroy()
        {
            if (source != null) source.forceRenderingOff = false;
            if (mesh != null) Destroy(mesh);
        }
    }
}
