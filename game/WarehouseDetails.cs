using Godot;

namespace FaultlineDemo;

public partial class Faultline
{
    // Each assembly follows its existing rigid body and uses one surface per material.
    private sealed class WarehouseMesh
    {
        private static readonly BoxMesh BoxShape = new() { Size = Vector3.One };
        private static readonly CylinderMesh RoundShape = new() { TopRadius = 0.5f, BottomRadius = 0.5f,
            Height = 1, RadialSegments = 16, Rings = 0 };
        private static readonly CylinderMesh HexShape = new() { TopRadius = 0.5f, BottomRadius = 0.5f,
            Height = 1, RadialSegments = 6, Rings = 0 };
        private static readonly CylinderMesh HoodShape = new() { TopRadius = 0.065f, BottomRadius = 0.5f,
            Height = 1, RadialSegments = 16, Rings = 0 };
        private readonly Dictionary<Material, SurfaceTool> surfaces = [];

        internal void Box(Vector3 center, Vector3 size, Material material, Vector3 rotation = default) =>
            Add(BoxShape, new Transform3D(Basis.FromEuler(rotation).ScaledLocal(size), center), material);

        internal void Brace(Vector3 from, Vector3 to, float width, float depth, Material material)
        {
            Vector3 axis = to - from;
            var basis = new Basis(new Quaternion(Vector3.Up, axis.Normalized()));
            Add(BoxShape, new Transform3D(basis.ScaledLocal(new Vector3(width, axis.Length(), depth)),
                (from + to) * 0.5f), material);
        }

        internal void Tube(Vector3 from, Vector3 to, float radius, Material material, bool hex = false)
        {
            Vector3 axis = to - from;
            float diameter = 2 * radius;
            var basis = new Basis(new Quaternion(Vector3.Up, axis.Normalized()));
            Add(hex ? HexShape : RoundShape, new Transform3D(
                basis.ScaledLocal(new Vector3(diameter, axis.Length(), diameter)), (from + to) * 0.5f), material);
        }

        internal void Hood(Vector3 center, float diameter, float height, Material material) =>
            Add(HoodShape, new Transform3D(Basis.FromScale(new Vector3(diameter, height, diameter)), center), material);

        private void Add(Mesh source, Transform3D transform, Material material)
        {
            if (!surfaces.TryGetValue(material, out SurfaceTool? surface))
            {
                surface = new SurfaceTool();
                surface.Begin(Mesh.PrimitiveType.Triangles);
                surfaces.Add(material, surface);
            }
            surface.AppendFrom(source, 0, transform);
        }

        internal void Mount(Node3D owner, string name)
            => owner.AddChild(new MeshInstance3D { Name = name, Mesh = Commit() });

        internal ArrayMesh Commit()
        {
            var mesh = new ArrayMesh();
            foreach (var (material, surface) in surfaces)
            {
                surface.SetMaterial(material);
                surface.Commit(mesh);
                surface.Dispose();
            }
            return mesh;
        }
    }

    private Material galvanized = null!, ironwork = null!, primer = null!, consoleGlass = null!;

    private void LoadWarehouseDetails()
    {
        if (smoke) return;
        galvanized = Plain(new Color("#8c9a9d"), 0.59f, 0.39f);
        ironwork = Plain(new Color("#3c4b50"), 0.39f, 0.58f);
        primer = Plain(new Color("#9d663d"), 0.31f, 0.52f);
        consoleGlass = Paint("#1c5058", 0.48f);
    }

    private void DetailRoofTruss(Piece truss, int bay)
    {
        if (smoke) return;
        var parts = new WarehouseMesh();
        float z = bay % 2 == 0 ? 0.30f : -0.30f;
        parts.Box(new Vector3(0, -0.18f, 0), new Vector3(21.76f, 0.083f, 0.64f), galvanized);
        parts.Box(new Vector3(0, -0.89f, z), new Vector3(19.2f, 0.14f, 0.24f), ironwork);
        for (int panel = -5; panel < 5; panel++)
        {
            float x = panel * 1.92f;
            Vector3 lower = new(x, -0.84f, z);
            Vector3 upper = new(x + 0.96f, -0.23f, z);
            Vector3 next = new(x + 1.92f, -0.84f, z);
            parts.Brace(lower, upper, 0.12f, 0.15f, ironwork);
            parts.Brace(upper, next, 0.12f, 0.15f, ironwork);
            if (panel % 2 == 0)
                parts.Box(lower + Vector3.Back * Mathf.Sign(z) * 0.10f, new Vector3(0.27f, 0.23f, 0.05f), primer);
        }
        parts.Brace(new Vector3(-10.54f, -0.19f, z), new Vector3(-9.57f, -0.85f, z), 0.16f, 0.19f, ironwork);
        parts.Brace(new Vector3(9.57f, -0.85f, z), new Vector3(10.54f, -0.19f, z), 0.16f, 0.19f, ironwork);

        float near = bay == 5 ? -0.55f : -3.0f;
        float far = bay == 0 ? 0.55f : 3.10f;
        var from = new Vector3(9.08f, -1.10f, near);
        var to = new Vector3(9.08f, -1.10f, far);
        parts.Tube(from, to, 0.43f, galvanized);
        parts.Tube(from, from + Vector3.Back * 0.10f, 0.48f, ironwork);
        parts.Tube(to - Vector3.Back * 0.10f, to, 0.48f, ironwork);
        parts.Tube(new Vector3(9.08f, -1.10f, -0.051f), new Vector3(9.08f, -1.10f, 0.051f), 0.466f, ironwork);
        for (int side = -1; side <= 1; side += 2)
        {
            float x = 9.08f + side * 0.42f;
            parts.Tube(new Vector3(x, -0.21f, 0), new Vector3(x, -1.51f, 0), 0.029f, ironwork);
        }
        parts.Box(new Vector3(9.08f, -1.54f, 0), new Vector3(0.95f, 0.065f, 0.14f), ironwork);
        for (int pipe = 0; pipe < 2; pipe++)
        {
            var a = new Vector3(-9.64f + pipe * 0.31f, -0.48f - pipe * 0.20f, near);
            var b = a with { Z = far };
            parts.Tube(a, b, 0.083f - pipe * 0.025f, pipe == 0 ? primer : galvanized);
            parts.Tube(a, a + Vector3.Back * 0.11f, 0.12f - pipe * 0.024f, ironwork);
        }
        if (bay == 0)
        {
            parts.Tube(new Vector3(-10.76f, 0.21f, 0.63f), new Vector3(10.76f, 0.21f, 0.63f), 0.13f, galvanized);
            for (int hanger = -5; hanger <= 5; hanger++)
                parts.Box(new Vector3(hanger * 2.10f, 0.20f, 0.45f), new Vector3(0.098f, 0.075f, 0.43f), ironwork);
        }
        parts.Mount(truss.Visual, "Truss web and suspended services");
    }

    private void DetailRoofMonitor(Piece roof)
    {
        if (smoke) return;
        var parts = new WarehouseMesh();
        parts.Box(new Vector3(-0.99f, 0.61f, 0), new Vector3(3.27f, 0.10f, 5.95f), shutters.Skin,
            new Vector3(0, 0, 0.276f));
        parts.Box(new Vector3(1.57f, 0.61f, 0), new Vector3(2.12f, 0.077f, 5.91f), glass.Skin,
            new Vector3(0, 0, -0.439f));
        parts.Tube(new Vector3(0.58f, 1.06f, -2.97f), new Vector3(0.58f, 1.06f, 2.97f), 0.089f, galvanized);
        for (int post = -2; post <= 2; post++)
        {
            float z = post * 1.46f;
            parts.Brace(new Vector3(0.60f, 1.06f, z), new Vector3(2.54f, 0.16f, z), 0.075f, 0.082f, ironwork);
        }
        for (int end = -1; end <= 1; end += 2)
        for (int louver = 0; louver < 6; louver++)
        {
            float y = 0.24f + louver * 0.121f;
            float left = -2.51f + (y - 0.18f) * 3.47f;
            float right = 2.50f - (y - 0.18f) * 2.05f;
            parts.Box(new Vector3((left + right) * 0.5f, y, end * 2.89f),
                new Vector3(right - left, 0.087f, 0.13f), ironwork, new Vector3(end * 0.24f, 0, 0));
        }
        parts.Mount(roof.Visual, "Raised clerestory");
    }

    private void DetailRoofVents(Piece roof)
    {
        if (smoke) return;
        var parts = new WarehouseMesh();
        for (int index = 0; index < 2; index++)
        {
            Vector3 basePoint = new(-0.68f + index * 1.30f, 0.107f, 0.38f - index * 0.73f);
            float height = index == 0 ? 0.89f : 0.66f;
            float radius = index == 0 ? 0.37f : 0.30f;
            parts.Tube(basePoint, basePoint + Vector3.Up * 0.075f, radius * 1.30f, ironwork);
            parts.Tube(basePoint, basePoint + Vector3.Up * (height - 0.09f), radius, galvanized);
            parts.Tube(basePoint + Vector3.Up * (height - 0.15f), basePoint + Vector3.Up * (height - 0.045f),
                radius * 1.09f, ironwork);
            parts.Hood(basePoint + Vector3.Up * (height + 0.055f), radius * 2.95f, 0.21f, galvanized);
        }
        parts.Mount(roof.Visual, "Roof exhaust cowls");
    }

    private void DetailColumn(Piece column, float inward)
    {
        if (smoke) return;
        var parts = new WarehouseMesh();
        parts.Box(new Vector3(0, -2.87f, 0), new Vector3(0.88f, 0.09f, 0.94f), ironwork);
        for (int side = -1; side <= 1; side += 2)
        for (int end = -1; end <= 1; end += 2)
        {
            Vector3 at = new(0.36f * side, -2.83f, 0.37f * end);
            parts.Tube(at, at + Vector3.Up * 0.055f, 0.064f, galvanized, hex: true);
        }
        parts.Box(new Vector3(inward * 0.278f, -1.75f, 0.059f), new Vector3(0.063f, 0.61f, 0.43f), primer);
        parts.Tube(new Vector3(inward * 0.32f, -1.45f, 0.126f), new Vector3(inward * 0.32f, 2.90f, 0.126f),
            0.022f, galvanized);
        for (int clamp = -1; clamp <= 2; clamp++)
            parts.Box(new Vector3(inward * 0.299f, clamp * 0.96f, 0.126f), new Vector3(0.10f, 0.042f, 0.082f), ironwork);
        parts.Mount(column.Visual, "Base plate and electrical drop");
    }

    private void DetailCatwalk(Piece platform, Piece rail)
    {
        if (smoke) return;
        var floor = new WarehouseMesh();
        for (int side = -1; side <= 1; side += 2)
        {
            floor.Box(new Vector3(side * 1.47f, 0, 0), new Vector3(0.14f, 0.23f, 4.08f), ironwork);
            floor.Box(new Vector3(0, 0, side * 1.98f), new Vector3(3.05f, 0.23f, 0.12f), ironwork);
        }
        for (int slot = -12; slot <= 12; slot++)
            floor.Box(new Vector3(0, 0.085f, slot * 0.15f), new Vector3(2.89f, 0.06f, 0.035f), galvanized);
        for (int stiffener = -3; stiffener <= 3; stiffener++)
            floor.Box(new Vector3(stiffener * 0.42f, 0.037f, 0), new Vector3(0.054f, 0.088f, 4.0f), ironwork);
        platform.Visual.Mesh = null;
        floor.Mount(platform.Visual, "Open steel grating");

        var frame = new WarehouseMesh();
        frame.Tube(new Vector3(-0.11f, 0.382f, -2.02f), new Vector3(-0.11f, 0.382f, 2.02f), 0.055f, primer);
        frame.Tube(new Vector3(-0.106f, 0.04f, -2.0f), new Vector3(-0.106f, 0.04f, 2.0f), 0.034f, ironwork);
        frame.Box(new Vector3(-0.10f, -0.34f, 0), new Vector3(0.074f, 0.12f, 4.05f), primer);
        for (int upright = -2; upright <= 2; upright++)
        {
            float z = upright * 0.976f;
            frame.Tube(new Vector3(-0.109f, -0.38f, z), new Vector3(-0.109f, 0.38f, z), 0.035f, galvanized);
        }
        frame.Mount(rail.Visual, "Tubular handrails");
    }

    private void DetailInspectionCounter(Piece counter)
    {
        if (smoke) return;
        var parts = new WarehouseMesh();
        parts.Box(new Vector3(0, -0.44f, 0.399f), new Vector3(2.06f, 0.22f, 0.033f), ironwork);
        for (int grate = -8; grate <= 8; grate++)
            parts.Box(new Vector3(grate * 0.109f, -0.44f, 0.425f), new Vector3(0.068f, 0.113f, 0.023f), galvanized,
                new Vector3(0.10f, 0, 0));
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * 1.027f;
            parts.Tube(new Vector3(x, -0.52f, 0.44f), new Vector3(x, 0.49f, 0.44f), 0.039f, galvanized);
            parts.Tube(new Vector3(x - side * 0.059f, 0.29f, 0.423f),
                new Vector3(x - side * 0.059f, 0.29f, 0.46f), 0.045f, primer, hex: true);
        }

        parts.Box(new Vector3(-0.73f, 0.67f, 0.215f), new Vector3(0.51f, 0.15f, 0.31f), ironwork);
        parts.Box(new Vector3(-0.73f, 0.82f, 0.187f), new Vector3(0.46f, 0.23f, 0.098f), galvanized,
            new Vector3(-0.27f, 0, 0));
        parts.Box(new Vector3(-0.73f, 0.831f, 0.244f), new Vector3(0.414f, 0.17f, 0.013f), consoleGlass,
            new Vector3(-0.27f, 0, 0));
        for (int button = 0; button < 4; button++)
        {
            Vector3 at = new(-0.89f + button * 0.10f, 0.743f, 0.327f);
            parts.Tube(at, at + Vector3.Up * 0.012f, 0.020f, button == 0 ? marker : primer);
        }
        parts.Mount(counter.Visual, "Inspection controls and return vent");
        AddText(counter, "SCAN READY", new Vector3(-0.73f, 0.84f, 0.260f), 0.0015f,
            new Vector3(-15, 0, 0), new Color("#a6e8de"));
    }

    private void DetailPallet(Piece pallet)
    {
        if (smoke) return;
        var boards = new WarehouseMesh();
        for (int slat = -2; slat <= 2; slat++)
            boards.Box(new Vector3(slat * 0.351f, 0.071f, 0), new Vector3(0.305f, 0.038f, 1.37f), timber.Skin);
        for (int runner = -1; runner <= 1; runner++)
        {
            float z = runner * 0.56f;
            boards.Box(new Vector3(0, -0.069f, z), new Vector3(1.82f, 0.042f, 0.20f), timber.Skin);
            for (int block = -1; block <= 1; block++)
                boards.Box(new Vector3(block * 0.76f, -0.006f, z), new Vector3(0.19f, 0.128f, 0.20f), timber.Cut);
        }
        pallet.Visual.Mesh = null;
        boards.Mount(pallet.Visual, "Pallet boards and fork openings");
    }

    private void DetailWorkbench(Node3D owner, bool vise, bool toolStation)
    {
        if (smoke) return;
        var parts = new WarehouseMesh();
        parts.Box(new Vector3(0.42f, 0.72f, 0.14f), new Vector3(1.01f, 0.37f, 0.59f), ironwork);
        for (int drawer = 0; drawer < 2; drawer++)
        {
            float y = 0.65f + drawer * 0.15f;
            parts.Box(new Vector3(0.42f, y, 0.451f), new Vector3(0.92f, 0.119f, 0.042f), primer);
            parts.Tube(new Vector3(0.23f, y, 0.486f), new Vector3(0.61f, y, 0.486f), 0.019f, galvanized);
        }
        if (!toolStation)
        {
            parts.Box(new Vector3(0.09f, 1.27f, -0.384f), new Vector3(1.85f, 0.48f, 0.065f), ironwork);
            parts.Box(new Vector3(0.09f, 1.31f, -0.345f), new Vector3(1.70f, 0.037f, 0.027f), galvanized);
            for (int tool = 0; tool < 5; tool++)
            {
                float x = -0.58f + tool * 0.29f;
                Vector3 hook = new(x, 1.39f, -0.325f);
                Vector3 handle = hook + new Vector3((tool % 3 - 1) * 0.04f, -0.25f, 0.035f);
                parts.Tube(hook, handle, 0.014f, galvanized);
                parts.Tube(hook, hook + Vector3.Back * 0.032f, 0.035f, galvanized, hex: true);
                parts.Tube(handle, hook.Lerp(handle, 0.57f), 0.021f, tool % 2 == 0 ? primer : dockRubber);
            }
        }
        if (vise)
        {
            Vector3 basePoint = new(-0.79f, 1.031f, 0.26f);
            parts.Tube(basePoint, basePoint + Vector3.Up * 0.075f, 0.16f, ironwork);
            parts.Tube(basePoint + new Vector3(0, 0.145f, -0.20f),
                basePoint + new Vector3(0, 0.145f, 0.15f), 0.078f, primer);
            for (int jaw = -1; jaw <= 1; jaw += 2)
                parts.Box(basePoint + new Vector3(0, 0.218f, jaw * 0.104f),
                    new Vector3(0.24f, 0.098f, 0.064f), ironwork);
            parts.Tube(basePoint + new Vector3(-0.155f, 0.145f, 0.146f),
                basePoint + new Vector3(0.155f, 0.145f, 0.146f), 0.016f, galvanized);
        }
        parts.Mount(owner, "Workbench hardware");
    }

    private void DetailDeck(Node3D owner)
    {
        if (smoke) return;
        var parts = new WarehouseMesh();
        foreach (Vector3 center in new Vector3[] { new(-2.71f, 0.365f, 12.02f), new(-2.71f, 0.365f, 0.63f),
            new(5.74f, 0.365f, -10.81f) })
        {
            parts.Box(center, new Vector3(0.37f, 0.009f, 1.45f), ironwork);
            for (int edge = -1; edge <= 1; edge += 2)
                parts.Box(center + Vector3.Right * (0.17f * edge), new Vector3(0.025f, 0.016f, 1.45f), galvanized);
            for (int rib = -9; rib <= 9; rib++)
                parts.Box(center + Vector3.Back * (0.072f * rib), new Vector3(0.29f, 0.014f, 0.028f), galvanized);
        }
        parts.Mount(owner, "Recessed deck drains");
    }
}
