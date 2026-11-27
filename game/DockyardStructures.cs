using Godot;
using Jitter2.Collision.Shapes;
using Jitter2.Dynamics;

namespace FaultlineDemo;

public partial class Faultline
{
    private ArrayMesh? truckBollardMesh;

    private void BuildGate()
    {
        for (int index = 0; index < 16; index++)
            PaintLine(new Vector3(-38 + index * 5.55f, 0, 26.0f), 2.6f, 0.09f, dockStripe);
        for (int side = -1; side <= 1; side += 2)
        {
            PaintLine(new Vector3(side * 3.8f, 0, 34.96f), 0.095f, 15.5f, stencil);
            PaintLine(new Vector3(side * 4.45f, 0, 21.94f), 0.085f, 4.8f, dockStripe);
            for (int index = 0; index < 5; index++)
            {
                PaintLine(new Vector3(side * (6.6f + index * 3.24f), 0, 31.7f), 0.095f, 4.36f, stencil);
                AddTruckBollard(new Vector3(side * (6.7f + index * 2.35f), 0, 28.72f));
            }
        }
        for (int index = 0; index < 9; index++)
            PaintLine(new Vector3((index - 4) * 0.81f, 0, 23.7f), 0.31f, 1.38f, stencil);
        YardLabel(dockyard, "GATE 04", new Vector3(0, 0.009f, 34.1f), 0.037f, new Color("#c9c3b2"),
            new Vector3(-90, 0, 0));
        YardLabel(dockyard, "CUSTOMS", new Vector3(0, 0.009f, 22.17f), 0.020f, new Color("#e2b978"),
            new Vector3(-90, 0, 0));

        Scenery sign = FixedObject("Terminal gantry", new Vector3(0, 0, 39.45f), steel);
        for (int side = -1; side <= 1; side += 2)
        {
            SolidPart(sign, new Vector3(side * 6.76f, 2.68f, 0), new Vector3(0.32f, 5.35f, 0.39f));
            SolidPart(sign, new Vector3(side * 6.76f, 0.22f, 0), new Vector3(0.68f, 0.44f, 0.68f), concrete.Skin);
            YardDetail(sign.Visual, new Vector3(side * 5.55f, 5.96f, 0), new Vector3(0.23f, 0.19f, 0.23f), warmBeacon);
            FixedAsset("Lane separator", barrierMesh, new Vector3(side * 7.9f, 0, 39.5f), 0.76f, concrete, side * 0.1f);
        }
        SolidPart(sign, new Vector3(0, 5.34f, 0), new Vector3(13.80f, 0.64f, 0.57f));
        YardDetail(sign.Visual, new Vector3(0, 5.73f, 0), new Vector3(11.12f, 0.52f, 0.14f), steel.Cut);
        YardLabel(sign.Visual, "BREAKWATER   /   TERMINAL 04", new Vector3(0, 5.73f, 0.093f), 0.0118f);
        YardLabel(sign.Visual, "GATE 04   /   OUTBOUND", new Vector3(0, 5.35f, -0.30f), 0.0140f,
            new Color("#f4c788"), new Vector3(0, 180, 0));

        if (!smoke)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 mount = new(side * 4.75f, 4.97f, -0.23f);
                YardDetail(sign.Visual, mount + Vector3.Up * 0.045f, new Vector3(1.13f, 0.10f, 0.27f), steel.Skin);
                YardDetail(sign.Visual, mount, new Vector3(0.99f, 0.027f, 0.21f), side < 0 ? lamp : coldBeacon, shadow: false);
                var worklight = new SpotLight3D
                {
                    Position = mount + Vector3.Down * 0.055f, SpotRange = 18, SpotAngle = 44,
                    SpotAngleAttenuation = 0.61f, SpotAttenuation = 0.8f,
                    LightColor = side < 0 ? new Color("#ffe0b3") : new Color("#b3dafa"),
                    LightEnergy = side < 0 ? 5.6f : 4.6f,
                    LightVolumetricFogEnergy = 0.53f, ShadowEnabled = side < 0, ShadowBlur = 1.6f
                };
                sign.Visual.AddChild(worklight);
                worklight.LookAt(new Vector3(side * 5.8f, 0.1f, 32.5f), Vector3.Forward);
            }
        }

        CheckpointBooth(new Vector3(10.8f, 0, 34.1f));
        Trailer(new Vector3(-15.5f, 0, 35.1f), -0.06f, 3);
        Trailer(new Vector3(-24.5f, 0, 34.2f), 0.10f, 2);
        Trailer(new Vector3(22.0f, 0, 35.2f), Mathf.Pi, 0);
        BuildTruck(4, new Vector3(-6.35f, 0, 34.15f), -Mathf.Pi * 0.5f, truckPaint[0]);
        BuildTruck(7, new Vector3(18.05f, 0, 30.43f), Mathf.Pi * 0.5f, truckPaint[1]);
        RoadCone(new Vector3(2.15f, 0, 25.65f));
        RoadCone(new Vector3(2.38f, 0, 24.75f));
        RoadCone(new Vector3(-3.47f, 0, 26.7f));
        LooseAsset("Empty steel drum", drumMesh, new Vector3(-2.65f, 0, 25.45f), 0.91f, steel, 15, 0.15f, drum: true);
        LooseAsset("Cargo case", supplyBin, new Vector3(3.85f, 0, 23.60f), 0.54f, polymer, 6.5f, 0.24f);
        LooseAsset("Inspection toolbox", toolbox, new Vector3(-4.76f, 0, 16.4f), 0.34f, steel, 6, -0.24f);
        for (int index = 0; index < 6; index++)
        {
            float x = -37.5f + index * 2.12f;
            FixedAsset("Outbound freight crate", crateMesh, new Vector3(x, 0.16f, 32.2f + index % 2 * 0.54f),
                0.95f + 0.2f * (index % 3), timber, index * 0.12f);
            PalletAt(new Vector3(x, 0, 32.2f + index % 2 * 0.54f), index * 0.12f);
            if (index % 2 == 0)
                LooseAsset("Transport dolly", handTruck, new Vector3(x - 0.14f, 0, 35.5f), 1.25f, steel, 13, -0.5f);
        }
        PoleLight(new Vector3(-9.3f, 0, 29.2f), 6.8f, LampAmber, new Vector3(-1.4f, 0, 23.0f), shadows: true);
        PoleLight(new Vector3(7.7f, 0, 25.0f), 6.8f, LampBlue, new Vector3(12.9f, 0, 30));
        PoleLight(new Vector3(-31.2f, 0, 36.9f), 7.2f, LampAmber, new Vector3(-30.7f, 0, 26.5f));
        PoleLight(new Vector3(29.3f, 0, 35.2f), 7.4f, LampBlue, new Vector3(20.2f, 0, 27.4f));
    }

    private void AddTruckBollard(Vector3 at)
    {
        const float radius = 0.103f, height = 1.10f, footRadius = 0.178f, footHeight = 0.11f;
        Scenery bollard = FixedObject("Steel bollard", at, steel);
        AddCylinder(radius, height);
        AddCylinder(footRadius, footHeight);
        if (smoke) return;

        if (truckBollardMesh == null)
        {
            var mesh = new ArrayMesh();
            Revolve(mesh, steel.Skin, [new(radius, footHeight), new(radius, 0.73f)], sides: 48);
            Revolve(mesh, dockStripe, [new(radius, 0.73f), new(radius, 0.91f)], sides: 48);
            Revolve(mesh, steel.Skin,
            [
                new(radius, 0.91f), new(radius, 1.039f), new(0.100f, 1.059f), new(0.090f, 1.078f),
                new(0.072f, 1.092f), new(0.048f, 1.099f), new(0, height)
            ], sides: 48);
            Revolve(mesh, steel.Cut,
            [
                new(footRadius, 0), new(footRadius, 0.078f), new(0.173f, 0.096f),
                new(0.155f, footHeight), new(radius, footHeight)
            ], sides: 48);
            truckBollardMesh = mesh;
        }
        bollard.Visual.AddChild(new MeshInstance3D { Mesh = truckBollardMesh });

        void AddCylinder(float cylinderRadius, float cylinderHeight) => bollard.Body.AddShape(
            new TransformedShape(new CylinderShape(cylinderHeight, cylinderRadius),
                Physics(Vector3.Up * (cylinderHeight * 0.5f))),
            MassInertiaUpdateMode.Preserve);
    }

    private void CheckpointBooth(Vector3 at)
    {
        Scenery booth = FixedObject("Gatehouse", at, shutters);
        SolidPart(booth, new Vector3(0, 0.63f, 0), new Vector3(4.3f, 1.26f, 3.1f), concrete.Skin);
        SolidPart(booth, new Vector3(0, 2.23f, 0), new Vector3(4.23f, 1.91f, 3.06f), glass.Skin);
        SolidPart(booth, new Vector3(0, 3.33f, 0.09f), new Vector3(4.66f, 0.34f, 3.53f), steel.Skin);
        for (int side = -1; side <= 1; side += 2)
        for (int end = -1; end <= 1; end += 2)
            YardDetail(booth.Visual, new Vector3(side * 2.11f, 2.08f, end * 1.53f), new Vector3(0.14f, 2.12f, 0.14f), steel.Skin);
        for (int index = -1; index <= 1; index++)
            YardDetail(booth.Visual, new Vector3(index, 2.2f, -1.54f), new Vector3(0.081f, 1.96f, 0.075f), steel.Skin);
        YardDetail(booth.Visual, new Vector3(0, 1.61f, -0.42f), new Vector3(3.65f, 0.33f, 0.76f), timber.Skin);
        YardDetail(booth.Visual, new Vector3(0, 3.126f, -0.34f), new Vector3(2.8f, 0.045f, 0.21f), warmBeacon);
        YardLabel(booth.Visual, "TRAFFIC CONTROL", new Vector3(0, 0.90f, -1.56f), 0.0087f, null, new Vector3(0, 180, 0));
        FixedAsset("Gate power cabinet", utilityMesh, at + new Vector3(2.8f, 0, 0.85f), 1.12f, cladding, -0.16f);
        FixedAsset("Road grit bin", supplyBin, at + new Vector3(-2.65f, 0, -1.93f), 0.61f, steel, 0.05f);
        if (smoke) return;
        booth.Visual.AddChild(new OmniLight3D
        {
            Position = new Vector3(0, 2.70f, -1.71f), LightColor = LampAmber, OmniRange = 6,
            LightEnergy = 2.4f, LightVolumetricFogEnergy = 0.30f
        });
    }

    private void BuildContainerYard()
    {
        float[] rows = [-39.0f, -27.0f, -20.8f];
        float[] bays = [-18.5f, -7.7f, 2.75f, 13.0f];
        for (int row = 0; row < rows.Length; row++)
        for (int bay = 0; bay < bays.Length; bay++)
        {
            Vector3 ground = new(rows[row], 0, bays[bay]);
            bool through = row == 1 && bay == 2;
            int color = (row * 3 + bay) % containerPaint.Length;
            float length = row == 0 && bay is 0 or 2 ? 9.0f : 6.06f;
            Scenery container = ShippingContainer(ground, color, length, row * 10 + bay + 42, through);
            if (row == 1 && bay == 3) yardProbeContainer = container;
            if (!through && (row + bay) % 3 != 1)
                ShippingContainer(ground + Vector3.Up * 2.65f, (color + 1) % containerPaint.Length,
                    length, row * 10 + bay + 78, false);
        }
        for (int index = 0; index < 7; index++)
        {
            float z = -18.8f + index * 5.91f;
            float edge = index % 2 == 0 ? -35.56f : -30.50f;
            PalletAt(new Vector3(edge, 0, z), -0.16f);
            FixedAsset("Fixed freight crate", crateMesh, new Vector3(edge - 0.16f, 0.16f, z), 0.83f + 0.15f * (index % 3),
                timber, 0.13f * (index % 4));
            FixedAsset("Spare cable case", supplyBin, new Vector3(edge + 0.25f, 0, z - 1.37f), 0.5f, steel, -0.15f);
            if (index % 2 == 0)
                LooseAsset("Steel storage drum", drumMesh, new Vector3(edge - 0.2f, 0, z + 1.31f),
                    0.96f, cladding, 19, index * 0.2f, drum: true);
            if (index % 3 == 0)
                FixedAsset("Hand truck", handTruck, new Vector3(edge + 0.18f, 0, z + 2.12f), 1.28f, steel, 0.37f);
            PaintLine(new Vector3(-34.3f, 0, z), 0.072f, 3.7f, stencil);
        }
        for (int index = 0; index < 4; index++)
        {
            float z = 19.9f - index * 11.7f;
            RoadCone(new Vector3(-24.0f, 0, z));
            RoadCone(new Vector3(-23.7f, 0, z - 0.72f));
            PoleLight(new Vector3(-37.24f, 0, z), 7.35f, index % 2 == 0 ? LampAmber : LampBlue,
                new Vector3(-33, 0, z - 4.6f), shadows: index == 0);
        }
        Scenery stackSign = FixedObject("West stacks marker", new Vector3(-28.0f, 0, 21.8f), steel);
        SolidPart(stackSign, new Vector3(0, 1.62f, 0), new Vector3(0.13f, 3.24f, 0.13f));
        SolidPart(stackSign, new Vector3(0, 2.82f, 0.02f), new Vector3(2.72f, 0.60f, 0.16f), steel.Cut);
        YardLabel(stackSign.Visual, "WEST STACKS", new Vector3(0, 2.82f, 0.112f), 0.0088f, new Color("#f2c68a"));
        YardLabel(dockyard, "B  /  STACKS", new Vector3(-32.3f, 0.009f, 20.15f), 0.029f, new Color("#c5c8bd"),
            new Vector3(-90, 0, 0));
    }

    private Scenery ShippingContainer(Vector3 at, int color, float length, int serial, bool through)
    {
        const float width = 2.47f, height = 2.65f;
        float end = length * 0.5f;
        Material paint = containerPaint[color];
        Scenery prop = FixedObject(through ? "Open freight container" : "Freight container", at, cladding);
        if (through)
        {
            for (int side = -1; side <= 1; side += 2)
                SolidPart(prop, new Vector3(side * (width * 0.5f - 0.06f), height * 0.5f, 0),
                    new Vector3(0.13f, height, length), paint);
            SolidPart(prop, new Vector3(0, height - 0.06f, 0), new Vector3(width, 0.12f, length), paint);
            YardDetail(prop.Visual, new Vector3(0, 0.018f, 0), new Vector3(width - 0.23f, 0.029f, length), timber.Skin);
            YardDetail(prop.Visual, new Vector3(0, height - 0.138f, -0.8f), new Vector3(0.64f, 0.032f, 0.07f), warmBeacon);
            if (!smoke) prop.Visual.AddChild(new OmniLight3D
            {
                Position = new Vector3(0, 2.34f, -0.8f), LightColor = LampAmber, LightEnergy = 1.29f, OmniRange = 4.0f
            });
        }
        else
        {
            SolidPart(prop, new Vector3(0, height * 0.5f, 0), new Vector3(width, height, length), paint);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * (width * 0.5f - 0.045f);
            for (int level = 0; level <= 1; level++)
                YardDetail(prop.Visual, new Vector3(x, 0.065f + level * (height - 0.13f), 0),
                    new Vector3(0.105f, 0.105f, length + 0.025f), steel.Cut);
            for (int edge = -1; edge <= 1; edge += 2)
            {
                YardDetail(prop.Visual, new Vector3(x, height * 0.5f, edge * (end - 0.04f)),
                    new Vector3(0.12f, height, 0.11f), steel.Cut);
                if (!through)
                {
                    YardDetail(prop.Visual, new Vector3(side * 0.54f, 1.325f, edge * (end + 0.027f)),
                        new Vector3(0.046f, 2.27f, 0.057f), steel.Cut);
                    YardDetail(prop.Visual, new Vector3(side * 0.45f, 1.15f, edge * (end + 0.044f)),
                        new Vector3(0.24f, 0.052f, 0.056f), steel.Cut);
                }
            }
        }
        if (!through) YardLabel(prop.Visual, $"BWXU {serial:0000}", new Vector3(0.55f, 2.40f, end + 0.067f), 0.0047f);
        YardLabel(prop.Visual, $"BWXU {serial:0000}", new Vector3(-width * 0.5f - 0.02f, 2.11f, -1.52f),
            0.0058f, null, new Vector3(0, -90, 0));
        return prop;
    }

    private void PalletAt(Vector3 at, float yaw)
    {
        Scenery pallet = FixedObject("Loading pallet", at, timber, yaw);
        SolidPart(pallet, new Vector3(0, 0.145f, 0), new Vector3(1.47f, 0.036f, 1.05f));
        for (int slat = -1; slat <= 1; slat++)
            SolidPart(pallet, new Vector3(slat * 0.55f, 0.059f, 0), new Vector3(0.15f, 0.118f, 1.02f));
    }

    private void RoadCone(Vector3 at)
    {
        const float center = 0.105f, baseHeight = 0.054f, coneHeight = 0.585f;
        Vector3 baseSize = new(0.40f, baseHeight, 0.40f);
        Vector3 baseOffset = Vector3.Up * (baseHeight * 0.5f - center);
        Vector3 coneOffset = Vector3.Up * (0.05f + coneHeight * 0.25f - center);
        LooseProp cone = AddLooseProp("Traffic cone", at + Vector3.Up * (center + 0.008f), polymer, 2.6f,
            [new TransformedShape(new BoxShape(Physics(baseSize)), Physics(baseOffset)),
                new TransformedShape(new ConeShape(0.174f, coneHeight), Physics(coneOffset))], friction: 0.68f);
        YardDetail(cone.Visual, baseOffset, baseSize, dockRubber);
        if (smoke) return;
        ConeBand(0.05f, 0.27f, 0.158f, 0.119f, dockStripe);
        ConeBand(0.32f, 0.085f, 0.119f, 0.100f, stencil);
        ConeBand(0.405f, 0.23f, 0.100f, 0.041f, dockStripe);

        void ConeBand(float bottom, float length, float wide, float narrow, Material material)
        {
            var mesh = new CylinderMesh { TopRadius = narrow, BottomRadius = wide, Height = length, RadialSegments = 12, Rings = 0 };
            cone.Visual.AddChild(new MeshInstance3D
            {
                Position = Vector3.Up * (bottom + length * 0.5f - center), Mesh = mesh, MaterialOverride = material
            });
        }
    }

    private void Trailer(Vector3 at, float yaw, int color)
    {
        Scenery trailer = FixedObject("Parked freight trailer", at, cladding, yaw);
        SolidPart(trailer, new Vector3(0, 2.56f, 0), new Vector3(2.65f, 2.74f, 10.9f), containerPaint[color]);
        SolidPart(trailer, new Vector3(0, 1.04f, 0), new Vector3(2.39f, 0.48f, 10.56f), steel.Skin);
        for (int side = -1; side <= 1; side += 2)
        {
            BoxCollider(trailer, new Vector3(side * 1.06f, 0.46f, -3.10f), new Vector3(0.51f, 0.90f, 2.05f));
            SolidPart(trailer, new Vector3(side * 0.78f, 0.39f, 3.32f), new Vector3(0.13f, 0.78f, 0.23f), steel.Skin);
            YardDetail(trailer.Visual, new Vector3(side * 1.34f, 1.32f, 0), new Vector3(0.037f, 0.09f, 10.84f), steel.Cut);
            YardDetail(trailer.Visual, new Vector3(side * 0.97f, 0.78f, -5.326f), new Vector3(0.30f, 0.12f, 0.055f), warmBeacon);
            for (int wheel = 0; wheel < 2; wheel++)
            {
                Vector3 axle = new(side * 1.18f, 0.47f, -3.63f + wheel * 1.08f);
                WheelDisk(trailer.Visual, axle, 0.465f, 0.39f, dockRubber);
                WheelDisk(trailer.Visual, axle + Vector3.Right * (side * 0.198f), 0.27f, 0.034f, steel.Cut);
                WheelDisk(trailer.Visual, axle + Vector3.Right * (side * 0.222f), 0.135f, 0.041f, steel.Skin);
            }
        }
        YardLabel(trailer.Visual, "BREAKWATER LOGISTICS", new Vector3(-1.34f, 2.59f, 0.1f), 0.012f, null,
            new Vector3(0, -90, 0));
        YardLabel(trailer.Visual, "BREAKWATER LOGISTICS", new Vector3(1.34f, 2.59f, 0.1f), 0.012f, null,
            new Vector3(0, 90, 0));
    }

    private void WheelDisk(Node3D owner, Vector3 at, float radius, float width, Material skin)
    {
        if (smoke) return;
        owner.AddChild(new MeshInstance3D
        {
            Position = at, Rotation = new Vector3(0, 0, Mathf.Pi * 0.5f), MaterialOverride = skin,
            Mesh = new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = width, RadialSegments = 22, Rings = 1 }
        });
    }
}
