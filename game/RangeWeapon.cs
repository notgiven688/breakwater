using Godot;

namespace FaultlineDemo;

internal sealed class RangeWeapon
{
    private readonly SubViewportContainer overlay;
    private readonly Node3D rig, pump, bolt, trigger, shell, supportSleeve;
    private readonly Vector3 pumpHome, boltHome, shellHome;
    private static readonly Vector3 SupportWrist = new(0.059f, -0.066f, -0.030f);
    private static readonly Vector3 SupportElbow = new(0.308f, -0.324f, 0.091f);
    private readonly MeshInstance3D flash;
    private readonly ShaderMaterial flashMaterial;
    private readonly OmniLight3D flashLight;
    private float ejectAt;
    private int ejections;

    internal RangeWeapon(Node owner)
    {
        var layer = new CanvasLayer { Layer = 2 };
        owner.AddChild(layer);
        overlay = new SubViewportContainer { Stretch = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        layer.AddChild(overlay);
        overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var viewport = new SubViewport
        {
            TransparentBg = true, OwnWorld3D = true, HandleInputLocally = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible,
            Msaa3D = Viewport.Msaa.Msaa2X
        };
        overlay.AddChild(viewport);
        var stage = new Node3D();
        viewport.AddChild(stage);
        stage.AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color("#bdd3e7"), AmbientLightEnergy = 0.38f,
                ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
                Sky = new Sky
                {
                    RadianceSize = Sky.RadianceSizeEnum.Size64,
                    SkyMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://shotgun_reflection.gdshader") }
                }
            }
        });
        stage.AddChild(new Camera3D { Current = true, Fov = 51, Near = 0.055f, Far = 6 });
        stage.AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-30, -48, 0), LightColor = new Color("#ffe3ae"), LightEnergy = 1.42f
        });
        stage.AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(7, 131, 0), LightColor = new Color("#6acfff"), LightEnergy = 1.32f
        });

        rig = new Node3D { Scale = Vector3.One * 1.05f };
        stage.AddChild(rig);
        var model = GD.Load<PackedScene>("res://assets/spas-12.glb").Instantiate<Node3D>();
        model.Rotation = new Vector3(0, Mathf.Pi, 0);
        rig.AddChild(model);
        Shader finishShader = GD.Load<Shader>("res://shotgun_finish.gdshader");
        var finishes = new Dictionary<(Texture2D Palette, bool Polymer), ShaderMaterial>();
        foreach (Node node in model.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mesh = (MeshInstance3D)node;
            if (mesh.GetActiveMaterial(0) is not StandardMaterial3D { AlbedoTexture: { } palette }) continue;
            bool polymer = mesh.Name.ToString() is "fore-end" or "Stock end";
            if (!finishes.TryGetValue((palette, polymer), out ShaderMaterial? finish))
            {
                finish = new ShaderMaterial { Shader = finishShader };
                finish.SetShaderParameter("palette", palette);
                finish.SetShaderParameter("polymer", polymer);
                finishes.Add((palette, polymer), finish);
            }
            mesh.MaterialOverride = finish;
        }
        pump = ModelPart("pump");
        bolt = ModelPart("bolt");
        trigger = ModelPart("trigger");
        shell = ModelPart("shell");
        pumpHome = pump.Position;
        boltHome = bolt.Position;
        shellHome = shell.Position;
        shell.Hide();

        Material fabric = Workwear("#424842", 0.10f, 0.94f);
        Material glove = Workwear("#293234", 0.76f, 0.83f);
        Material padding = Workwear("#404747", 0.49f, 0.75f);
        supportSleeve = Sleeve(model, fabric, padding);
        Node3D triggerSleeve = Sleeve(model, fabric, padding);
        SetSleeve(triggerSleeve, new Vector3(-0.048f, -0.114f, -0.018f), new Vector3(-0.178f, -0.27f, -0.21f));
        Glove(model, new(-0.043f, -0.091f, 0.020f), new(0.055f, 0.084f, 0.104f), -0.36f, glove);
        Limb(model, new(-0.025f, -0.055f, 0.047f), new(-0.013f, -0.022f, 0.079f), 0.010f, padding);

        Glove(pump, new(0.038f, -0.045f, 0.018f), new(0.061f, 0.052f, 0.107f), 0.17f, glove);
        Glove(pump, new(0.065f, -0.051f, 0.005f), new(0.018f, 0.031f, 0.051f), 0.19f, padding);
        for (int finger = 0; finger < 4; finger++)
        {
            float z = 0.052f - finger * 0.020f;
            float curl = finger == 3 ? 0.008f : 0;
            Vector3 knuckle = new(0.051f, -0.036f, z);
            Vector3 bend = new(0.045f, -0.018f - curl, z + 0.005f);
            Limb(pump, knuckle, bend, 0.010f, glove);
            Limb(pump, bend, new Vector3(0.027f, 0.002f - curl, z + 0.011f), 0.008f, glove);
        }
        Limb(pump, new Vector3(0.006f, -0.054f, 0.028f), new Vector3(-0.023f, -0.035f, 0.046f), 0.012f, glove);
        Limb(pump, new Vector3(-0.023f, -0.035f, 0.046f), new Vector3(-0.029f, -0.018f, 0.066f), 0.010f, glove);

        var muzzle = ModelPart("muzzle");
        flashMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://muzzle.gdshader") };
        flash = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = Vector2.One },
            MaterialOverride = flashMaterial,
            Position = new Vector3(0, 0, 0.045f)
        };
        muzzle.AddChild(flash);
        flashLight = new OmniLight3D
        {
            LightColor = new Color("#ffb461"), LightEnergy = 0, OmniRange = 2.1f, Position = new Vector3(0, 0, 0.05f)
        };
        muzzle.AddChild(flashLight);
        flash.Hide();

        Reset();

        Node3D ModelPart(string name) => (Node3D)model.FindChild(name, true, false)!;
    }

    internal void SetVisible(bool visible) => overlay.Visible = visible;

    internal void Reset()
    {
        ejectAt = float.NegativeInfinity;
        ejections = 0;
        shell.Hide();
        flash.Hide();
    }

    internal void Cycle(float now)
    {
        ejections++;
        ejectAt = now;
    }

    internal void Present(float now, float shotAge, float shellIn, bool loading, float gait, float stride, float focus,
        float throwProgress)
    {
        float recoil = shotAge is >= 0 and < 0.52f ? Mathf.Exp(-shotAge * 10.7f) * Mathf.Min(1, shotAge * 88 + 0.86f) : 0;
        float resettle = Mathf.SmoothStep(0.07f, 0.23f, shotAge) * (1 - Mathf.SmoothStep(0.24f, 0.43f, shotAge));
        float cycle = Mathf.SmoothStep(0.165f, 0.257f, shotAge) * (1 - Mathf.SmoothStep(0.304f, 0.46f, shotAge));
        float load = loading ? 0.86f + 0.14f * Mathf.Cos((1 - Mathf.Clamp(shellIn / 0.53f, 0, 1)) * Mathf.Tau) : 0;
        float lower = Mathf.SmoothStep(0, 0.32f, throwProgress) * (1 - Mathf.SmoothStep(0.40f, 1, throwProgress));
        rig.Position = new Vector3(0.279f + Mathf.Sin(gait) * 0.019f * stride - 0.044f * focus,
            -0.238f + Mathf.Cos(gait * 2) * 0.015f * stride - recoil * 0.042f - load * 0.11f - lower * 0.29f,
            -0.48f + recoil * 0.222f - resettle * 0.038f + load * 0.09f);
        rig.Rotation = new Vector3(0.085f + recoil * 0.29f - resettle * 0.042f - load * 0.28f,
            0.127f + recoil * 0.035f + load * 0.21f + lower * 0.18f,
            -0.03f - recoil * 0.065f - load * 0.31f + Mathf.Sin(gait) * stride * 0.019f - lower * 0.36f);
        pump.Position = pumpHome - Vector3.Back * (cycle * 0.139f);
        SetSleeve(supportSleeve, pump.Position + SupportWrist, SupportElbow + new Vector3(0.015f, 0.0f, -0.032f) * cycle);
        bolt.Position = boltHome - Vector3.Back * (cycle * 0.104f);
        trigger.Rotation = new Vector3(-recoil * 0.34f, 0, 0);

        const float flashTime = 0.094f;
        bool firing = shotAge is >= 0.0f and < flashTime && now > 0.12f;
        flash.Visible = firing;
        flashLight.LightEnergy = firing ? 5.7f * Mathf.Pow(1 - shotAge / flashTime, 1.25f) : 0;
        if (firing)
        {
            float phase = shotAge / flashTime;
            float bloom = Mathf.Lerp(0.44f, 0.63f, Mathf.SmoothStep(0, 0.45f, phase));
            flash.Scale = new Vector3(bloom, bloom, 1);
            flash.Rotation = new Vector3(0.02f, 0, (ejections % 5) * 0.73f + shotAge * 3);
            flashMaterial.SetShaderParameter("age", phase);
        }

        float shellAge = now - ejectAt;
        shell.Visible = shellAge is >= 0 and < 0.43f;
        if (shell.Visible)
        {
            shell.Position = shellHome + new Vector3(-0.67f * shellAge,
                0.58f * shellAge - 2.15f * shellAge * shellAge, -0.35f * shellAge);
            shell.Rotation = new Vector3(12 * shellAge, 5 * shellAge, -10 * shellAge);
        }
    }

    private static Node3D Sleeve(Node3D root, Material fabric, Material cuff)
    {
        var sleeve = new Node3D();
        root.AddChild(sleeve);
        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        float[] lengths = [0.0f, 0.075f, 0.16f, 0.22f, 0.34f, 0.48f, 0.70f, 0.86f, 1.05f];
        float[] radii = [0.028f, 0.034f, 0.037f, 0.035f, 0.047f, 0.050f, 0.060f, 0.061f, 0.065f];
        const int sides = 24;
        for (int ring = 0; ring < lengths.Length - 1; ring++)
        {
            for (int side = 0; side < sides; side++)
            {
                Point(ring, side);
                Point(ring + 1, side);
                Point(ring + 1, side + 1);
                Point(ring, side);
                Point(ring + 1, side + 1);
                Point(ring, side + 1);
            }
        }
        surface.Index();
        surface.GenerateNormals();
        sleeve.AddChild(new MeshInstance3D { Mesh = surface.Commit(), MaterialOverride = fabric });
        sleeve.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { Height = 0.16f, TopRadius = 0.0365f, BottomRadius = 0.030f, RadialSegments = 24 },
            Position = Vector3.Up * 0.071f, MaterialOverride = cuff
        });
        return sleeve;

        void Point(int ring, int side)
        {
            float u = side / (float)sides;
            float angle = u * Mathf.Tau;
            float t = lengths[ring];
            float folds = Mathf.Sin(angle * 3 + t * 13) * Mathf.Sin(t * 24) * 0.0032f;
            float r = radii[ring] + folds;
            surface.SetUV(new Vector2(u, t));
            surface.AddVertex(new Vector3(Mathf.Sin(angle) * r + t * t * 0.017f, t, Mathf.Cos(angle) * r * 0.92f));
        }
    }

    private static void SetSleeve(Node3D sleeve, Vector3 wrist, Vector3 elbow)
    {
        Vector3 axis = elbow - wrist;
        sleeve.Position = wrist;
        sleeve.Quaternion = new Quaternion(Vector3.Up, axis.Normalized());
        sleeve.Scale = new Vector3(1, axis.Length(), 1);
    }

    private static void Glove(Node3D root, Vector3 center, Vector3 size, float tilt, Material material)
    {
        root.AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 24, Rings = 12 },
            Position = center, Scale = size, Rotation = new Vector3(tilt, 0, -tilt * 0.55f), MaterialOverride = material
        });
    }

    private static void Limb(Node3D root, Vector3 from, Vector3 to, float radius, Material material)
    {
        Vector3 axis = to - from;
        var mesh = new MeshInstance3D
        {
            Mesh = new CapsuleMesh { Height = axis.Length() + radius * 1.7f, Radius = radius, RadialSegments = 20, Rings = 6 },
            MaterialOverride = material,
            Position = from.Lerp(to, 0.5f),
            Quaternion = new Quaternion(Vector3.Up, axis.Normalized())
        };
        root.AddChild(mesh);
    }

    private static ShaderMaterial Workwear(string color, float rubber, float roughness)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://workwear.gdshader") };
        material.SetShaderParameter("ink", new Color(color));
        material.SetShaderParameter("rubber", rubber);
        material.SetShaderParameter("roughness", roughness);
        return material;
    }

}
