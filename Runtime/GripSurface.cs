using System.Collections.Generic;
using UnityEngine;

namespace Unstrung
{
    /// <summary>
    /// What a hand closes on: the drawn meshes or the colliders of something held, near the hand, in the hand's own
    /// space (palm down -Y, fingers +Z). Fill it for the pose the hand will hold at, then ask for distances.
    /// A hand of another size has its scale in the matrix it is given; everything stays in the hand's own units.
    /// Meshes that can't be read at runtime count as their bounding box.
    /// </summary>
    public sealed class GripSurface
    {
        /// <summary>Only triangles within <see cref="Reach"/> of this (hand space) are kept: where fingers can get to.</summary>
        public static readonly Vector3 Centre = new Vector3(0f, -0.04f, 0.05f);
        public const float Reach = 0.16f;

        struct Triangle
        {
            public Vector3 a, ab, ac, normal, centre;
            public float radius;
        }

        Triangle[] triangles = new Triangle[64];
        int count;
        int nearest; // the last closest triangle: the next point asked about is usually close to it too
        readonly List<Collider> colliders = new List<Collider>();
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<int> indices = new List<int>();
        Matrix4x4 toWorld = Matrix4x4.identity;
        float handSize = 1f;

        public bool IsEmpty => count == 0 && colliders.Count == 0;
        public int TriangleCount => count;
        /// <summary>Some mesh couldn't be read and counts as its bounding box.</summary>
        public bool HasBoxes { get; private set; }

        public void Clear()
        {
            count = nearest = 0;
            HasBoxes = false;
            colliders.Clear();
        }

        /// <summary>Adds every drawn mesh under <paramref name="root"/>, for a hand at <paramref name="hand"/> (world).</summary>
        public void AddMeshes(Transform root, Matrix4x4 hand)
        {
            Matrix4x4 toHand = hand.inverse;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null || !filter.TryGetComponent(out MeshRenderer renderer) || !renderer.enabled) continue;
                AddMesh(filter.sharedMesh, toHand * filter.transform.localToWorldMatrix);
            }
        }

        /// <summary>Adds a mesh already placed in the hand's space by <paramref name="matrix"/>.</summary>
        public void AddMesh(Mesh mesh, Matrix4x4 matrix)
        {
            Bounds b = mesh.bounds;
            if (!Near(b, matrix)) return;
            bool flipped = matrix.determinant < 0f;
            if (!mesh.isReadable)
            {
                HasBoxes = true;
                AddBox(b, matrix, flipped);
                return;
            }
            mesh.GetVertices(vertices);
            for (int i = 0; i < vertices.Count; i++) vertices[i] = matrix.MultiplyPoint3x4(vertices[i]);
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                if (mesh.GetTopology(sub) != MeshTopology.Triangles) continue;
                mesh.GetTriangles(indices, sub);
                for (int i = 0; i + 2 < indices.Count; i += 3)
                    AddTriangle(vertices[indices[i]], vertices[indices[i + 1]], vertices[indices[i + 2]], flipped);
            }
        }

        /// <summary>
        /// Uses colliders where they stand now (their transforms' poses), for a hand at <paramref name="hand"/> (world).
        /// Triggers and concave mesh colliders are left out.
        /// </summary>
        public void AddColliders(IReadOnlyList<Collider> held, Matrix4x4 hand)
        {
            toWorld = hand;
            handSize = Mathf.Max(1e-4f, hand.lossyScale.x);
            if (held == null) return;
            for (int i = 0; i < held.Count; i++)
            {
                var c = held[i];
                if (c == null || !c.enabled || c.isTrigger || c is MeshCollider { convex: false }) continue;
                if (c is BoxCollider || c is SphereCollider || c is CapsuleCollider || c is MeshCollider) colliders.Add(c);
            }
        }

        static bool Near(Bounds b, Matrix4x4 m)
        {
            Vector3 centre = m.MultiplyPoint3x4(b.center);
            Vector3 e = b.extents;
            // The box's reach along each of the hand's axes.
            for (int axis = 0; axis < 3; axis++)
            {
                float half = Mathf.Abs(m[axis, 0]) * e.x + Mathf.Abs(m[axis, 1]) * e.y + Mathf.Abs(m[axis, 2]) * e.z;
                if (Mathf.Abs(centre[axis] - Centre[axis]) - half > Reach) return false;
            }
            return true;
        }

        void AddBox(Bounds b, Matrix4x4 m, bool flipped)
        {
            for (int axis = 0; axis < 3; axis++)
            {
                int j = (axis + 1) % 3, k = (axis + 2) % 3;
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 Corner(int p, int q)
                    {
                        Vector3 v = Vector3.zero;
                        v[axis] = s; v[j] = p; v[k] = q;
                        return m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, v));
                    }
                    Vector3 c0 = Corner(-1, -1), c1 = Corner(1, -1), c2 = Corner(1, 1), c3 = Corner(-1, 1);
                    AddTriangle(c0, c1, c2, flipped ^ s < 0);
                    AddTriangle(c0, c2, c3, flipped ^ s < 0);
                }
            }
        }

        void AddTriangle(Vector3 a, Vector3 b, Vector3 c, bool flipped)
        {
            Vector3 centre = (a + b + c) / 3f;
            float radius = Mathf.Sqrt(Mathf.Max((a - centre).sqrMagnitude, Mathf.Max((b - centre).sqrMagnitude, (c - centre).sqrMagnitude)));
            if ((centre - Centre).magnitude - radius > Reach) return;
            Vector3 normal = Vector3.Cross(b - a, c - a);
            float size = normal.magnitude;
            if (size < 1e-12f) return;
            if (count == triangles.Length) System.Array.Resize(ref triangles, count * 2);
            triangles[count++] = new Triangle { a = a, ab = b - a, ac = c - a, normal = normal * ((flipped ? -1f : 1f) / size), centre = centre, radius = radius };
        }

        /// <summary>Distance from a point (hand space) to the surface; negative inside a mesh, 0 inside a collider.</summary>
        public float Distance(Vector3 p)
        {
            float best = float.MaxValue;
            if (count > 0)
            {
                int start = nearest;
                float bestSqr = float.MaxValue, bestDistance = float.MaxValue, bestSide = 0f;
                for (int n = -1; n < count; n++)
                {
                    if (n == start) continue;
                    int i = n < 0 ? start : n;
                    ref readonly Triangle t = ref triangles[i];
                    float room = bestDistance + t.radius;
                    if (bestDistance < float.MaxValue && (p - t.centre).sqrMagnitude > room * room) continue;
                    Vector3 off = p - ClosestOn(t, p);
                    float sqr = off.sqrMagnitude;
                    float side = Vector3.Dot(off, t.normal);
                    // On a shared edge or corner, the face seen most squarely decides which side the point is on.
                    if (sqr < bestSqr - 1e-10f || (sqr < bestSqr + 1e-10f && Mathf.Abs(side) > Mathf.Abs(bestSide)))
                    {
                        bestSqr = Mathf.Min(sqr, bestSqr);
                        bestDistance = Mathf.Sqrt(bestSqr);
                        bestSide = side;
                        nearest = i;
                    }
                }
                best = bestSide < 0f ? -bestDistance : bestDistance;
            }
            if (colliders.Count > 0)
            {
                Vector3 world = toWorld.MultiplyPoint3x4(p);
                for (int i = 0; i < colliders.Count; i++)
                {
                    var c = colliders[i];
                    if (c == null) continue;
                    Vector3 on = Physics.ClosestPoint(world, c, c.transform.position, c.transform.rotation);
                    best = Mathf.Min(best, (world - on).magnitude / handSize);
                }
            }
            return best;
        }

        /// <summary>First mesh surface a ray meets (hand space), or -1. Only faces looking back at the ray count.</summary>
        public float Raycast(Vector3 origin, Vector3 direction, float length)
        {
            float best = -1f;
            for (int i = 0; i < count; i++)
            {
                ref readonly Triangle t = ref triangles[i];
                float facing = Vector3.Dot(t.normal, direction);
                if (facing > -1e-6f) continue;
                float d = Vector3.Dot(t.a - origin, t.normal) / facing;
                if (d < 0f || d > length || (best >= 0f && d >= best)) continue;
                Vector3 v = origin + direction * d - t.a;
                float bb = Vector3.Dot(t.ab, t.ab), bc = Vector3.Dot(t.ab, t.ac), cc = Vector3.Dot(t.ac, t.ac);
                float vb = Vector3.Dot(v, t.ab), vc = Vector3.Dot(v, t.ac);
                float inv = 1f / (bb * cc - bc * bc);
                float s = (cc * vb - bc * vc) * inv, q = (bb * vc - bc * vb) * inv;
                if (s < -1e-4f || q < -1e-4f || s + q > 1.0001f) continue;
                best = d;
            }
            return best;
        }

        // Closest point on a triangle (Ericson, Real-Time Collision Detection).
        static Vector3 ClosestOn(in Triangle t, Vector3 p)
        {
            Vector3 ap = p - t.a;
            float d1 = Vector3.Dot(t.ab, ap), d2 = Vector3.Dot(t.ac, ap);
            if (d1 <= 0f && d2 <= 0f) return t.a;
            Vector3 bp = ap - t.ab;
            float d3 = Vector3.Dot(t.ab, bp), d4 = Vector3.Dot(t.ac, bp);
            if (d3 >= 0f && d4 <= d3) return t.a + t.ab;
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f) return t.a + t.ab * (d1 / (d1 - d3));
            Vector3 cp = ap - t.ac;
            float d5 = Vector3.Dot(t.ab, cp), d6 = Vector3.Dot(t.ac, cp);
            if (d6 >= 0f && d5 <= d6) return t.a + t.ac;
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f) return t.a + t.ac * (d2 / (d2 - d6));
            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f)
                return t.a + t.ab + (t.ac - t.ab) * ((d4 - d3) / (d4 - d3 + (d5 - d6)));
            float inv = 1f / (va + vb + vc);
            return t.a + t.ab * (vb * inv) + t.ac * (vc * inv);
        }
    }
}
