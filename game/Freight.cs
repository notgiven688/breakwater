using Godot;
using Jitter2.Collision.Shapes;

namespace FaultlineDemo;

public partial class Faultline
{
    private sealed record ImportedProp(PackedScene Scene, Aabb Bounds);

    private ImportedProp crateMesh = null!, drumMesh = null!, generatorMesh = null!, barrierMesh = null!, sconceMesh = null!;
    private ImportedProp utilityMesh = null!;
    private readonly List<Piece> hoistParts = [];

    private const string GlassCargo = "Inspection glass";
    private const string CrateCargo = "Sealed timber crate";
    private const string InspectionCargo = "Inspection freight crate";

    private void LoadFreightAssets()
    {
        crateMesh = LoadProp("wooden_crate_01");
        drumMesh = LoadProp("barrel_03");
        generatorMesh = LoadProp("portable_generator");
        barrierMesh = LoadProp("concrete_road_barrier");
        sconceMesh = LoadProp("industrial_caged_sconce");
        utilityMesh = LoadProp("utility_box_01");
        LoadPackingProps();
        LoadWorkshopProps();
    }

    private void BuildFreight()
    {
        Piece counter = Box("Customs counter", new Vector3(0, 0.615f, 9.07f),
            new Vector3(2.30f, 1.23f, 0.79f), steel);
        AddMark(counter, new Vector3(0, 0.09f, 0.402f), new Vector3(2.16f, 0.043f, 0.026f), warning);
        AddText(counter, "01  /  INSPECTION", new Vector3(0, -0.089f, 0.413f), 0.0068f);
        AddMark(counter, new Vector3(0, 0.579f, 0), new Vector3(2.34f, 0.081f, 0.83f), shutters.Skin);
        for (int side = -1; side <= 1; side += 2)
        {
            AddMark(counter, new Vector3(side * 1.11f, -0.12f, 0.404f),
                new Vector3(0.067f, 0.84f, 0.039f), steel.Cut);
            AddMark(counter, new Vector3(side * 0.81f, 0.17f, 0.420f),
                new Vector3(0.086f, 0.019f, 0.025f), marker);
        }
        DetailInspectionCounter(counter);
        smokeTarget = Box(GlassCargo, new Vector3(0, 1.77f, 9.08f), new Vector3(2.01f, 1.06f, 0.10f), glass);
        Attach(smokeTarget, 1, counter);
        TagCargo(smokeTarget, null);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Piece post = Box("Window mullion", new Vector3(sign * 1.057f, 1.77f, 9.07f),
                new Vector3(0.095f, 1.09f, 0.17f), steel);
            Attach(post, 1, counter);
            AddMark(post, new Vector3(0, 0.39f, 0.09f), new Vector3(0.065f, 0.18f, 0.018f), marker);
        }

        Piece pallet = Pallet(new Vector3(-3.63f, 0, 8.99f), -0.12f);
        Piece crate = Asset(CrateCargo, crateMesh, new Vector3(-3.61f, 0.18f, 8.99f), 1.21f,
            timber, yaw: 0.13f, support: pallet);
        TagCargo(crate, ScaledDepth(crateMesh, 1.21f));
        Asset("Timber crate", crateMesh, new Vector3(-5.91f, 0, 8.4f), 0.88f, timber, yaw: -0.23f);
        Asset("Timber crate", crateMesh, new Vector3(-5.95f, 0.88f, 8.41f), 0.65f, timber, yaw: 0.15f);

        const float inspectionCrateHeight = 1.05f;
        Piece inspectionCrate = Asset(InspectionCargo, crateMesh, new Vector3(3.78f, 0, 10.24f),
            inspectionCrateHeight, timber, yaw: 0.14f);
        TagCargo(inspectionCrate, ScaledDepth(crateMesh, inspectionCrateHeight));
        LooseAsset("Blue steel drum", drumMesh, new Vector3(3.75f, 0, 8.27f), 1.24f, cladding, 24, drum: true);
        LooseAsset("Empty drum", drumMesh, new Vector3(4.81f, 0, 7.91f), 1.10f, cladding, 16, 0.4f, drum: true);
        LooseAsset("Empty drum", drumMesh, new Vector3(3.58f, 0, 6.80f), 1.08f, cladding, 16, -0.9f, drum: true);
        Asset("Lane barrier", barrierMesh, new Vector3(-5.57f, 0, 12.85f), 0.71f, concrete, yaw: 0.10f);
        Asset("Lane barrier", barrierMesh, new Vector3(5.92f, 0, 11.15f), 0.72f, concrete, yaw: -0.19f);
        Asset("Service cabinet", utilityMesh, new Vector3(7.5f, 0, 10.1f), 1.61f, cladding, yaw: -0.26f);
        Asset("Shutter controls", utilityMesh, new Vector3(5.48f, 0, -14.77f), 1.47f, cladding, yaw: -0.1f);

        BuildPackingStation(new Vector3(-8.40f, 0, 10.64f), -0.12f, 0.47f);
        BuildPackingStation(new Vector3(8.52f, 0, -7.45f), Mathf.Pi, 0.41f);
        BuildRack(-7.43f, 2.93f, true);
        BuildRack(-7.38f, -4.1f, false);
        Piece bench = Box("Dispatch table", new Vector3(5.80f, 0.94f, 0.55f),
            new Vector3(3.36f, 0.17f, 1.39f), timber);
        var tableLegs = new List<Piece>();
        for (int side = -1; side <= 1; side += 2)
        for (int end = -1; end <= 1; end += 2)
        {
            var leg = Box("Table leg", new Vector3(5.80f + side * 1.39f, 0.43f, 0.55f + end * 0.49f),
                new Vector3(0.12f, 0.86f, 0.12f), steel);
            tableLegs.Add(leg);
        }
        Attach(bench, 3, tableLegs.ToArray());
        Piece generator = Asset("Portable generator", generatorMesh, new Vector3(5.60f, 1.03f, 0.63f), 0.67f,
            steel, yaw: 0.12f, support: bench);
        TagCargo(generator, ScaledDepth(generatorMesh, 0.67f));
        BuildDispatchMonitor(bench);
        LooseAsset("Service drum", drumMesh, new Vector3(8.7f, 0, 1.68f), 1.06f, cladding, 22, drum: true);
        LooseAsset("Service drum", drumMesh, new Vector3(9.7f, 0, 1.31f), 1.04f, cladding, 22, -0.15f, drum: true);

        Piece rail = Box("Overhead hoist rail", new Vector3(0, 6.08f, -0.11f),
            new Vector3(0.44f, 0.34f, 6.0f), steel);
        Attach(rail, 1, collapseRoot!);
        Piece trolley = Box("Hoist trolley", new Vector3(0, 5.72f, -0.91f),
            new Vector3(1.02f, 0.44f, 1.02f), steel);
        Attach(trolley, 1, rail);
        AddMark(trolley, new Vector3(0, -0.15f, 0.517f), new Vector3(0.91f, 0.1f, 0.025f), warning);
        Piece hook = Box("Hoist cable", new Vector3(0, 4.57f, -0.91f),
            new Vector3(0.12f, 1.9f, 0.12f), steel);
        Attach(hook, 1, trolley);
        Piece skip = Box("Suspended cargo skid", new Vector3(0, 2.83f, -0.92f),
            new Vector3(3.08f, 0.22f, 2.01f), timber);
        Attach(skip, 1, hook);
        for (int side = -1; side <= 1; side += 2)
        {
            var strap = Box("Cargo sling", new Vector3(side * 0.98f, 3.23f, -0.91f),
                new Vector3(0.12f, 1.37f, 0.12f), steel, angle: new Vector3(0, 0, side * 0.57f));
            Attach(strap, 2, hook, skip);
            Piece freight = Asset("Suspended freight", crateMesh, new Vector3(side * 0.73f, 2.94f, -0.93f),
                0.91f, timber, yaw: side * 0.12f, support: skip);
            hoistParts.Add(freight);
        }
        for (int index = 0; index < 5; index++)
            Asset("Bulk freight", crateMesh, new Vector3(-2.8f + 1.39f * index, 0, -4.95f),
                0.62f + index * 0.10f, timber, yaw: 0.13f * (index - 2));
        Piece customs = Asset("Bonded export crate", crateMesh, new Vector3(1.60f, 0, -9.66f), 1.35f, timber, yaw: -0.10f);
        TagCargo(customs, ScaledDepth(crateMesh, 1.35f));
        StageFreight("Inbound crate", new Vector3(-8.0f, 0, 18.15f), -0.22f, 0.74f);
        StageFreight("Transfer crate", new Vector3(12.95f, 0, 7.95f), 0.38f, 0.67f);
        StageFreight("Berth supply crate", new Vector3(-6.65f, 0, -12.35f), -0.15f, 0.71f);
        BuildReplacementGlazing(new Vector3(8.55f, 0, 6.92f));
        Asset("Berth barrier", barrierMesh, new Vector3(-3.07f, 0, -16.92f), 0.83f, concrete, yaw: 0.12f);
        LooseAsset("Berth drum", drumMesh, new Vector3(5.70f, 0, -17.4f), 0.98f, cladding, 20, 0.55f, drum: true);
        BuildDockLights();
    }

    private void StageFreight(string name, Vector3 at, float yaw, float height)
    {
        Piece pallet = Pallet(at, yaw);
        Vector3 baseFeet = at + Vector3.Up * 0.18f;
        Piece crate = Asset(name, crateMesh, baseFeet, height, timber, yaw, support: pallet);
        Vector3 stagger = new Basis(Vector3.Up, yaw) * new Vector3(0.11f, 0, -0.045f);
        Asset(name, crateMesh, baseFeet + Vector3.Up * height + stagger, height * 0.68f,
            timber, yaw - 0.13f, support: crate);
    }

    private void BuildReplacementGlazing(Vector3 at)
    {
        Piece pallet = Pallet(at, 0);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 center = at + new Vector3(0, 0.86f, side * 0.34f);
            Vector3 tilt = new(-side * 0.29f, 0, 0);
            Piece left = Box("Glazing rack brace", center + Vector3.Left * 0.77f, new Vector3(0.12f, 1.42f, 0.12f),
                timber, angle: tilt);
            Piece right = Box("Glazing rack brace", center + Vector3.Right * 0.77f, new Vector3(0.12f, 1.42f, 0.12f),
                timber, angle: tilt);
            Attach(left, 1, pallet);
            Attach(right, 1, pallet);
            Piece pane = Box("Replacement glazing", center, new Vector3(1.42f, 1.37f, 0.08f), glass, angle: tilt);
            Attach(pane, 2, left, right);
        }
    }

    private void BuildRack(float x, float z, bool tagged)
    {
        List<Piece> legs = [];
        for (int side = -1; side <= 1; side += 2)
        for (int edge = -1; edge <= 1; edge += 2)
        {
            var position = new Vector3(x + side * 1.91f, 1.91f, z + edge * 0.74f);
            Piece post = Box("Freight rack upright", position, new Vector3(0.15f, 3.82f, 0.16f), steel);
            legs.Add(post);
            if (edge == 1)
            {
                AddMark(post, new Vector3(0, 0, 0.086f), new Vector3(0.057f, 3.67f, 0.021f), warning);
                if (tagged) hoistParts.Add(post);
            }
        }
        for (int shelfIndex = 0; shelfIndex < 3; shelfIndex++)
        {
            float shelfHeight = 0.22f + 1.41f * shelfIndex;
            Piece shelf = Box("Rack shelf", new Vector3(x, shelfHeight, z), new Vector3(3.98f, 0.16f, 1.66f), steel);
            Attach(shelf, 3, legs.ToArray());
            AddMark(shelf, new Vector3(0, 0, 0.839f), new Vector3(3.85f, 0.058f, 0.018f), warning);
            for (int index = -1; index <= 1; index++)
            {
                bool oldCargo = tagged && shelfIndex == 1 && index == 0;
                Piece box = Asset(oldCargo ? "Held freight crate" : "Rack cargo", crateMesh,
                    new Vector3(x + index * 1.25f, shelfHeight + 0.081f, z + 0.1f), 0.78f + 0.09f * (index + 1),
                    timber, yaw: index * -0.11f, support: shelf);
                if (oldCargo) TagCargo(box, ScaledDepth(crateMesh, 0.87f));
            }
        }
    }

    private void BuildDockLights()
    {
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * 5.31f;
            Piece support = Box("Exterior light post", new Vector3(x, 2.38f, -17.12f),
                new Vector3(0.16f, 4.78f, 0.19f), steel);
            AddFixture(new Vector3(x + side * -0.25f, 4.72f, -17.12f), support, LampBlue, 8);
        }
    }

    private Piece Pallet(Vector3 ground, float rotation)
    {
        Piece piece = Box("Freight pallet", ground + Vector3.Up * 0.09f,
            new Vector3(1.82f, 0.18f, 1.37f), timber, angle: new Vector3(0, rotation, 0));
        DetailPallet(piece);
        return piece;
    }

    private static float ScaledDepth(ImportedProp prop, float height) => prop.Bounds.Size.Z * height / prop.Bounds.Size.Y;

    private void TagCargo(Piece piece, float? depth)
    {
        piece.RangeTarget = true;
        cargoLabelCount++;
        if (depth is not float size) return;
        float front = size * 0.5f;
        AddMark(piece, new Vector3(0, 0.14f, front + 0.006f), new Vector3(0.26f, 0.16f, 0.019f), warning);
        AddText(piece, $"{cargoLabelCount:00}", new Vector3(0, 0.14f, front + 0.017f), 0.0042f, color: new Color("#1a2225"));
    }

    private void AddSconce(Piece wall, Vector3 feet, float height, float yaw, Color tint)
    {
        Piece fixture = Asset("Caged dock light", sconceMesh, feet, height, steel, yaw, support: wall);
        if (smoke) return;
        fixture.Visual.AddChild(new OmniLight3D
        {
            Position = new Vector3(0, 0, height * 0.68f), LightColor = tint,
            LightEnergy = 3.0f, OmniRange = 5.7f, OmniAttenuation = 1.20f,
            LightVolumetricFogEnergy = 0.63f
        });
    }

    private Piece Asset(string title, ImportedProp asset, Vector3 feet, float height, Stock stock,
        float yaw = 0, Piece? support = null)
    {
        float scale = height / asset.Bounds.Size.Y;
        Vector3 size = asset.Bounds.Size * scale;
        Hull hull = Hull.Box(size);
        Piece piece = AddPiece(title, hull, new BoxShape(Physics(size)), stock, feet + Vector3.Up * (size.Y * 0.5f),
            new Quaternion(Vector3.Up, yaw), support != null, 0, hull.Measure().Volume);
        if (support != null) Attach(piece, 1, support);
        if (!smoke)
        {
            piece.Visual.Mesh = null;
            DisplayImportedProp(piece.Visual, asset, scale);
        }
        return piece;
    }

    private static void DisplayImportedProp(Node3D parent, ImportedProp asset, float scale)
    {
        var root = new Node3D { Position = -asset.Bounds.GetCenter() * scale, Scale = Vector3.One * scale };
        parent.AddChild(root);
        root.AddChild(asset.Scene.Instantiate<Node3D>());
    }

    private static ImportedProp LoadProp(string name)
    {
        var scene = GD.Load<PackedScene>($"res://assets/depot/{name}.glb");
        if (scene == null) throw new InvalidOperationException($"Import the depot asset {name} in Godot first.");
        var probe = scene.Instantiate<Node3D>();
        Aabb bounds = default;
        bool found = false;
        Visit(probe, Transform3D.Identity);
        probe.Free();
        if (!found || bounds.Size.Y < 0.001f) throw new InvalidOperationException($"Depot asset {name} has no usable bounds.");
        return new ImportedProp(scene, bounds);

        void Visit(Node3D node, Transform3D parent)
        {
            Transform3D transform = parent * node.Transform;
            if (node is MeshInstance3D { Mesh: not null } mesh)
            {
                Aabb local = mesh.Mesh.GetAabb();
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 point = transform * local.GetEndpoint(corner);
                    bounds = found ? bounds.Expand(point) : new Aabb(point, Vector3.Zero);
                    found = true;
                }
            }
            foreach (Node child in node.GetChildren())
                if (child is Node3D child3d) Visit(child3d, transform);
        }
    }
}
