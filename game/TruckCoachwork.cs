using Godot;

namespace FaultlineDemo;

public partial class Faultline
{
    private Mesh? truckTire;
    private readonly Mesh?[] truckHubs = new Mesh?[2];

    private readonly record struct CabSection(float Y, float HalfWidth, float Front, float Rear, float Corner);

    private void BuildCoachwork(Node3D shell, int number, Material paint)
    {
        var panels = new TruckPanels();
        panels.Loft(paint,
            new(0.87f, 0.82f, -1.85f, -0.16f, 0.14f), new(1.01f, 0.99f, -2.01f, -0.075f, 0.15f),
            new(1.48f, 0.985f, -1.96f, -0.075f, 0.14f), new(1.64f, 0.93f, -1.88f, -0.135f, 0.13f));
        panels.Loft(truckTrim,
            new CabSection(1.635f, 0.927f, -1.875f, -0.13f, 0.15f),
            new CabSection(2.435f, 0.843f, -1.645f, -0.21f, 0.14f));
        panels.Loft(paint,
            new(2.39f, 0.865f, -1.67f, -0.16f, 0.15f), new(2.51f, 0.97f, -1.76f, -0.085f, 0.20f),
            new(2.59f, 0.953f, -1.755f, -0.10f, 0.21f), new(2.68f, 0.846f, -1.57f, -0.235f, 0.23f));
        panels.Loft(truckTrim,
            new(0.54f, 0.90f, -2.10f, -1.83f, 0.10f), new(0.62f, 1.085f, -2.243f, -1.81f, 0.14f),
            new(0.86f, 1.09f, -2.249f, -1.83f, 0.14f), new(0.975f, 1.025f, -2.19f, -1.87f, 0.15f));
        panels.Loft(ironwork,
            new(0.64f, 0.83f, -1.75f, 2.18f, 0.12f), new(0.83f, 0.87f, -1.86f, 2.34f, 0.11f),
            new(1.02f, 0.95f, -1.83f, 2.27f, 0.10f));
        panels.Loft(truckTrim,
            new(1.02f, 0.89f, 0.04f, 2.20f, 0.10f), new(1.13f, 0.98f, 0.0f, 2.24f, 0.10f),
            new(1.21f, 0.94f, 0.06f, 2.17f, 0.10f));

        panels.Glazing(truckTrim, truckGlass, new(-0.766f, 1.67f, -1.884f), new(-0.672f, 2.385f, -1.680f),
            new(0.672f, 2.385f, -1.680f), new(0.766f, 1.67f, -1.884f));
        panels.Glazing(truckTrim, truckGlass, new(0.38f, 1.91f, -0.115f), new(0.34f, 2.36f, -0.18f),
            new(-0.38f, 2.36f, -0.18f), new(-0.43f, 1.91f, -0.115f));
        foreach (int side in new[] { -1, 1 })
        {
            Vector3 a = new(side * 0.935f, 1.685f, -1.68f), b = new(side * 0.846f, 2.38f, -1.48f);
            Vector3 c = new(side * 0.848f, 2.38f, -0.393f), d = new(side * 0.935f, 1.685f, -0.30f);
            if (side > 0) panels.Glazing(truckTrim, truckGlass, a, b, c, d);
            else panels.Glazing(truckTrim, truckGlass, d, c, b, a);
            panels.Arch(side, TruckFrontAxle, truckTrim);
            panels.Arch(side, TruckRearAxle, truckTrim);
        }
        panels.Coupling(ironwork, galvanized);
        panels.Mount(shell);

        var details = new WarehouseMesh();
        details.Box(new(0, 1.27f, -2.006f), new(1.42f, 0.35f, 0.069f), truckTrim);
        for (int rib = 0; rib < 7; rib++)
            details.Box(new(0, 1.141f + rib * 0.043f, -2.046f), new(1.32f, 0.017f, 0.026f), galvanized);
        details.Box(new(0, 1.483f, -1.974f), new(0.45f, 0.087f, 0.037f), galvanized);
        details.Box(new(0, 0.77f, -2.257f), new(0.66f, 0.125f, 0.025f), ironwork);
        details.Box(new(0, 1.122f, 2.253f), new(1.05f, 0.15f, 0.020f), truckSafetyStripe);
        details.Box(new(0, 1.235f, 1.36f), new(1.06f, 0.07f, 0.75f), truckTrim);
        for (int strip = 0; strip < 9; strip++)
            details.Box(new(0, 1.211f, 0.15f + strip * 0.067f), new(1.18f, 0.024f, 0.026f), galvanized);
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side;
            details.Box(new(x * 0.78f, 0.901f, -2.207f), new(0.42f, 0.165f, 0.071f), ironwork);
            details.Box(new(x * 0.78f, 0.902f, -2.241f), new(0.335f, 0.093f, 0.025f), truckLens);
            details.Box(new(x * 0.86f, 0.903f, 2.309f), new(0.305f, 0.129f, 0.052f), truckTail);
            details.Box(new(x * 0.983f, 1.36f, -0.46f), new(0.024f, 0.164f, 0.49f), truckTrim);
            details.Box(new(x * 1.002f, 1.378f, -0.47f), new(0.035f, 0.030f, 0.20f), galvanized);
            details.Box(new(x * 1.028f, 1.107f, -0.85f), new(0.093f, 0.115f, 0.78f), paint);
            for (int step = 0; step < 2; step++)
            {
                float y = 0.48f + step * 0.25f;
                details.Box(new(x * 1.00f, y, -0.37f), new(0.31f, 0.055f, 0.50f), galvanized);
                for (int slot = -2; slot <= 2; slot++)
                    details.Box(new(x * 1.047f, y + 0.030f, -0.37f + slot * 0.082f),
                        new(0.17f, 0.008f, 0.024f), truckTrim);
            }
            details.Tube(new(x * 0.98f, 0.73f, -0.20f), new(x * 0.996f, 1.44f, -0.25f), 0.022f, galvanized);
            details.Tube(new(x * 0.84f, 2.24f, -1.54f), new(x * 1.25f, 2.24f, -1.65f), 0.026f, truckTrim);
            details.Tube(new(x * 1.25f, 2.24f, -1.65f), new(x * 1.25f, 2.03f, -1.61f), 0.024f, truckTrim);
            details.Box(new(x * 1.26f, 2.18f, -1.665f), new(0.155f, 0.31f, 0.125f), truckTrim);
            details.Box(new(x * 1.26f, 2.18f, -1.593f), new(0.12f, 0.26f, 0.020f), truckLens);
            Vector3 wiper = new(x * 0.35f, 1.72f, -1.882f);
            details.Tube(wiper, wiper + new Vector3(0.13f, 0.19f, 0.057f), 0.016f, truckTrim);
            details.Tube(wiper + new Vector3(-0.14f, 0.14f, 0.041f),
                wiper + new Vector3(0.29f, 0.23f, 0.065f), 0.015f, truckTrim);
            details.Tube(new(x * 0.74f, 0.82f, 0.15f), new(x * 0.74f, 0.82f, 0.88f), 0.173f, galvanized);
            details.Box(new(x * 0.968f, 0.75f, 1.95f), new(0.046f, 0.40f, 0.36f), dockRubber);
            YardLabel(shell, $"T{number:00}", new(x * 0.958f, 1.395f, -1.055f), 0.0061f,
                new Color("#e7e3d2"), new(0, side * 90, 0));
        }
        details.Tube(new(0.91f, 1.11f, 0.09f), new(0.91f, 2.39f, 0.09f), 0.060f, galvanized);
        details.Tube(new(0.91f, 1.27f, 0.09f), new(0.91f, 1.92f, 0.09f), 0.083f, ironwork);
        details.Tube(new(0.91f, 2.39f, 0.09f), new(0.91f, 2.49f, 0.235f), 0.057f, galvanized);
        details.Tube(new(0.62f, 2.64f, -0.53f), new(0.64f, 2.92f, -0.41f), 0.011f, truckTrim);
        details.Box(new(0, 2.69f, -0.65f), new(0.56f, 0.051f, 0.177f), truckTrim);
        details.Mount(shell, "Cab hardware and chassis");
        YardLabel(shell, "BREAKWATER", new(0, 1.479f, -2.002f), 0.0037f,
            new Color("#172025"), new(0, 180, 0));
        YardLabel(shell, $"YARD  {number:00}", new(0, 0.77f, -2.277f), 0.0048f,
            new Color("#ddd8c2"), new(0, 180, 0));
    }

    private void AddTruckWheel(Node3D wheel, float side)
    {
        truckTire ??= BuildTruckTire();
        wheel.AddChild(new MeshInstance3D { Mesh = truckTire });
        int index = side > 0 ? 1 : 0;
        if (truckHubs[index] == null)
        {
            var hardware = new WarehouseMesh();
            Vector3 Out(float x) => Vector3.Right * (side * x);
            hardware.Tube(Out(0.113f), Out(0.204f), 0.300f, truckTrim);
            hardware.Tube(Out(0.198f), Out(0.218f), 0.290f, galvanized);
            hardware.Tube(Out(0.215f), Out(0.223f), 0.259f, ironwork);
            hardware.Tube(Out(0.222f), Out(0.254f), 0.115f, galvanized);
            for (int lug = 0; lug < 10; lug++)
            {
                float angle = lug * Mathf.Tau / 10;
                Vector3 radial = new(0, Mathf.Cos(angle), Mathf.Sin(angle));
                hardware.Tube(Out(0.220f) + radial * 0.194f, Out(0.226f) + radial * 0.194f, 0.034f, truckTrim);
                hardware.Tube(Out(0.225f) + radial * 0.150f, Out(0.249f) + radial * 0.150f, 0.017f, galvanized, hex: true);
            }
            truckHubs[index] = hardware.Commit();
        }
        wheel.AddChild(new MeshInstance3D { Mesh = truckHubs[index] });
    }

    private static Mesh BuildTruckTire()
    {
        Vector2[] profile =
        [
            new(-0.201f, 0.268f), new(-0.218f, 0.314f), new(-0.216f, 0.364f), new(-0.198f, 0.405f),
            new(-0.167f, 0.423f), new(-0.114f, TruckTireRadius), new(0.114f, TruckTireRadius), new(0.167f, 0.423f),
            new(0.198f, 0.405f), new(0.216f, 0.364f), new(0.218f, 0.314f), new(0.201f, 0.268f)
        ];
        const int sides = 56;
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(new ShaderMaterial { Shader = GD.Load<Shader>("res://truck_tire.gdshader") });
        for (int ring = 0; ring < profile.Length - 1; ring++)
        for (int side = 0; side < sides; side++)
        {
            Vertex(ring, side);
            Vertex(ring + 1, side);
            Vertex(ring + 1, side + 1);
            Vertex(ring, side);
            Vertex(ring + 1, side + 1);
            Vertex(ring, side + 1);
        }
        surface.GenerateNormals();
        surface.GenerateTangents();
        return surface.Commit();

        void Vertex(int ring, int side)
        {
            float u = side / (float)sides;
            float angle = u * Mathf.Tau;
            Vector2 strip = profile[ring];
            surface.SetUV(new Vector2(u, ring / (float)(profile.Length - 1)));
            surface.AddVertex(new Vector3(strip.X, Mathf.Cos(angle) * strip.Y, Mathf.Sin(angle) * strip.Y));
        }
    }

    private sealed class TruckPanels
    {
        private readonly Dictionary<Material, SurfaceTool> surfaces = [];

        internal void Loft(Material material, params CabSection[] sections)
        {
            const int corners = 4, steps = 4, count = corners * steps;
            var rings = new Vector3[sections.Length][];
            for (int row = 0; row < sections.Length; row++)
            {
                CabSection section = sections[row];
                var ring = rings[row] = new Vector3[count];
                for (int corner = 0; corner < corners; corner++)
                for (int step = 0; step < steps; step++)
                {
                    bool right = corner is 0 or 3;
                    bool rear = corner < 2;
                    float angle = (corner + step / (float)(steps - 1)) * Mathf.Pi * 0.5f;
                    ring[corner * steps + step] = new Vector3(
                        (right ? 1 : -1) * (section.HalfWidth - section.Corner) + Mathf.Cos(angle) * section.Corner,
                        section.Y, (rear ? section.Rear - section.Corner : section.Front + section.Corner) +
                        Mathf.Sin(angle) * section.Corner);
                }
            }
            for (int row = 0; row < rings.Length - 1; row++)
            for (int point = 0; point < count; point++)
            {
                int next = (point + 1) % count;
                Vector3[] low = rings[row], high = rings[row + 1];
                Vector3 n0 = Normal(point), n1 = Normal(next);
                Vector3 face = (high[point] - low[point]).Cross(low[next] - low[point]).Normalized();
                Triangle(material, low[point], high[point], high[next], n0, n0, n1, face);
                Triangle(material, low[point], high[next], low[next], n0, n1, n1, face);

                Vector3 Normal(int index)
                {
                    Vector3 along = low[(index + 1) % count] - low[(index + count - 1) % count];
                    return (high[index] - low[index]).Cross(along).Normalized();
                }
            }
            Cap(rings[0], Vector3.Down);
            Cap(rings[^1].Reverse().ToArray(), Vector3.Up);

            void Cap(Vector3[] rim, Vector3 normal)
            {
                for (int index = 1; index < count - 1; index++)
                    Triangle(material, rim[0], rim[index], rim[index + 1], normal, normal, normal, normal);
            }
        }

        internal void Glazing(Material trim, Material glass, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 normal = (b - a).Cross(c - a).Normalized();
            Vector3[] corners = [a, b, c, d];
            var rounded = new Vector3[8];
            Vector3 center = (a + b + c + d) * 0.25f;
            for (int index = 0; index < corners.Length; index++)
            {
                rounded[index * 2] = corners[index].Lerp(corners[(index + 3) % 4], 0.085f);
                rounded[index * 2 + 1] = corners[index].Lerp(corners[(index + 1) % 4], 0.085f);
            }
            for (int index = 1; index < rounded.Length - 1; index++)
            {
                Triangle(trim, rounded[0], rounded[index], rounded[index + 1], normal, normal, normal, normal);
                Triangle(glass, Inset(0), Inset(index), Inset(index + 1), normal, normal, normal, normal);
            }
            Vector3 Inset(int index) => rounded[index].Lerp(center, 0.075f) + normal * 0.012f;
        }

        internal void Arch(int side, float axle, Material material)
        {
            for (int segment = 0; segment < 14; segment++)
            {
                float from = (segment + 0.2f) * Mathf.Pi / 14.4f;
                float to = (segment + 1.2f) * Mathf.Pi / 14.4f;
                Vector3 a = Point(1.12f, 0.53f, from), b = Point(1.12f, 0.53f, to);
                Vector3 c = Point(1.105f, 0.595f, to), d = Point(1.105f, 0.595f, from);
                Quad(material, a, b, c, d, Vector3.Right * side);
                Quad(material, d, c, Point(0.86f, 0.61f, to), Point(0.86f, 0.61f, from), Vector3.Up);
            }
            Vector3 Point(float x, float radius, float angle) =>
                new(side * x, 0.446f + Mathf.Sin(angle) * radius, axle + Mathf.Cos(angle) * radius);
        }

        internal void Coupling(Material body, Material wear)
        {
            const int count = 26;
            for (int index = 0; index < count; index++)
            {
                float a = Mathf.Lerp(2.04f, 7.41f, index / (float)count);
                float b = Mathf.Lerp(2.04f, 7.41f, (index + 1) / (float)count);
                Vector3 l = Point(0.56f, a, 1.35f), r = Point(0.56f, b, 1.35f);
                Quad(body, l, r, Point(0.135f, b, 1.35f), Point(0.135f, a, 1.35f), Vector3.Up);
                Quad(wear, l, Point(0.55f, a, 1.29f), Point(0.55f, b, 1.29f), r,
                    Point(1, (a + b) * 0.5f, 0) - new Vector3(0, 0, 1.33f));
                Quad(wear, Point(0.54f, a, 1.352f), Point(0.54f, b, 1.352f), Point(0.50f, b, 1.352f),
                    Point(0.50f, a, 1.352f), Vector3.Up);
            }
            static Vector3 Point(float radius, float angle, float height) =>
                new(Mathf.Cos(angle) * radius, height, 1.33f + Mathf.Sin(angle) * radius * 0.86f);
        }

        private void Quad(Material material, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            Vector3 normal = (b - a).Cross(c - a).Normalized();
            if (normal.Dot(outward) < 0)
            {
                (b, d) = (d, b);
                normal = -normal;
            }
            Triangle(material, a, b, c, normal, normal, normal, normal);
            Triangle(material, a, c, d, normal, normal, normal, normal);
        }

        private void Triangle(Material material, Vector3 a, Vector3 b, Vector3 c,
            Vector3 n0, Vector3 n1, Vector3 n2, Vector3 face)
        {
            if ((b - a).Cross(c - a).LengthSquared() < 1e-12f) return;
            if (!surfaces.TryGetValue(material, out SurfaceTool? surface))
            {
                surface = new SurfaceTool();
                surface.Begin(Mesh.PrimitiveType.Triangles);
                surfaces.Add(material, surface);
            }
            Vector3 axis = face.Abs();
            Add(a, n0);
            Add(c, n2);
            Add(b, n1);

            void Add(Vector3 point, Vector3 normal)
            {
                Vector2 uv = axis.Y >= axis.X && axis.Y >= axis.Z ? new(point.X, point.Z)
                    : axis.X >= axis.Z ? new(point.Z, -point.Y) : new(point.X, -point.Y);
                surface.SetUV(uv);
                surface.SetNormal(normal);
                surface.AddVertex(point);
            }
        }

        internal void Mount(Node3D shell)
        {
            var mesh = new ArrayMesh();
            foreach (var (material, surface) in surfaces)
            {
                surface.SetMaterial(material);
                surface.GenerateTangents();
                surface.Commit(mesh);
                surface.Dispose();
            }
            shell.AddChild(new MeshInstance3D { Name = "Shaped cab, fenders and coupling", Mesh = mesh });
        }
    }
}
