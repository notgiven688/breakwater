using Godot;
using Jitter2.Collision.Shapes;
using Jitter2.Dynamics;
using Jitter2.LinearMath;

namespace FaultlineDemo;

public partial class Faultline
{
    private enum HandTool { Hammer, Wrench, Pliers, Screwdriver, Ratchet, Socket }

    private readonly Dictionary<HandTool, ArrayMesh> toolMeshes = [];
    private Material? pegboardMaterial;
    private Material? toolChrome, toolAmber, toolRed, toolBlue;

    private void OutfitWorkbench(Scenery bench, float yaw)
    {
        Vector3 board = new(0.04f, 1.332f, -0.373f);
        Vector3 boardSize = new(1.88f, 0.575f, 0.058f);
        BoxCollider(bench, board, boardSize);
        BoxCollider(bench, new Vector3(-0.79f, 1.128f, 0.192f), new Vector3(0.24f, 0.20f, 0.39f));
        for (int jaw = -1; jaw <= 1; jaw += 2)
            BoxCollider(bench, new Vector3(-0.79f, 1.249f, 0.26f + jaw * 0.104f),
                new Vector3(0.24f, 0.098f, 0.064f));

        AddHandTool(bench, yaw, HandTool.Hammer, "Ball-peen hammer", new(-0.43f, 0.037f, -0.095f), -0.34f, 0.86f,
            ToolCollider(new(0.275f, 0.043f, 0.045f), new(-0.037f, 0, 0)),
            ToolCollider(new(0.063f, 0.058f, 0.129f), new(0.111f, 0, 0)));
        AddHandTool(bench, yaw, HandTool.Wrench, "Combination wrench", new(-0.23f, 0.021f, 0.219f), 0.18f, 0.36f,
            ToolCollider(new(0.26f, 0.026f, 0.037f), new(-0.029f, 0, 0)),
            ToolCollider(new(0.086f, 0.027f, 0.072f), new(0.12f, 0, 0)));
        AddHandTool(bench, yaw, HandTool.Pliers, "Slip-joint pliers", new(0.12f, 0.029f, -0.10f), -0.23f, 0.43f,
            ToolCollider(new(0.179f, 0.044f, 0.092f), new(-0.052f, 0, 0)),
            ToolCollider(new(0.116f, 0.035f, 0.051f), new(0.078f, 0, 0)));
        AddHandTool(bench, yaw, HandTool.Screwdriver, "Flathead screwdriver", new(0.28f, 0.026f, 0.192f), 0.28f, 0.23f,
            ToolCollider(new(0.135f, 0.041f, 0.041f), new(-0.088f, 0, 0)),
            ToolCollider(new(0.187f, 0.025f, 0.024f), new(0.071f, 0, 0)));
        AddHandTool(bench, yaw, HandTool.Ratchet, "Socket ratchet", new(0.66f, 0.030f, 0.013f), -0.61f, 0.62f,
            ToolCollider(new(0.272f, 0.041f, 0.048f), new(-0.024f, 0, 0)),
            ToolCollider(new(0.071f, 0.048f, 0.071f), new(0.122f, 0, 0)));
        AddHandTool(bench, yaw, HandTool.Socket, "Deep socket", new(0.48f, 0.031f, -0.249f), 0.29f, 0.21f,
            new CylinderShape(0.055f, 0.029f));
        AddHandTool(bench, yaw, HandTool.Socket, "Deep socket", new(0.60f, 0.031f, -0.251f), -0.11f, 0.21f,
            new CylinderShape(0.055f, 0.029f));

        if (smoke) return;
        pegboardMaterial ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://tool_pegboard.gdshader") };
        var fittings = new WarehouseMesh();
        fittings.Box(board, boardSize, pegboardMaterial);
        for (int side = -1; side <= 1; side += 2)
            fittings.Box(board + new Vector3(side * 0.954f, 0, -0.005f), new Vector3(0.028f, 0.60f, 0.086f), ironwork);
        fittings.Box(board + new Vector3(0, 0.285f, 0.004f), new Vector3(1.89f, 0.033f, 0.080f), galvanized);
        fittings.Box(new Vector3(0.21f, 1.61f, -0.184f), new Vector3(0.57f, 0.06f, 0.084f), ironwork);
        fittings.Box(new Vector3(0.21f, 1.577f, -0.183f), new Vector3(0.50f, 0.014f, 0.056f), warmBeacon);
        fittings.Box(new Vector3(0.21f, 1.63f, -0.272f), new Vector3(0.094f, 0.044f, 0.12f), ironwork);
        for (int hook = 0; hook < 3; hook++)
        {
            Vector3 at = new(-0.44f + hook * 0.43f, 1.495f - 0.027f * (hook % 2), -0.338f);
            fittings.Tube(at, at + new Vector3(0, 0, 0.043f), 0.009f, galvanized);
            fittings.Tube(at + new Vector3(0, 0, 0.043f), at + new Vector3(0, 0.014f, 0.050f), 0.009f, galvanized);
        }
        fittings.Mount(bench.Visual, "Perforated pegboard and task lamp");
        MountTool(bench.Visual, HandTool.Wrench, new Vector3(-0.44f, 1.361f, -0.288f), -0.1f);
        MountTool(bench.Visual, HandTool.Pliers, new Vector3(-0.01f, 1.358f, -0.276f), 0.15f);
        MountTool(bench.Visual, HandTool.Screwdriver, new Vector3(0.42f, 1.362f, -0.281f), -0.15f);

        bench.Visual.AddChild(new SpotLight3D
        {
            Name = "Workbench task light", Position = new Vector3(0.21f, 1.563f, -0.183f),
            Rotation = new Vector3(-1.96f, 0.19f, 0), SpotRange = 2.1f, SpotAngle = 56,
            SpotAttenuation = 0.77f, LightColor = new Color("#ffe4c1"), LightEnergy = 2.35f,
            LightVolumetricFogEnergy = 0.07f
        });
    }

    private static TransformedShape ToolCollider(Vector3 size, Vector3 center) =>
        new(new BoxShape(Physics(size)), Physics(center));

    private void AddHandTool(Scenery bench, float yaw, HandTool tool, string name, Vector3 onSurface,
        float angle, float mass, params RigidBodyShape[] shapes)
    {
        Vector3 local = onSurface + Vector3.Up * (0.963f + 0.131f * 0.5f);
        Vector3 position = View(bench.Body.Position) + new Basis(Vector3.Up, yaw) * local;
        LooseProp prop = AddLooseProp(name, position, steel, mass, shapes, yaw + angle, friction: 0.72f);
        if (!smoke)
            prop.Visual.AddChild(new MeshInstance3D { Name = "Hand tool", Mesh = HandToolMesh(tool) });
    }

    private void MountTool(Node3D owner, HandTool kind, Vector3 position, float tilt)
    {
        Basis hook = new Basis(Vector3.Back, Mathf.Pi * 0.5f + tilt) * new Basis(Vector3.Right, Mathf.Pi * 0.5f);
        owner.AddChild(new MeshInstance3D
        {
            Name = "Hung " + kind, Mesh = HandToolMesh(kind),
            Transform = new Transform3D(hook, position)
        });
    }

    private ArrayMesh HandToolMesh(HandTool tool)
    {
        if (toolMeshes.TryGetValue(tool, out ArrayMesh? cached)) return cached;
        toolChrome ??= Plain(new Color("#b6b9b6"), 0.76f, 0.29f);
        toolAmber ??= Plain(new Color("#c58736"), 0.07f, 0.52f);
        toolRed ??= Plain(new Color("#a94533"), 0.05f, 0.51f);
        toolBlue ??= Plain(new Color("#356484"), 0.09f, 0.49f);
        Material metal = toolChrome;
        var parts = new WarehouseMesh();
        switch (tool)
        {
            case HandTool.Hammer:
                parts.Tube(new(-0.157f, 0, 0), new(0.111f, 0, 0), 0.013f, metal);
                parts.Tube(new(-0.16f, 0, 0), new(-0.037f, 0, 0), 0.020f, dockRubber);
                for (int rib = 0; rib < 4; rib++)
                {
                    Vector3 band = new(-0.145f + rib * 0.026f, 0, 0);
                    parts.Tube(band, band + Vector3.Right * 0.009f, 0.0208f, toolAmber);
                }
                parts.Tube(new(0.111f, 0, -0.047f), new(0.111f, 0, 0.066f), 0.027f, metal);
                parts.Tube(new(0.111f, 0, 0.047f), new(0.111f, 0, 0.069f), 0.029f, metal);
                parts.Tube(new(0.111f, 0, -0.062f), new(0.111f, 0, -0.035f), 0.021f, metal);
                break;
            case HandTool.Wrench:
                parts.Box(new(-0.018f, 0, 0), new(0.199f, 0.015f, 0.025f), metal);
                parts.Box(new(-0.026f, 0.008f, 0), new(0.137f, 0.004f, 0.014f), galvanized);
                parts.Box(new(0.101f, 0, 0), new(0.062f, 0.024f, 0.052f), metal);
                for (int jaw = -1; jaw <= 1; jaw += 2)
                    parts.Box(new(0.138f, 0, jaw * 0.025f), new(0.059f, 0.021f, 0.016f),
                        metal, new Vector3(0, -jaw * 0.28f, 0));
                break;
            case HandTool.Pliers:
                for (int jaw = -1; jaw <= 1; jaw += 2)
                {
                    parts.Box(new(0.070f, 0, jaw * 0.011f), new(0.109f, 0.026f, 0.020f), metal,
                        new Vector3(0, jaw * 0.16f, 0));
                    Vector3 lower = new(-0.139f, 0, jaw * 0.043f);
                    Vector3 hinge = new(-0.020f, 0, jaw * 0.014f);
                    parts.Tube(lower, hinge, 0.017f, toolRed);
                    parts.Tube(hinge, new Vector3(0.050f, 0, 0), 0.013f, metal);
                }
                parts.Tube(new(0.023f, -0.016f, 0), new(0.023f, 0.019f, 0), 0.026f, metal);
                parts.Tube(new(0.023f, 0.019f, 0), new(0.023f, 0.021f, 0), 0.013f, ironwork, hex: true);
                break;
            case HandTool.Screwdriver:
                parts.Tube(new(-0.047f, 0, 0), new(0.149f, 0, 0), 0.007f, metal);
                parts.Box(new(0.146f, 0, 0), new(0.034f, 0.005f, 0.013f), metal);
                parts.Tube(new(-0.156f, 0, 0), new(-0.029f, 0, 0), 0.020f, toolBlue, hex: true);
                for (int ring = 0; ring < 3; ring++)
                {
                    Vector3 at = new(-0.137f + ring * 0.034f, 0, 0);
                    parts.Tube(at, at + Vector3.Right * 0.021f, 0.0206f, dockRubber, hex: true);
                }
                break;
            case HandTool.Ratchet:
                parts.Tube(new(-0.155f, 0, 0), new(0.124f, 0, 0), 0.014f, metal);
                parts.Tube(new(-0.151f, 0, 0), new(-0.042f, 0, 0), 0.021f, dockRubber);
                parts.Tube(new(0.121f, -0.020f, 0), new(0.121f, 0.019f, 0), 0.034f, metal);
                parts.Box(new(0.121f, -0.021f, 0), new(0.019f, 0.014f, 0.019f), galvanized);
                parts.Tube(new(0.124f, 0.018f, 0), new(0.124f, 0.026f, 0), 0.013f, ironwork);
                parts.Box(new(0.11f, 0.026f, 0.002f), new(0.026f, 0.005f, 0.013f), ironwork);
                break;
            case HandTool.Socket:
                parts.Tube(new(0, -0.027f, 0), new(0, -0.020f, 0), 0.026f, ironwork);
                break;
        }

        ArrayMesh mesh = parts.Commit();
        if (tool == HandTool.Wrench || tool == HandTool.Socket)
        {
            bool socket = tool == HandTool.Socket;
            float outer = socket ? 0.028f : 0.036f, inner = socket ? 0.017f : 0.023f;
            float half = socket ? 0.027f : 0.012f;
            Vector3 offset = socket ? Vector3.Zero : new Vector3(-0.119f, 0, 0);
            Revolve(mesh, metal,
            [
                new(inner, -half), new(outer - 0.003f, -half), new(outer, -half + 0.003f),
                new(outer, half - 0.003f), new(outer - 0.003f, half), new(inner, half), new(inner, -half)
            ], offset: offset);
        }
        toolMeshes.Add(tool, mesh);
        return mesh;
    }
}
