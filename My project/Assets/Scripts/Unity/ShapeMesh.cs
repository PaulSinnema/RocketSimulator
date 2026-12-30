using System.Collections.Generic;
using UnityEngine;

namespace RocketSim.Unity
{
    // A coloured flat mesh that is filled again whenever its shape changes.
    internal sealed class ShapeMesh
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<int> triangles = new List<int>();
        private readonly Mesh mesh;
        private readonly Material material;
        public Transform Transform { get; }
        // Height that is added to every new point.
        public float Lift;

        public ShapeMesh(string name, int order = 0)
        {
            var go = new GameObject(name); Transform = go.transform;
            mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            material = new Material(Shader.Find("Sprites/Default")); renderer.material = material; renderer.sortingOrder = order;
        }
        public int Order { set => Transform.GetComponent<MeshRenderer>().sortingOrder = value; }
        public void Fade(float visible) { Transform.gameObject.SetActive(visible > .01f); material.color = new Color(1, 1, 1, visible); }
        public void Destroy() { Object.Destroy(mesh); Object.Destroy(Transform.gameObject); }
        public void Clear() { vertices.Clear(); colors.Clear(); triangles.Clear(); }
        public int Vertex(float x, float y, Color color)
        {
            vertices.Add(new Vector3(x, y + Lift, 0)); colors.Add(color); return vertices.Count - 1;
        }
        public void Triangle(int a, int b, int c) { triangles.Add(a); triangles.Add(b); triangles.Add(c); }
        public void Triangle(Vector2 a, Vector2 b, Vector2 c, Color color) => Triangle(Vertex(a.x, a.y, color), Vertex(b.x, b.y, color), Vertex(c.x, c.y, color));
        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
        {
            Triangle(a, b, c, color);
            int first = vertices.Count - 3, last = Vertex(d.x, d.y, color); Triangle(first, first + 2, last);
        }
        // A round shape; squash makes it flatter.
        public void Disc(float x, float y, float radius, float squash, Color color, int sides = 9)
        {
            int center = Vertex(x, y, color);
            for (int i = 0; i < sides; i++) { float a = i * 2 * Mathf.PI / sides; Vertex(x + Mathf.Cos(a) * radius, y + Mathf.Sin(a) * radius * squash, color); }
            for (int i = 0; i < sides; i++) Triangle(center, center + 1 + i, center + 1 + (i + 1) % sides);
        }
        public void Apply()
        {
            mesh.Clear(); mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
        }
    }
}
