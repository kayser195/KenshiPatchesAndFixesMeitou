using System.Numerics;

namespace KenshiPatchesAndFixesMeitou.Lamps;

/// <summary>
/// One mesh's triangles in a box tree, for finding how far a ray gets before it meets the mesh (from either side).
/// </summary>
sealed class MeshTree
{
    /// <summary>
    /// A box: a leaf with <see cref="Count"/> triangles from <see cref="First"/>, or (count 0) the parent of the two boxes from there.
    /// </summary>
    struct Node
    {
        public Vector3 Min, Max;
        public int First, Count;
    }

    const int LeafSize = 4, MaxDepth = 48;

    /// <summary>
    /// Three per triangle: a corner and the two edges from it.
    /// </summary>
    readonly Vector3[] _triangles;
    readonly Node[] _nodes;

    /// <param name="corners">Three corners per triangle.</param>
    public MeshTree(Vector3[] corners)
    {
        int count = corners.Length / 3;
        var order = new int[count];
        var centres = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            order[i] = i;
            centres[i] = (corners[3 * i] + corners[3 * i + 1] + corners[3 * i + 2]) / 3;
        }

        var nodes = new List<Node> { default };
        var open = new Stack<(int Node, int First, int Count, int Depth)>();
        open.Push((0, 0, count, 0));
        while (open.TryPop(out var at))
        {
            Vector3 min = new(float.MaxValue), max = new(float.MinValue), low = min, high = max;
            for (int i = at.First; i < at.First + at.Count; i++)
            {
                int t = order[i];
                for (int k = 0; k < 3; k++)
                {
                    min = Vector3.Min(min, corners[3 * t + k]);
                    max = Vector3.Max(max, corners[3 * t + k]);
                }
                low = Vector3.Min(low, centres[t]);
                high = Vector3.Max(high, centres[t]);
            }

            var node = new Node { Min = min, Max = max, First = at.First, Count = at.Count };
            var span = high - low;
            if (at.Count > LeafSize && at.Depth < MaxDepth && span != Vector3.Zero)
            {
                int axis = span.X >= span.Y && span.X >= span.Z ? 0 : span.Y >= span.Z ? 1 : 2;
                Array.Sort(order, at.First, at.Count, Comparer<int>.Create((a, b) => centres[a][axis].CompareTo(centres[b][axis])));
                int half = at.Count / 2, children = nodes.Count;
                nodes.Add(default);
                nodes.Add(default);
                open.Push((children, at.First, half, at.Depth + 1));
                open.Push((children + 1, at.First + half, at.Count - half, at.Depth + 1));
                node.First = children;
                node.Count = 0;
            }
            nodes[at.Node] = node;
        }

        _nodes = [.. nodes];
        _triangles = new Vector3[3 * count];
        for (int i = 0; i < count; i++)
        {
            var a = corners[3 * order[i]];
            _triangles[3 * i] = a;
            _triangles[3 * i + 1] = corners[3 * order[i] + 1] - a;
            _triangles[3 * i + 2] = corners[3 * order[i] + 2] - a;
        }
    }

    /// <summary>
    /// How many <paramref name="direction"/>s from <paramref name="origin"/> the nearest triangle is, past <paramref name="from"/> and before
    /// <paramref name="to"/>; <paramref name="to"/> when none is.
    /// </summary>
    public float Hit(Vector3 origin, Vector3 direction, float from, float to)
    {
        if (_triangles.Length == 0) return to;

        // A direction along an axis plane: a hair off zero, so a box the origin touches gives no 0 x infinity.
        static float Inverse(float d) => 1 / (d == 0 ? 1e-20f : d);
        Vector3 inverse = new(Inverse(direction.X), Inverse(direction.Y), Inverse(direction.Z));
        Span<int> open = stackalloc int[MaxDepth * 2 + 4];
        int count = 0;
        open[count++] = 0;
        while (count > 0)
        {
            ref readonly var node = ref _nodes[open[--count]];
            if (Enter(node, origin, inverse, to) > to) continue;

            if (node.Count == 0)
            {
                // The nearer box last, so it is looked at first and shortens the ray for the other.
                float a = Enter(_nodes[node.First], origin, inverse, to), b = Enter(_nodes[node.First + 1], origin, inverse, to);
                int near = a <= b ? node.First : node.First + 1, far = a <= b ? node.First + 1 : node.First;
                if (MathF.Max(a, b) <= to) open[count++] = far;
                if (MathF.Min(a, b) <= to) open[count++] = near;
                continue;
            }

            for (int i = node.First; i < node.First + node.Count; i++)
            {
                Vector3 e1 = _triangles[3 * i + 1], e2 = _triangles[3 * i + 2], p = Vector3.Cross(direction, e2);
                float det = Vector3.Dot(e1, p);
                if (det == 0) continue;

                float inv = 1 / det;
                var s = origin - _triangles[3 * i];
                float u = Vector3.Dot(s, p) * inv;
                if (u < 0 || u > 1) continue;
                var q = Vector3.Cross(s, e1);
                float v = Vector3.Dot(direction, q) * inv;
                if (v < 0 || u + v > 1) continue;
                float t = Vector3.Dot(e2, q) * inv;
                if (t > from && t < to) to = t;
            }
        }
        return to;
    }

    /// <summary>
    /// Where the ray enters the box; float.MaxValue when it misses it before <paramref name="to"/>.
    /// </summary>
    static float Enter(in Node node, Vector3 origin, Vector3 inverse, float to)
    {
        Vector3 a = (node.Min - origin) * inverse, b = (node.Max - origin) * inverse;
        Vector3 near = Vector3.Min(a, b), far = Vector3.Max(a, b);
        float enter = MathF.Max(MathF.Max(near.X, near.Y), MathF.Max(near.Z, 0)), leave = MathF.Min(MathF.Min(far.X, far.Y), MathF.Min(far.Z, to));
        return enter <= leave ? enter : float.MaxValue;
    }
}
