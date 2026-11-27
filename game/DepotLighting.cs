using Godot;

namespace FaultlineDemo;

public partial class Faultline
{
    private static readonly Color MoonTint = new("#afc6e2");
    private static readonly Vector3 MoonDirection = new Vector3(-0.23f, -0.64f, 0.73f).Normalized();
    private BoxMesh? shaftMesh;

    private void AddRoofLighting(Piece roof)
    {
        if (smoke) return;
        YardDetail(roof.Visual, new Vector3(0, -0.124f, 0), new Vector3(5.27f, 0.07f, 0.095f), steel.Skin);
        for (int side = -1; side <= 1; side += 2)
            YardDetail(roof.Visual, new Vector3(side * 0.91f, -0.128f, 0),
                new Vector3(0.09f, 0.075f, 5.88f), steel.Skin);

        Node3D lighting = new() { Name = "Skylight" };
        roof.Visual.AddChild(lighting);
        roof.BuiltInLighting = lighting;
        Vector3 start = new(0.22f, -0.20f, -0.31f);
        AddLightShaft(lighting, start, start + MoonDirection * 10.2f,
            new Vector2(2.35f, 2.6f), MoonTint, 0.021f, panes: true);
    }

    private void AddBerthLighting(Piece lintel)
    {
        if (smoke) return;
        Node3D lighting = new() { Name = "Berth moonlight" };
        lintel.Visual.AddChild(lighting);
        lintel.BuiltInLighting = lighting;
        Vector3 start = new(0.24f, -1.70f, -0.23f);
        AddLightShaft(lighting, start, start + MoonDirection * 6.8f,
            new Vector2(3.18f, 1.52f), MoonTint, 0.015f);
    }

    private void AddLightShaft(Node3D parent, Vector3 start, Vector3 end, Vector2 halfSize,
        Color tint, float strength, bool panes = false)
    {
        Vector3 travel = end - start;
        Basis axis = Basis.LookingAt(travel.Normalized(), Vector3.Forward);
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://light_shaft.gdshader") };
        material.SetShaderParameter("tint", tint);
        material.SetShaderParameter("strength", strength);
        material.SetShaderParameter("pane_dividers", panes ? 1.0f : 0.0f);
        shaftMesh ??= new BoxMesh { Size = Vector3.One * 2 };
        var shaft = new MeshInstance3D
        {
            Name = "Light shaft", Mesh = shaftMesh, MaterialOverride = material,
            Transform = new Transform3D(axis.ScaledLocal(new Vector3(halfSize.X, halfSize.Y, travel.Length() * 0.5f)),
                (start + end) * 0.5f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 48
        };
        shaft.AddToGroup(ExcludeFromReflectionCapture);
        parent.AddChild(shaft);
    }
}
