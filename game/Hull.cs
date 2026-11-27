using Godot;

namespace FaultlineDemo;

internal sealed class Hull(List<Hull.Face> faces, Vector3 textureOffset = default)
{
    internal sealed record Face(List<Vector3> Points, bool Cut = false);
    internal sealed record Cell(Hull Shape, Vector3 Center, float Volume);

    private const float Epsilon = 0.00003f;
    private static readonly float MergeDistanceSquared = Epsilon * Epsilon * 4;
    internal readonly List<Face> Faces = faces;

    internal static Hull Box(Vector3 size)
    {
        Vector3 half = size * 0.5f;
        List<Vector3> corners = [
            new(-half.X, -half.Y, -half.Z), new(half.X, -half.Y, -half.Z),
            new(half.X, -half.Y, half.Z), new(-half.X, -half.Y, half.Z),
            new(-half.X, half.Y, -half.Z), new(half.X, half.Y, -half.Z),
            new(half.X, half.Y, half.Z), new(-half.X, half.Y, half.Z)
        ];
        return new Hull([
            At(0, 1, 2, 3), At(4, 7, 6, 5), At(0, 4, 5, 1),
            At(1, 5, 6, 2), At(2, 6, 7, 3), At(3, 7, 4, 0)
        ]);

        Face At(params int[] indices) => new(indices.Select(index => corners[index]).ToList());
    }

    internal List<Vector3> Vertices()
    {
        List<Vector3> vertices = [];
        foreach (Face face in Faces)
            foreach (Vector3 point in face.Points)
                AddUnique(vertices, point);
        return vertices;
    }

    internal (Vector3 Center, float Volume) Measure()
    {
        List<Vector3> vertices = Vertices();
        if (vertices.Count < 4) return (Vector3.Zero, 0);
        Vector3 inside = Vector3.Zero;
        foreach (Vector3 point in vertices) inside += point;
        inside /= vertices.Count;

        Vector3 moment = Vector3.Zero;
        float volume = 0;
        foreach (Face face in Faces)
        {
            Vector3 first = face.Points[0] - inside;
            for (int index = 1; index < face.Points.Count - 1; index++)
            {
                Vector3 second = face.Points[index] - inside;
                Vector3 third = face.Points[index + 1] - inside;
                float weight = Mathf.Abs(first.Dot(second.Cross(third))) / 6;
                moment += (first + second + third) * (weight * 0.25f);
                volume += weight;
            }
        }
        return (volume > 0 ? inside + moment / volume : inside, volume);
    }

    internal ArrayMesh Mesh(Material skin, Material cut)
    {
        var mesh = new ArrayMesh();
        Surface(false, skin);
        Surface(true, cut);
        return mesh;

        void Surface(bool isCut, Material material)
        {
            var surface = new SurfaceTool();
            surface.Begin(MeshPrimitive);
            surface.SetMaterial(material);
            bool any = false;
            foreach (Face face in Faces)
            {
                if (face.Cut != isCut) continue;
                List<Vector3> points = face.Points;
                Vector3 first = points[0];
                for (int index = 1; index < points.Count - 1; index++)
                {
                    Vector3 normal = (points[index] - first).Cross(points[index + 1] - first);
                    if (normal.LengthSquared() < 1e-12f) continue;
                    normal = normal.Normalized();
                    Vertex(first, normal);
                    Vertex(points[index + 1], normal);
                    Vertex(points[index], normal);
                    any = true;
                }
            }
            if (!any) return;
            if (material is ShaderMaterial or BaseMaterial3D { NormalEnabled: true }) surface.GenerateTangents();
            surface.Commit(mesh);

            void Vertex(Vector3 point, Vector3 normal)
            {
                Vector3 p = point + textureOffset;
                Vector3 axis = normal.Abs();
                Vector2 uv = axis.Y >= axis.X && axis.Y >= axis.Z
                    ? new Vector2(p.X, p.Z)
                    : axis.X >= axis.Z ? new Vector2(p.Z, -p.Y) : new Vector2(p.X, -p.Y);
                surface.SetNormal(normal);
                surface.SetUV(uv);
                surface.AddVertex(point);
            }
        }
    }

    private const Mesh.PrimitiveType MeshPrimitive = Godot.Mesh.PrimitiveType.Triangles;

    internal List<Cell> Fracture(Vector3 impact, int count, RandomNumberGenerator random)
    {
        List<Vector3> vertices = Vertices();
        (Vector3 center, float volume) = Measure();
        if (volume <= 0) return [];
        Vector3 min = vertices[0], max = vertices[0];
        foreach (Vector3 point in vertices)
        {
            min = min.Min(point);
            max = max.Max(point);
        }
        Vector3 size = max - min;
        Vector3 anchor = impact.Clamp(min, max).Lerp(center, 0.18f);
        List<Vector3> sites = [anchor];
        for (int index = 1; index < count; index++)
        {
            Vector3 candidate = min + size * new Vector3(random.Randf(), random.Randf(), random.Randf());
            if (index <= count / 2) candidate = candidate.Lerp(anchor, 0.47f);
            candidate = candidate.Lerp(center, 0.04f);
            AddUnique(sites, candidate);
        }

        List<Cell> cells = [];
        for (int index = 0; index < sites.Count; index++)
        {
            Hull? cell = this;
            for (int other = 0; other < sites.Count && cell != null; other++)
            {
                if (other == index) continue;
                Vector3 axis = (sites[other] - sites[index]).Normalized();
                cell = cell.Clip(axis, axis.Dot((sites[other] + sites[index]) * 0.5f));
            }
            if (cell == null) continue;
            (Vector3 centroid, float cellVolume) = cell.Measure();
            if (cellVolume < Mathf.Max(0.000035f, volume * 0.0003f)) continue;
            var localFaces = cell.Faces.Select(face =>
                new Face(face.Points.Select(point => point - centroid).ToList(), face.Cut)).ToList();
            cells.Add(new Cell(new Hull(localFaces, textureOffset + centroid), centroid, cellVolume));
        }
        return cells;
    }

    private Hull? Clip(Vector3 normal, float offset)
    {
        List<Face> kept = [];
        List<Vector3> cap = [];
        bool cut = false;
        foreach (Face face in Faces)
        {
            List<Vector3> polygon = [];
            Vector3 previous = face.Points[^1];
            float previousDistance = normal.Dot(previous) - offset;
            if (Mathf.Abs(previousDistance) <= Epsilon) previousDistance = 0;
            foreach (Vector3 current in face.Points)
            {
                float distance = normal.Dot(current) - offset;
                if (Mathf.Abs(distance) <= Epsilon) distance = 0;
                if ((previousDistance > 0) != (distance > 0))
                {
                    Vector3 crossing = previous.Lerp(current, previousDistance / (previousDistance - distance));
                    AddUnique(polygon, crossing);
                    AddUnique(cap, crossing);
                }
                if (distance <= 0) AddUnique(polygon, current);
                else cut = true;
                previous = current;
                previousDistance = distance;
            }
            if (polygon.Count >= 3) kept.Add(new Face(polygon, face.Cut));
        }

        if (kept.Count == 0) return null;
        if (!cut) return this;
        if (cap.Count >= 3)
        {
            Vector3 centroid = Vector3.Zero;
            foreach (Vector3 point in cap) centroid += point;
            centroid /= cap.Count;
            Vector3 tangent = normal.Cross(Mathf.Abs(normal.Y) < 0.85f ? Vector3.Up : Vector3.Right).Normalized();
            Vector3 bitangent = normal.Cross(tangent);
            cap.Sort((left, right) => Angle(left).CompareTo(Angle(right)));
            kept.Add(new Face(cap, true));

            float Angle(Vector3 point) => Mathf.Atan2((point - centroid).Dot(bitangent), (point - centroid).Dot(tangent));
        }
        return kept.Count >= 4 ? new Hull(kept, textureOffset) : null;
    }

    private static void AddUnique(List<Vector3> points, Vector3 point)
    {
        foreach (Vector3 other in points)
            if (other.DistanceSquaredTo(point) <= MergeDistanceSquared) return;
        points.Add(point);
    }
}
