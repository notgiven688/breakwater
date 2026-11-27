using Godot;
using Jitter2.Collision.Shapes;
using Jitter2.Dynamics;

namespace FaultlineDemo;

public partial class Faultline
{
    internal const float YardWest = -43, YardEast = 49, YardWaterline = -30, YardFront = 44;
    internal const float DeckEdge = 17.10f, DeckEnd = 20.90f;
    private static readonly Vector3 YardCheckpoint = new(0, 0.038f, 31.6f);
    private static readonly Vector3 YardProbe = new(-27, 1.3f, 19.4f);

    private sealed record Scenery(string Name, Stock Stock, RigidBody Body, Node3D Visual);

    private readonly Dictionary<(Vector3 Size, Material Material), Mesh> yardMeshes = [];
    private Node3D dockyard = null!;
    private ImportedProp handTruck = null!, supplyBin = null!, shopRack = null!, toolbox = null!;
    private Stock tarmac = null!, polymer = null!;
    private Material[] containerPaint = [];
    private Material chainLink = null!, dockRubber = null!, dockStripe = null!, warmBeacon = null!, coldBeacon = null!;
    private Scenery? yardProbeContainer;
    private int fixedProps;
    private int expectedFixedBodies, expectedLooseProps;
    private bool yardShowcase, yardSurvey;
    private int yardReelStage;

    private void LoadDockyardAssets()
    {
        handTruck = LoadProp("hand_truck");
        supplyBin = LoadProp("plastic_container");
        shopRack = LoadProp("worn_metal_rack");
        toolbox = LoadProp("metal_toolbox");
        tarmac = concrete with { Skin = WetConcrete("asphalt_02", 0.36f) };
        containerPaint =
        [
            FreightPaint("#657b66"), FreightPaint("#a75d43"),
            FreightPaint("#52758e"), FreightPaint("#a49d8c")
        ];
        chainLink = new ShaderMaterial { Shader = GD.Load<Shader>("res://chain_link.gdshader") };
        dockRubber = Plain(new Color("#20272a"), 0.02f, 0.93f);
        polymer = steel with { Name = "Polymer", Skin = dockRubber, Dust = new Color("#8e8b83") };
        dockStripe = Paint("#d3a65c", 0.035f);
        warmBeacon = Paint("#ff9b61", 2.65f);
        coldBeacon = Paint("#9beaff", 2.2f);
    }

    private static ShaderMaterial FreightPaint(string color)
    {
        const string path = "res://assets/depot/materials/container_side";
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://freight_paint.gdshader") };
        material.SetShaderParameter("photo", GD.Load<Texture2D>(path + "_diff_1k.jpg"));
        material.SetShaderParameter("detail_normal", GD.Load<Texture2D>(path + "_nor_gl_1k.jpg"));
        material.SetShaderParameter("properties", GD.Load<Texture2D>(path + "_arm_1k.jpg"));
        material.SetShaderParameter("coat", new Color(color));
        return material;
    }

    private void BuildDockyard()
    {
        fixedProps = 0;
        yardReelStage = 0;
        yardProbeContainer = null;
        dockyard = new Node3D { Name = "Fixed dockyard" };
        construction.AddChild(dockyard);
        GroundStrip(YardWest, -DeckEdge, YardWaterline, YardFront);
        GroundStrip(DeckEdge, YardEast, YardWaterline, YardFront);
        GroundStrip(-DeckEdge, DeckEdge, DeckEnd, YardFront);
        BuildGate();
        BuildCargoNet();
        BuildContainerYard();
        BuildServiceShed();
        BuildPropaneBottles();
        BuildQuay();
        BuildPerimeter();
        BuildLandApproach();
        BuildWorkshopProps();
        if (smoke)
        {
            expectedFixedBodies = CountFixedBodies();
            expectedLooseProps = looseProps.Count;
        }
    }

    private void BuildLandApproach()
    {
        YardDetail(dockyard, new Vector3(6.5f, -0.66f, 78.0f), new Vector3(144, 1.15f, 68.0f), tarmac.Skin);
        YardDetail(dockyard, new Vector3(-45.5f, 2.7f, 63.3f), new Vector3(23.3f, 5.7f, 14.8f), shutters.Skin);
        YardDetail(dockyard, new Vector3(-45.5f, 5.64f, 63.3f), new Vector3(23.85f, 0.32f, 15.24f), cladding.Skin);
        YardDetail(dockyard, new Vector3(46.0f, 2.2f, 64.9f), new Vector3(23.9f, 4.9f, 14.1f), shutters.Skin);
        YardDetail(dockyard, new Vector3(46.0f, 4.72f, 64.9f), new Vector3(24.31f, 0.32f, 14.54f), cladding.Skin);
        if (smoke) return;
        for (int index = 0; index < 5; index++)
        {
            float x = -35 + index * 16.4f;
            YardDetail(dockyard, new Vector3(x, -0.079f, 51.2f), new Vector3(6.6f, 0.014f, 0.10f), dockStripe, shadow: false);
        }
        for (int side = -1; side <= 1; side += 2)
            YardDetail(dockyard, new Vector3(side * 3.4f, -0.078f, 56.1f), new Vector3(0.115f, 0.017f, 24.0f), stencil, shadow: false);
    }

    internal static bool OverDock(float x, float z) => x > YardWest && x < YardEast && z < YardFront &&
        (z > -DeckEnd || (z > YardWaterline && Mathf.Abs(x) > DeckEdge));

    internal static bool UnderServiceRoof(float x, float z) => x > 27.3f && x < 46.9f && z > -8.5f && z < 12.6f;

    private static string YardLocation(Vector3 position)
    {
        if (position.Z >= DeckEnd) return "GATE 04  /  TRUCK COURT";
        if (UnderServiceRoof(position.X, position.Z)) return "02  /  MAINTENANCE";
        if (position.X < -DeckEdge) return "WEST STACKS";
        if (position.X > DeckEdge || position.Z < -15.8f) return "BERTH 04  /  QUAY";
        return "04  /  CUSTOMS";
    }

    private void GroundStrip(float left, float right, float back, float front)
    {
        float width = right - left + 0.006f, depth = front - back + 0.006f;
        Vector3 center = new((left + right) * 0.5f, -0.53f, (front + back) * 0.5f);
        FixedBox("Dock paving", center, new Vector3(width, 1.06f, depth), tarmac, tally: false);
    }

    private Scenery FixedObject(string name, Vector3 at, Stock stock, float yaw = 0, bool tally = true, Node3D? parent = null)
    {
        var visual = new Node3D { Name = name, Position = at, Rotation = new Vector3(0, yaw, 0) };
        (parent ?? dockyard).AddChild(visual);
        RigidBody body = world.CreateRigidBody();
        body.Position = Physics(at);
        body.Orientation = Physics(new Quaternion(Vector3.Up, yaw));
        body.Friction = 0.76f;
        body.Restitution = 0.08f;
        body.MotionType = MotionType.Static;
        var record = new Scenery(name, stock, body, visual);
        body.Tag = record;
        if (tally) fixedProps++;
        return record;
    }

    private Scenery FixedBox(string name, Vector3 at, Vector3 size, Stock stock, float yaw = 0, bool tally = true)
    {
        Scenery shape = FixedObject(name, at, stock, yaw, tally);
        SolidPart(shape, Vector3.Zero, size);
        return shape;
    }

    private void SolidPart(Scenery parent, Vector3 at, Vector3 size, Material? skin = null)
    {
        BoxCollider(parent, at, size);
        YardDetail(parent.Visual, at, size, skin ?? parent.Stock.Skin);
    }

    private static void BoxCollider(Scenery parent, Vector3 at, Vector3 size)
    {
        RigidBodyShape shape = new BoxShape(Physics(size));
        parent.Body.AddShape(at == Vector3.Zero ? shape : new TransformedShape(shape, Physics(at)),
            MassInertiaUpdateMode.Preserve);
    }

    private void YardDetail(Node3D parent, Vector3 at, Vector3 size, Material skin, Vector3 rotation = default,
        bool shadow = true)
    {
        if (smoke) return;
        if (!yardMeshes.TryGetValue((size, skin), out Mesh? mesh))
        {
            mesh = Hull.Box(size).Mesh(skin, skin);
            yardMeshes.Add((size, skin), mesh);
        }
        parent.AddChild(new MeshInstance3D
        {
            Position = at, Rotation = rotation, Mesh = mesh,
            CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
        });
    }

    private Scenery FixedAsset(string name, ImportedProp asset, Vector3 feet, float height, Stock stock, float yaw = 0)
    {
        float scale = height / asset.Bounds.Size.Y;
        Vector3 size = asset.Bounds.Size * scale;
        Scenery prop = FixedObject(name, feet + Vector3.Up * size.Y * 0.5f, stock, yaw);
        BoxCollider(prop, Vector3.Zero, size);
        if (!smoke) DisplayImportedProp(prop.Visual, asset, scale);
        return prop;
    }

    private void YardLabel(Node3D parent, string name, Vector3 at, float scale, Color? color = null,
        Vector3 rotationDegrees = default)
    {
        if (!smoke) AddText(parent, name, at, scale, rotationDegrees, color);
    }

    private void PaintLine(Vector3 at, float width, float depth, Material ink) =>
        YardDetail(dockyard, at + Vector3.Up * 0.004f, new Vector3(width, 0.004f, depth), ink, shadow: false);

    private void PoleLight(Vector3 at, float height, Color tint, Vector3 aim, bool shadows = false)
    {
        Scenery pole = FixedObject("Yard floodlight", at, steel);
        SolidPart(pole, new Vector3(0, 0.19f, 0), new Vector3(0.61f, 0.38f, 0.61f), concrete.Skin);
        SolidPart(pole, new Vector3(0, height * 0.5f, 0), new Vector3(0.19f, height, 0.19f));
        YardDetail(pole.Visual, new Vector3(0, height - 0.04f, 0), new Vector3(0.80f, 0.15f, 0.41f), steel.Cut);
        YardDetail(pole.Visual, new Vector3(0, height - 0.127f, 0), new Vector3(0.66f, 0.026f, 0.34f),
            tint == LampAmber ? lamp : coldBeacon, shadow: false);
        if (smoke) return;
        var light = new SpotLight3D
        {
            Position = Vector3.Up * (height - 0.17f), SpotRange = 21, SpotAngle = 57, SpotAngleAttenuation = 0.76f,
            LightColor = tint, LightEnergy = tint == LampAmber ? 7.7f : 6.1f, SpotAttenuation = 0.79f,
            ShadowEnabled = shadows, ShadowBlur = 1.5f, LightVolumetricFogEnergy = 0.8f
        };
        pole.Visual.AddChild(light);
        light.LookAt(aim, Vector3.Forward);
    }

    private void Fence(Vector3 center, float span, float yaw = 0)
    {
        const float height = 2.35f;
        Scenery fence = FixedObject("Chain-link boundary", center, steel, yaw, tally: false);
        BoxCollider(fence, new Vector3(0, height * 0.5f, 0), new Vector3(span, height, 0.12f));
        if (smoke) return;
        var mesh = new QuadMesh { Size = new Vector2(span, height - 0.13f) };
        fence.Visual.AddChild(new MeshInstance3D
        {
            Position = new Vector3(0, height * 0.5f + 0.04f, 0), Mesh = mesh,
            MaterialOverride = chainLink, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        for (int index = 0; index < 3; index++)
        {
            float x = (index - 1) * (span - 0.08f) * 0.5f;
            YardDetail(fence.Visual, new Vector3(x, 1.21f, 0), new Vector3(0.075f, 2.43f, 0.075f), steel.Skin);
        }
        YardDetail(fence.Visual, new Vector3(0, 2.29f, 0), new Vector3(span, 0.051f, 0.056f), steel.Skin);
    }

    private void BuildPerimeter()
    {
        for (int index = 0; index < 11; index++)
        {
            float z = YardWaterline + 3.28f + 6.63f * index;
            Fence(new Vector3(YardWest + 0.31f, 0, z), 6.62f, Mathf.Pi * 0.5f);
            Fence(new Vector3(YardEast - 0.31f, 0, z), 6.62f, Mathf.Pi * 0.5f);
        }
        for (int index = 0; index < 6; index++)
        {
            float x = -39.3f + 7.0f * index;
            Fence(new Vector3(x, 0, YardFront - 0.39f), 7);
            Fence(new Vector3(10.4f + 7.0f * index, 0, YardFront - 0.39f), 7);
        }
        FixedBox("Closed vehicle gate", new Vector3(1.05f, 1.05f, YardFront - 0.39f),
            new Vector3(11.7f, 2.1f, 0.17f), shutters, tally: false);
    }

    private Transform3D SurveyCamera(float delta)
    {
        if (yardShowcase)
        {
            return clock switch
            {
                < 3.6f => Shot(0, 3.6f, new Vector3(46, 35, 63), new Vector3(32, 29, 59), new Vector3(-1, 1, 0)),
                < 7.2f => Shot(3.6f, 3.6f, new Vector3(7.8f, 2.28f, 38), new Vector3(2.5f, 2.04f, 31),
                    new Vector3(-10.6f, 2.65f, 19)),
                < 10.8f => Shot(7.2f, 3.6f, new Vector3(-34.8f, 2.10f, 19), new Vector3(-33.1f, 1.92f, 11),
                    new Vector3(-29.3f, 2.04f, -9)),
                _ => Shot(10.8f, 3.55f, new Vector3(20.8f, 2.25f, 13.0f), new Vector3(23.4f, 2.10f, 6.8f),
                    new Vector3(38.2f, 1.75f, 0.15f))
            };
        }
        orbit += delta * 0.16f;
        Vector3 eye = new(28 + Mathf.Sin(orbit) * 27, 34 + Mathf.Sin(orbit * 0.47f) * 6,
            36 + Mathf.Cos(orbit) * 20);
        return new Transform3D(Basis.Identity, eye).LookingAt(new Vector3(0, 0, 3), Vector3.Up);

        Transform3D Shot(float start, float length, Vector3 from, Vector3 to, Vector3 subject)
        {
            Vector3 cameraAt = from.Lerp(to, Mathf.Clamp((clock - start) / length, 0, 1));
            return new Transform3D(Basis.Identity, cameraAt).LookingAt(subject, Vector3.Up);
        }
    }

    private void RunYardShowcase()
    {
        if (yardReelStage == 0 && clock >= 14.35f)
        {
            cinematic = yardSurvey = false;
            PlacePlayer(new Vector3(-31.7f, YardCheckpoint.Y, 16.3f), resetLook: false);
            cameraPose = new Transform3D(Basis.Identity, feet + Vector3.Up * EyeHeight)
                .LookingAt(new Vector3(-27.2f, 1.43f, 13.8f), Vector3.Up);
            ReadCameraAngles();
            yardReelStage++;
        }
        if (yardReelStage == 1 && clock >= 15.23f)
        {
            Shoot();
            yardReelStage++;
        }
    }

    private string HudLocation() => !yardSurvey ? YardLocation(feet) : !yardShowcase ? "BREAKWATER TERMINAL" : clock switch
    {
        < 3.6f => "BREAKWATER TERMINAL",
        < 7.2f => "GATE 04",
        < 10.8f => "WEST STACKS",
        _ => "MAINTENANCE"
    };

    private int CountFixedBodies()
    {
        int count = 0;
        foreach (RigidBody body in world.RigidBodies)
            if (body.Tag is Scenery && body.MotionType == MotionType.Static) count++;
        return count;
    }

    private bool CheckYardPassage()
    {
        if (Ray(YardProbe, Vector3.Forward, 12) is not Hit { Fixed: { } container } ||
            container != yardProbeContainer ||
            Ray(YardCheckpoint + 2 * Vector3.Up, Vector3.Down, 3) is not Hit { Fixed: { Name: "Dock paving" } })
            return false;

        Vector3 savedFeet = feet;
        feet = new Vector3(YardProbe.X, YardCheckpoint.Y, YardProbe.Z);
        SlidePlayer(Vector3.Forward * 7);
        bool blocksPlayer = feet.Z is > 16.15f and < 16.6f;
        feet = new Vector3(16.0f, YardCheckpoint.Y, 19.0f);
        SlidePlayer(Vector3.Right * 5.1f);
        bool crossesSeam = feet.X > 21;
        feet = new Vector3(-27.0f, YardCheckpoint.Y, 6.55f);
        SlidePlayer(Vector3.Forward * 7.7f);
        bool openContainer = feet.Z < -0.9f;
        feet = savedFeet;
        return blocksPlayer && crossesSeam && openContainer;
    }

    private bool YardContainerStanding()
    {
        if (fixedProps < 200 || CountFixedBodies() != expectedFixedBodies ||
            yardProbeContainer?.Body.MotionType != MotionType.Static ||
            Ray(new Vector3(39, 1.0f, 29), Vector3.Down, 2) is not Hit { Fixed: { Name: "Dock paving" } })
            return false;
        Vector3 start = new(YardProbe.X, 1.3f, 17.06f);
        if (Ray(start, Vector3.Forward, 2) is not Hit { Fixed: { } container } || container != yardProbeContainer)
            return false;

        cameraPose = new Transform3D(Basis.Identity, start);
        int pending = impacts.Count;
        Shoot();
        return shells == Magazine - 1 && impacts.Count == pending;
    }
}
