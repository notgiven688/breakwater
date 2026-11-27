using Godot;

namespace FaultlineDemo;

public partial class Faultline
{
    private void BuildServiceShed()
    {
        Scenery shed = FixedObject("Maintenance shed", new Vector3(37.1f, 0, 2.05f), shutters);
        SolidPart(shed, new Vector3(0, 5.35f, 0), new Vector3(19.6f, 0.28f, 21.1f), cladding.Skin);
        SolidPart(shed, new Vector3(9.60f, 2.62f, 0), new Vector3(0.34f, 5.24f, 20.8f));
        for (int end = -1; end <= 1; end += 2)
        {
            SolidPart(shed, new Vector3(3.98f, 2.56f, end * 10.37f), new Vector3(11.12f, 5.12f, 0.31f));
            SolidPart(shed, new Vector3(-5.55f, 4.69f, end * 10.37f), new Vector3(7.9f, 1.13f, 0.31f));
        }
        SolidPart(shed, new Vector3(-9.67f, 4.91f, 0), new Vector3(0.23f, 0.84f, 21.2f), steel.Cut);
        YardDetail(shed.Visual, new Vector3(-9.81f, 4.56f, 0), new Vector3(0.027f, 0.062f, 20.42f), warmBeacon);
        YardLabel(shed.Visual, "02    /    MAINTENANCE", new Vector3(-9.82f, 5.01f, -1.25f), 0.021f,
            new Color("#e9d9c5"), new Vector3(0, -90, 0));
        for (int bay = 0; bay < 4; bay++)
        {
            float z = -7.75f + 6.55f * bay;
            Scenery column = FixedObject("Service stanchion", new Vector3(27.57f, 0, z), steel);
            SolidPart(column, new Vector3(0, 2.63f, 0), new Vector3(0.32f, 5.26f, 0.35f));
            SolidPart(column, new Vector3(0, 0.22f, 0), new Vector3(0.66f, 0.44f, 0.65f), concrete.Skin);
            YardDetail(column.Visual, new Vector3(-0.169f, 0.69f, 0), new Vector3(0.032f, 0.55f, 0.18f), dockStripe);
            YardDetail(shed.Visual, new Vector3(-0.15f, 5.04f, z - 2.05f), new Vector3(18.8f, 0.26f, 0.34f), steel.Skin);
            if (bay < 3)
            {
                ShedStrip(shed.Visual, new Vector3(-4.85f, 4.76f, z + 2.34f), LampAmber);
                ShedStrip(shed.Visual, new Vector3(4.42f, 4.76f, z + 2.34f), LampBlue);
                PaintLine(new Vector3(33.25f, 0, z + 1.18f), 10.3f, 0.075f, dockStripe);
                YardLabel(dockyard, $"BAY {bay + 1:00}", new Vector3(29.3f, 0.009f, z + 3.45f), 0.019f,
                    new Color("#d1baa0"), new Vector3(-90, 0, -90));
            }
        }

        BuildHangingChain("Bay 02 load chain", shed.Visual, shed.Body, new Vector3(33.90f, 4.78f, -3.25f), 14, 0.14f);
        BuildHangingChain("Bay 03 load chain", shed.Visual, shed.Body, new Vector3(36.15f, 4.78f, 3.30f), 13, -0.35f);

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

    private void ShedStrip(Node3D roof, Vector3 at, Color tint)
    {
        YardDetail(roof, at, new Vector3(1.75f, 0.13f, 0.24f), steel.Skin);
        YardDetail(roof, at - Vector3.Up * 0.075f, new Vector3(1.66f, 0.025f, 0.185f),
            tint == LampAmber ? lamp : coldBeacon, shadow: false);
        if (smoke) return;
        roof.AddChild(new SpotLight3D
        {
            Position = at - Vector3.Up * 0.11f, Rotation = new Vector3(-Mathf.Pi * 0.5f, 0, 0),
            LightColor = tint, SpotAngle = 55, SpotRange = 8.9f, SpotAttenuation = 0.82f, SpotAngleAttenuation = 0.68f,
            LightEnergy = tint == LampAmber ? 4.9f : 4.2f, LightVolumetricFogEnergy = 0.31f
        });
        if (tint == LampAmber)
            AddLightShaft(roof, at + Vector3.Down * 0.13f, at + new Vector3(0.12f, -4.59f, -0.33f),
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
