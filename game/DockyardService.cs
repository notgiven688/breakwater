using Godot;

namespace FaultlineDemo;

public partial class Faultline
{
    private void BuildServiceShed()
    {
        BuildServiceShell();

        for (int i = 0; i < 5; i++)
        {
            float z = -6.1f + i * 3.55f;
            StockedRack(new Vector3(45.47f, 0, z), i);
            FixedAsset("Spare parts case", supplyBin, new Vector3(44.57f, 0, z - 0.68f), 0.45f, steel, i * 0.15f);
            FixedAsset("Spare parts case", supplyBin, new Vector3(44.55f, 0.45f, z - 0.70f), 0.35f, steel, -0.04f);
            bool toolStation = i == 2;
            Workbench(new Vector3(39.7f + (i % 2) * 1.63f, 0, z), -Mathf.Pi * 0.5f,
                vise: toolStation || i % 2 != 0, toolStation: toolStation);
            LooseAsset("Tool chest", toolbox, new Vector3(39.75f + (i % 2) * 1.63f, toolStation ? 0.28f : 1.03f, z + 0.41f),
                0.27f, steel, 5.5f, 0.13f + 0.18f * i);
            if (i % 2 == 0 && !toolStation)
                LooseAsset("Bench generator", generatorMesh, new Vector3(39.72f, 1.03f, z - 0.51f),
                    0.59f, steel, 24, -0.55f);
            FixedAsset("Transport dolly", handTruck, new Vector3(38 + (i % 2) * 0.51f, 0, z - 0.81f),
                1.24f, steel, -0.68f + 0.3f * i);
        }
        for (int i = 0; i < 5; i++)
        {
            float z = -6.7f + i * 4.10f;
            LooseAsset("Hydraulic oil drum", drumMesh, new Vector3(32.0f + (i % 2) * 1.58f, 0, z),
                0.89f + (i % 3) * 0.06f, cladding, 26, i * 0.21f, drum: true);
            LooseAsset("Equipment case", supplyBin, new Vector3(34.25f, 0, z + 1.1f), 0.47f, polymer, 7, i * -0.23f);
            FixedAsset("Workshop cabinet", utilityMesh, new Vector3(46.10f, 0, z - 0.87f), 1.27f, cladding, -1.57f);
        }
        for (int index = 0; index < 5; index++)
        {
            float z = 14.65f + index * 1.53f;
            RoadCone(new Vector3(28.15f + (index % 2) * 0.29f, 0, z));
            if (index % 2 == 0)
                FixedAsset("Service lane barrier", barrierMesh, new Vector3(31.15f, 0, z), 0.74f, concrete, Mathf.Pi * 0.5f);
        }
        FixedAsset("Spare control cabinet", utilityMesh, new Vector3(33.3f, 0, 14.55f), 1.51f, cladding);
        ShippingContainer(new Vector3(40.25f, 0, 18.95f), 1, 6.06f, 137, false);
        ShippingContainer(new Vector3(43.7f, 0, 19.97f), 2, 9.0f, 138, false);
        ShippingContainer(new Vector3(43.7f, 2.65f, 19.97f), 3, 9.0f, 145, false);
        PoleLight(new Vector3(25.5f, 0, 13.15f), 7.4f, LampAmber, new Vector3(32.1f, 0.1f, 10), shadows: true);
        PoleLight(new Vector3(45.4f, 0, 19.1f), 7.4f, LampBlue, new Vector3(39.1f, 0, 24.0f));
        BuildPackingStation(new Vector3(30.15f, 0, 4.45f), Mathf.Pi * 0.54f, 0.42f);
        StackCartons(new Vector3(42.35f, 0, -5.50f), 0.82f, 0.44f, 3);
        StackCartons(new Vector3(43.05f, 0, -5.30f), 0.97f, 0.36f, 2);
        BuildServiceCurtain();
    }

    private void BuildServiceShell()
    {
        const float firstRafter = -7.75f, baySpacing = 6.55f, rafterBottom = 4.91f;
        const float frontX = 27.57f, rearX = 46.36f, footingHeight = 0.44f;
        Piece[] rearPosts = new Piece[4], rafters = new Piece[4];
        for (int frame = 0; frame < rafters.Length; frame++)
        {
            float z = firstRafter + baySpacing * frame;
            FixedBox("Service column footing", new Vector3(frontX, footingHeight * 0.5f, z),
                new Vector3(0.66f, footingHeight, 0.65f), concrete);
            float frontCenter = (rafterBottom + footingHeight) * 0.5f;
            Piece front = Box("Service stanchion", new Vector3(frontX, frontCenter, z),
                new Vector3(0.32f, rafterBottom - footingHeight, 0.35f), steel);
            YardDetail(front.Visual, new Vector3(-0.169f, 0.69f - frontCenter, 0),
                new Vector3(0.032f, 0.49f, 0.18f), dockStripe);
            rearPosts[frame] = Box("Service rear stanchion", new Vector3(rearX, rafterBottom * 0.5f, z),
                new Vector3(0.32f, rafterBottom, 0.35f), steel);
            rafters[frame] = Box("Service rafter", new Vector3((frontX + rearX) * 0.5f, 5.04f, z),
                new Vector3(rearX - frontX + 0.32f, 0.26f, 0.34f), steel);
            Attach(rafters[frame], 2, front, rearPosts[frame]);
        }

        float[] bayEdges = [-8.5f, firstRafter + baySpacing, firstRafter + 2 * baySpacing, 12.6f];
        for (int bay = 0; bay < bayEdges.Length - 1; bay++)
        {
            float middle = (bayEdges[bay] + bayEdges[bay + 1]) * 0.5f;
            float length = bayEdges[bay + 1] - bayEdges[bay];
            float z = firstRafter + baySpacing * bay;
            Piece rear = WarehousePanel("Maintenance rear wall", new Vector3(46.70f, 2.60f, middle),
                new Vector3(0.34f, 5.20f, length - 0.025f), Vector3.Right);
            Attach(rear, 2, rearPosts[bay], rearPosts[bay + 1]);
            Piece fascia = Box("Maintenance fascia", new Vector3(27.265f, 4.91f, middle),
                new Vector3(0.23f, 0.84f, length - 0.025f), steel with { Skin = steel.Cut });
            Attach(fascia, 2, rafters[bay], rafters[bay + 1]);
            YardDetail(fascia.Visual, new Vector3(-0.14f, -0.35f, 0),
                new Vector3(0.027f, 0.062f, length - 0.2f), warmBeacon);
            if (bay == 1)
                YardLabel(fascia.Visual, "02    /    MAINTENANCE", new Vector3(-0.15f, 0.10f, 0), 0.019f,
                    new Color("#e9d9c5"), new Vector3(0, -90, 0));

            for (int strip = 0; strip < 4; strip++)
            {
                const float width = 4.90f;
                Piece roof = WarehousePanel("Maintenance roof panel",
                    new Vector3(37.1f + (strip - 1.5f) * width, 5.35f, middle),
                    new Vector3(width - 0.025f, 0.28f, length - 0.025f), Vector3.Up);
                Attach(roof, 2, rafters[bay], rafters[bay + 1]);
                if (strip == 1) ShedStrip(roof, new Vector3(33.25f, 4.76f, z + 4.39f), LampAmber);
                if (strip == 2) ShedStrip(roof, new Vector3(41.05f, 4.76f, z + 4.39f), LampBlue);
                if (strip == 1 && bay == 0) MountChain(roof, "Bay 02 load chain", new Vector3(33.90f, 4.78f, -3.25f), 14, 0.14f);
                if (strip == 1 && bay == 1) MountChain(roof, "Bay 03 load chain", new Vector3(36.15f, 4.78f, 3.30f), 13, -0.35f);
            }

            PaintLine(new Vector3(33.25f, 0, z + 1.18f), 10.3f, 0.075f, dockStripe);
            YardLabel(dockyard, $"BAY {bay + 1:00}", new Vector3(29.3f, 0.009f, z + 3.45f), 0.019f,
                new Color("#d1baa0"), new Vector3(-90, 0, -90));
        }

        for (int end = -1; end <= 1; end += 2)
        {
            float z = 2.05f + end * 10.37f;
            Piece rafter = end < 0 ? rafters[0] : rafters[^1];
            for (int panel = 0; panel < 2; panel++)
            {
                Piece wall = WarehousePanel("Maintenance end wall", new Vector3(38.27f + panel * 5.50f, 2.56f, z),
                    new Vector3(5.475f, 5.12f, 0.31f), Vector3.Back);
                Attach(wall, 1, rafter);
            }
            Piece header = WarehousePanel("Maintenance end header", new Vector3(31.55f, 4.69f, z),
                new Vector3(7.9f, 1.13f, 0.31f), Vector3.Back);
            Attach(header, 1, rafter);
        }

        void MountChain(Piece roof, string name, Vector3 anchor, int links, float yaw)
        {
            YardDetail(roof.Visual, roof.Visual.ToLocal(anchor) + Vector3.Up * 0.27f,
                new Vector3(0.12f, 0.33f, 0.12f), steel.Skin);
            BuildHangingChain(name, roof.Visual, roof.Body, anchor, links, yaw);
        }
    }

    private void StockedRack(Vector3 at, int bay)
    {
        const float height = 2.22f, yaw = -Mathf.Pi * 0.5f;
        float modelScale = height / shopRack.Bounds.Size.Y;
        Vector3 size = shopRack.Bounds.Size * modelScale;
        Scenery rack = FixedObject("Steel parts rack", at + Vector3.Up * (height * 0.5f), cladding, yaw);
        if (!smoke) DisplayImportedProp(rack.Visual, shopRack, modelScale);
        for (int side = -1; side <= 1; side += 2)
        for (int end = -1; end <= 1; end += 2)
            BoxCollider(rack, new Vector3(side * (size.X * 0.5f - 0.018f), 0, end * (size.Z * 0.5f - 0.018f)),
                new Vector3(0.044f, height, 0.044f));
        int shelf = 0;
        foreach (float top in new[] { 0.42f, 0.91f, 1.40f, 1.90f })
        {
            float level = top * modelScale;
            BoxCollider(rack, new Vector3(0, level - height * 0.5f - 0.018f, 0), new Vector3(size.X, 0.042f, size.Z));
            var item = (shelf++ + bay) % 3 == 0 ? toolbox : supplyBin;
            float offset = shelf % 2 == 0 ? -0.18f : 0.16f;
            FixedAsset(item == toolbox ? "Shelved tool chest" : "Shelved parts bin", item,
                at + new Vector3(-0.071f, level, offset), item == toolbox ? 0.23f : 0.22f, steel, yaw);
        }
    }

    private void Workbench(Vector3 at, float yaw, bool vise, bool toolStation)
    {
        Scenery bench = FixedObject(toolStation ? "Fitter's workbench" : "Service workbench", at, steel, yaw);
        SolidPart(bench, new Vector3(0, 0.963f, 0), new Vector3(2.18f, 0.131f, 0.82f), timber.Skin);
        SolidPart(bench, new Vector3(0, 0.24f, 0.02f), new Vector3(1.97f, 0.077f, 0.71f));
        for (int side = -1; side <= 1; side += 2)
        for (int end = -1; end <= 1; end += 2)
        {
            SolidPart(bench, new Vector3(side * 0.94f, 0.47f, end * 0.34f), new Vector3(0.10f, 0.94f, 0.10f));
        }
        DetailWorkbench(bench.Visual, vise, toolStation);
        if (toolStation) OutfitWorkbench(bench, yaw);
    }

    private void ShedStrip(Piece roof, Vector3 worldPosition, Color tint)
    {
        if (smoke) return;
        Vector3 at = roof.Visual.ToLocal(worldPosition);
        YardDetail(roof.Visual, at, new Vector3(1.75f, 0.13f, 0.24f), steel.Skin);
        for (int side = -1; side <= 1; side += 2)
            YardDetail(roof.Visual, at + new Vector3(side * 0.67f, 0.24f, 0), new Vector3(0.05f, 0.42f, 0.05f), steel.Skin);

        Node3D lighting = new() { Name = "Service strip light" };
        roof.Visual.AddChild(lighting);
        roof.BuiltInLighting = lighting;
        YardDetail(lighting, at - Vector3.Up * 0.075f, new Vector3(1.66f, 0.025f, 0.185f),
            tint == LampAmber ? lamp : coldBeacon, shadow: false);
        lighting.AddChild(new SpotLight3D
        {
            Position = at - Vector3.Up * 0.11f, Rotation = new Vector3(-Mathf.Pi * 0.5f, 0, 0),
            LightColor = tint, SpotAngle = 55, SpotRange = 8.9f, SpotAttenuation = 0.82f, SpotAngleAttenuation = 0.68f,
            LightEnergy = tint == LampAmber ? 4.9f : 4.2f, LightVolumetricFogEnergy = 0.31f
        });
        if (tint == LampAmber)
            AddLightShaft(lighting, at + Vector3.Down * 0.13f, at + new Vector3(0.12f, -4.59f, -0.33f),
                new Vector2(1.48f, 1.13f), new Color("#ffd19e"), 0.028f);
    }

    private void BuildQuay()
    {
        for (int wing = 0; wing < 2; wing++)
        {
            float inner = wing == 0 ? -19.3f : 19.4f;
            float direction = wing == 0 ? -1 : 1;
            int stations = wing == 0 ? 5 : 6;
            for (int index = 0; index < stations; index++)
            {
                float x = inner + direction * 4.69f * index;
                Scenery seawall = FixedBox("Quayside bumper", new Vector3(x, 0.38f, -29.55f),
                    new Vector3(4.52f, 0.76f, 0.57f), concrete);
                YardDetail(seawall.Visual, new Vector3(0, 0.20f, 0.29f), new Vector3(4.48f, 0.12f, 0.026f), dockStripe);
                if (index % 2 == 0)
                    FixedAsset("Mooring controls", utilityMesh, new Vector3(x, 0, -27.32f), 1.36f, cladding, 0.09f * index);
                else
                    FixedAsset("Dockside generator", generatorMesh, new Vector3(x, 0, -25.2f), 0.79f, steel, -0.18f);
                FixedAsset("Quayside locker", supplyBin, new Vector3(x + 0.87f, 0, -26.07f), 0.54f, steel, 0.15f);
                if (index % 2 == 0)
                    LooseAsset("Spill kit drum", drumMesh, new Vector3(x - 1.13f, 0, -24.7f),
                        0.93f, cladding, 24, drum: true);
                // Keep these cones clear of the longer containers.
                float coneX = index == 4 ? x + (wing == 0 ? 1.2f : -2.65f) : x - 0.92f;
                RoadCone(new Vector3(coneX, 0, -22.15f));
                PaintLine(new Vector3(x, 0, -28.48f), 2.4f, 0.09f, dockStripe);
            }
            PoleLight(new Vector3(inner + 2 * direction, 0, -22.7f), 7.10f, LampBlue,
                new Vector3(inner + 6 * direction, 0, -26.3f), shadows: wing == 1);
            PoleLight(new Vector3(inner + 18.2f * direction, 0, -25.0f), 7.45f, LampAmber,
                new Vector3(inner + 13 * direction, 0, -25.3f));
        }
        QuayGantry(new Vector3(-34.1f, 0, -23.0f), 0.18f);
        ShippingContainer(new Vector3(37.4f, 0, -20.4f), 3, 9.0f, 216, false);
        ShippingContainer(new Vector3(43.1f, 0, -18.22f), 1, 6.06f, 218, false);
        ShippingContainer(new Vector3(43.1f, 2.65f, -18.22f), 2, 6.06f, 229, false);
        for (int index = 0; index < 6; index++)
        {
            float z = -20.0f + index * 2.25f;
            FixedAsset("Quay barrier", barrierMesh, new Vector3(23.78f, 0, z), 0.72f, concrete, -Mathf.Pi * 0.5f);
            if (index % 2 == 0)
            {
                FixedAsset("Marine supply crate", crateMesh, new Vector3(28.7f, 0.16f, z), 0.91f, timber, 0.27f);
                PalletAt(new Vector3(28.7f, 0, z), 0.23f);
                LooseAsset("Marine supply drum", drumMesh, new Vector3(30.2f, 0, z - 0.35f),
                    0.95f, cladding, 20, drum: true);
            }
        }
    }

    private void QuayGantry(Vector3 at, float yaw)
    {
        Scenery gantry = FixedObject("Quay crane gantry", at, steel, yaw);
        for (int leg = -1; leg <= 1; leg += 2)
        {
            SolidPart(gantry, new Vector3(leg * 4.6f, 5.65f, 0), new Vector3(0.62f, 11.3f, 0.54f));
            SolidPart(gantry, new Vector3(leg * 4.6f, 0.33f, 0), new Vector3(1.05f, 0.66f, 0.94f), concrete.Skin);
            YardDetail(gantry.Visual, new Vector3(leg * 4.6f, 1.12f, 0.28f), new Vector3(0.27f, 1.53f, 0.045f), dockStripe);
            Brace(gantry.Visual, new Vector3(leg * 4.6f, 8.7f, 0), new Vector3(leg * 2.3f, 11.06f, 0), 0.28f);
        }
        SolidPart(gantry, new Vector3(1.63f, 11.24f, 0), new Vector3(15.55f, 0.57f, 0.70f));
        YardDetail(gantry.Visual, new Vector3(2.14f, 11.58f, 0), new Vector3(14.4f, 0.17f, 0.40f), dockStripe);
        YardDetail(gantry.Visual, new Vector3(8.63f, 11.64f, 0), new Vector3(0.22f, 0.19f, 0.22f), warmBeacon);
        YardDetail(gantry.Visual, new Vector3(6.43f, 9.24f, 0), new Vector3(0.034f, 3.49f, 0.035f), steel.Cut);
        YardDetail(gantry.Visual, new Vector3(6.43f, 7.42f, 0), new Vector3(0.34f, 0.25f, 0.31f), dockStripe);
    }

    private void Brace(Node3D parent, Vector3 from, Vector3 to, float width)
    {
        Vector3 direction = to - from;
        Vector3 angle = new Quaternion(Vector3.Up, direction.Normalized()).GetEuler();
        YardDetail(parent, (from + to) * 0.5f, new Vector3(width, direction.Length(), width), steel.Skin, angle);
    }
}
