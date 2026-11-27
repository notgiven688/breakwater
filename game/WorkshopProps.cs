using Godot;

namespace FaultlineDemo;

public partial class Faultline
{
    private ImportedProp drillPress = null!, compressor = null!, ladder = null!, oilTin = null!, searchlight = null!;
    private ImportedProp cableSpool = null!, cementBag = null!, drainPipes = null!, plankBundle = null!;
    private Mesh monitorCabinet = null!, monitorScreen = null!;

    private void LoadWorkshopProps()
    {
        drillPress = LoadProp("old_drill_press");
        compressor = LoadProp("old_military_compressor");
        ladder = LoadProp("wooden_ladder");
        oilTin = LoadProp("oil_tin");
        searchlight = LoadProp("portable_searchlight");
        cableSpool = LoadProp("timber_cable_spool");
        cementBag = LoadProp("cement_bag");
        drainPipes = LoadProp("concrete_pipe_stack");
        plankBundle = LoadProp("timber_plank_bundle");

        var monitor = GD.Load<PackedScene>("res://assets/depot/television_02.glb").Instantiate<Node3D>();
        monitorCabinet = ((MeshInstance3D)monitor.GetNode("Cabinet")).Mesh;
        monitorScreen = ((MeshInstance3D)monitor.GetNode("Screen")).Mesh;
        monitor.Free();
    }

    private void BuildDispatchMonitor(Piece table)
    {
        Vector3 feet = new(6.84f, 1.026f, 0.67f);
        const float yaw = -0.24f;
        Basis heading = new(Vector3.Up, yaw);
        Piece cabinet = AddPart("Dispatch monitor cabinet", monitorCabinet, polymer, table);
        AddPart("Dispatch monitor glass", monitorScreen, glass, cabinet);
        LooseAsset("Oil tin", oilTin, new Vector3(4.42f, 1.026f, 0.72f), 0.22f, steel, 2.8f, 0.40f);

        Piece AddPart(string name, Mesh mesh, Stock stock, Piece support)
        {
            Aabb bounds = mesh.GetAabb();
            Vector3 center = bounds.GetCenter();
            Piece piece = Box(name, feet + heading * center, bounds.Size, stock, angle: new Vector3(0, yaw, 0));
            piece.Visual.Name = name;
            Attach(piece, 1, support);
            if (!smoke)
            {
                piece.Visual.Mesh = null;
                piece.Visual.AddChild(new MeshInstance3D { Mesh = mesh, Position = -center });
            }
            return piece;
        }
    }

    private void BuildWorkshopProps()
    {
        // Customs inspection and the open berth.
        Asset("Wooden stepladder", ladder, new Vector3(-8.73f, 0, 13.68f), 1.38f, timber, yaw: 0.36f);
        LooseAsset("Portable searchlight", searchlight, new Vector3(-4.18f, 0, 16.30f), 0.23f, steel, 3.8f, -0.78f);
        LooseAsset("Portable searchlight", searchlight, new Vector3(4.01f, 0, -17.52f), 0.27f, steel, 4.6f, 0.40f);
        LooseAsset("Timber cable reel", cableSpool, new Vector3(-11.82f, 0, 18.62f), 0.76f, timber, 36, -0.35f, drum: true);

        // Building supplies on the apron and at the west stacks.
        Asset("Banding and lumber", plankBundle, new Vector3(-13.08f, 0, 8.87f), 0.39f, timber, yaw: 0.23f);
        LooseAsset("Concrete drainage pipes", drainPipes, new Vector3(-14.17f, 0, -7.43f), 1.39f, concrete, 150, -0.24f);
        LooseAsset("Timber cable reel", cableSpool, new Vector3(-34.80f, 0, 23.8f), 0.64f, timber, 29, 0.76f, drum: true);
        Sack(new(-13.28f, 0, 7.85f), -0.52f);
        Sack(new(-12.44f, 0, 7.95f), 0.29f);
        Sack(new(-13.28f, 0.176f, 7.90f), -0.39f);

        // Quay repairs and the maintenance shed.
        Asset("Banding and lumber", plankBundle, new Vector3(13.16f, 0, -5.58f), 0.32f, timber, yaw: 1.16f);
        LooseAsset("Concrete drainage pipes", drainPipes, new Vector3(20.32f, 0, -12.03f), 1.27f, concrete, 115, 0.41f);
        LooseAsset("Timber cable reel", cableSpool, new Vector3(15.18f, 0, 3.78f), 0.86f, timber, 42, 0.12f, drum: true);
        LooseAsset("Air compressor", compressor, new Vector3(14.22f, 0, 14.12f), 1.05f, steel, 76, 0.42f);
        LooseAsset("Air compressor", compressor, new Vector3(31.12f, 0, -9.64f), 1.16f, steel, 88, -1.35f);
        LooseAsset("Drill press", drillPress, new Vector3(37.44f, 0, -5.24f), 1.31f, steel, 45, -0.21f);
        Asset("Wooden stepladder", ladder, new Vector3(38.32f, 0, 10.72f), 1.21f, timber, yaw: -0.43f);
        LooseAsset("Oil tin", oilTin, new Vector3(37.73f, 0, -4.34f), 0.25f, steel, 3.2f, 1.02f);
        LooseAsset("Oil tin", oilTin, new Vector3(32.41f, 0, -10.57f), 0.24f, steel, 3.0f, -0.63f);
        Sack(new(19.68f, 0, -10.56f), -0.23f);
        Sack(new(20.46f, 0, -10.62f), 0.55f);

        void Sack(Vector3 at, float yaw) => LooseAsset("Cement sack", cementBag, at, 0.176f, concrete, 14, yaw);
    }
}
