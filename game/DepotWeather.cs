using Godot;

namespace FaultlineDemo;

internal sealed partial class DepotWeather : Node3D
{
    private const int DropCount = 3210;
    private const int TransformStride = 12;
    private struct Drop
    {
        internal Vector3 Position;
        internal float Speed;
        internal float Length;
    }

    private readonly RandomNumberGenerator random = new() { Seed = 4472 };
    private readonly RandomNumberGenerator stormRandom = new() { Seed = 9281 };
    private readonly Drop[] drops = new Drop[DropCount];
    private readonly float[] rainTransforms = new float[DropCount * TransformStride];
    private MultiMesh rain = null!;
    private ShaderMaterial water = null!;
    private MeshInstance3D lightning = null!;
    private ShaderMaterial lightningMaterial = null!;
    private float weatherTime, stormTime, moonEnergy, strikeStrength;
    private float nextFlashAt = 12.5f, flashAt = float.NegativeInfinity, thunderAt = float.PositiveInfinity;
    private Vector3 windTravel;

    internal Vector3 Wind { get; private set; }
    internal required DirectionalLight3D Moon { get; init; }
    internal event Action<float>? ThunderArrived;

    public override void _Ready()
    {
        Name = "Harbor and rain";
        water = new ShaderMaterial { Shader = GD.Load<Shader>("res://harbor_water.gdshader") };
        water.SetShaderParameter("harbor", GD.Load<Texture2D>("res://assets/depot/harbor-matte.webp"));
        water.SetShaderParameter("waterline", Faultline.YardWaterline);
        AddChild(new MeshInstance3D
        {
            Position = new Vector3(0, -1.10f, 0),
            Mesh = new PlaneMesh { Size = new Vector2(1050, 1050), SubdivideWidth = 130, SubdivideDepth = 130 },
            MaterialOverride = water,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        rain = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new BoxMesh { Size = new Vector3(0.011f, 1, 0.011f) },
            InstanceCount = drops.Length,
            CustomAabb = new Aabb(new Vector3(-45, -1.4f, -51), new Vector3(102, 17, 102))
        };
        var rainInk = new ShaderMaterial { Shader = GD.Load<Shader>("res://dock_rain.gdshader") };
        AddChild(new MultiMeshInstance3D
        {
            Multimesh = rain, MaterialOverride = rainInk, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        for (int index = 0; index < drops.Length; index++)
        {
            drops[index].Position = NewDrop(index, random.RandfRange(-1, 13));
            drops[index].Speed = random.RandfRange(10, 16);
            drops[index].Length = random.RandfRange(0.23f, 0.64f);
        }
        AddAirborneDust();
        moonEnergy = Moon.LightEnergy;
        lightningMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://harbor_lightning.gdshader") };
        lightning = new MeshInstance3D
        {
            Name = "Harbor lightning", Mesh = new QuadMesh { Size = new Vector2(116, 115) },
            MaterialOverride = lightningMaterial, Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(lightning);
        Animate(0);
    }

    internal void Animate(float delta, float rate = 1)
    {
        AnimateStorm(delta);
        float step = delta * rate;
        weatherTime += step;
        float pulse = 0.5f + 0.5f * Mathf.Sin(weatherTime * 0.72f + 0.68f * Mathf.Sin(weatherTime * 0.23f + 0.4f));
        float gust = pulse * pulse * pulse * pulse;
        Wind = new Vector3(0.64f + 0.34f * Mathf.Sin(weatherTime * 0.46f) + gust * 1.28f, 0,
            1.12f + 0.24f * Mathf.Cos(weatherTime * 0.37f) + gust * 2.75f);
        windTravel += Wind * step;
        RenderingServer.GlobalShaderParameterSet("rain_time", weatherTime);
        RenderingServer.GlobalShaderParameterSet("wind_travel", windTravel);
        RenderingServer.GlobalShaderParameterSet("wind_velocity", Wind);
        water.SetShaderParameter("weather_time", weatherTime);
        Vector3 rainDirection = Vector3.Down + Wind * 0.064f;
        Vector3 up = -rainDirection.Normalized();
        Vector3 right = Vector3.Forward.Cross(up).Normalized();
        Vector3 back = right.Cross(up);
        for (int index = 0; index < drops.Length; index++)
        {
            ref Drop drop = ref drops[index];
            drop.Position += rainDirection * (step * drop.Speed);
            bool aboveApron = Faultline.OverDock(drop.Position.X, drop.Position.Z);
            if (drop.Position.Y < (aboveApron ? 0.03f : -1.05f)) drop.Position = NewDrop(index, 13);
            Vector3 vertical = up * drop.Length;
            int offset = index * TransformStride;
            rainTransforms[offset] = right.X;
            rainTransforms[offset + 1] = vertical.X;
            rainTransforms[offset + 2] = back.X;
            rainTransforms[offset + 3] = drop.Position.X;
            rainTransforms[offset + 4] = right.Y;
            rainTransforms[offset + 5] = vertical.Y;
            rainTransforms[offset + 6] = back.Y;
            rainTransforms[offset + 7] = drop.Position.Y;
            rainTransforms[offset + 8] = right.Z;
            rainTransforms[offset + 9] = vertical.Z;
            rainTransforms[offset + 10] = back.Z;
            rainTransforms[offset + 11] = drop.Position.Z;
        }
        RenderingServer.MultimeshSetBuffer(rain.GetRid(), rainTransforms.AsSpan());
    }

    private void AnimateStorm(float delta)
    {
        stormTime += delta;
        if (stormTime >= nextFlashAt)
        {
            flashAt = stormTime;
            nextFlashAt = stormTime + stormRandom.RandfRange(24, 43);
            thunderAt = stormTime + stormRandom.RandfRange(1.7f, 3.8f);
            strikeStrength = stormRandom.RandfRange(0.66f, 1);
            lightning.Position = new Vector3(stormRandom.RandfRange(-77, 99), stormRandom.RandfRange(59, 73), -235);
            lightningMaterial.SetShaderParameter("seed", stormRandom.RandfRange(0, 255));
            lightning.Show();
        }
        if (lightning.Visible)
        {
            float age = stormTime - flashAt;
            float brightness = strikeStrength * Mathf.Exp(-age * 12.4f) * (1 - Mathf.SmoothStep(0.29f, 0.46f, age));
            Moon.LightEnergy = moonEnergy + brightness * 0.78f;
            lightningMaterial.SetShaderParameter("brightness", brightness);
            if (age >= 0.46f) lightning.Hide();
        }
        if (stormTime >= thunderAt)
        {
            thunderAt = float.PositiveInfinity;
            ThunderArrived?.Invoke(stormRandom.RandfRange(0.91f, 1.07f));
        }
    }

    internal static Vector3 LocalWind(Vector3 wind, Vector3 at)
    {
        float hall = (1 - Mathf.SmoothStep(9.3f, 12.3f, Mathf.Abs(at.X))) *
            (1 - Mathf.SmoothStep(10.7f, 16.8f, Mathf.Abs(at.Z)));
        float shed = Mathf.SmoothStep(27.4f, 33.5f, at.X) * (1 - Mathf.SmoothStep(45.8f, 47.2f, at.X)) *
            Mathf.SmoothStep(-8.8f, -6.0f, at.Z) * (1 - Mathf.SmoothStep(10.0f, 12.8f, at.Z));
        return wind * (1 - 0.65f * hall - 0.59f * shed);
    }

    private void AddAirborneDust()
    {
        Shader shader = GD.Load<Shader>("res://airborne_dust.gdshader");
        var quad = new QuadMesh { Size = new Vector2(2, 2) };
        Field("Customs dust", new Vector3(0, 2.84f, 0), new Vector3(19.8f, 5.35f, 26), 850, 0.35f);
        Field("Berth dust", new Vector3(0, 1.86f, -12.65f), new Vector3(6.8f, 3.46f, 10.4f), 300, 0.72f);
        Field("Loading apron dust", new Vector3(0, 2.0f, 13.7f), new Vector3(16.4f, 3.75f, 9.3f), 280, 0.63f);
        Field("Maintenance dust", new Vector3(31.8f, 1.85f, 2.3f), new Vector3(8.4f, 3.43f, 18.2f), 300, 0.59f);
        Field("Berth floor drift", new Vector3(0, 0.26f, -12.0f), new Vector3(6.7f, 0.30f, 9.2f), 13, 0.70f, true);
        Field("Loading apron floor drift", new Vector3(0, 0.24f, 13.1f), new Vector3(12.2f, 0.28f, 7.4f), 17, 0.63f, true);
        Field("Maintenance floor drift", new Vector3(31.7f, 0.23f, 3.1f), new Vector3(7.2f, 0.28f, 14.7f), 16, 0.53f, true);

        void Field(string name, Vector3 center, Vector3 size, int count, float airSpeed, bool floor = false)
        {
            var material = new ShaderMaterial { Shader = shader, RenderPriority = -1 };
            material.SetShaderParameter("field_center", center);
            material.SetShaderParameter("field_size", size);
            material.SetShaderParameter("air_speed", airSpeed);
            material.SetShaderParameter("floor_drift", floor);
            var particles = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseCustomData = true, Mesh = quad, InstanceCount = count,
                CustomAabb = new Aabb(-size * 0.5f, size).Grow(floor ? 2.2f : 0.2f)
            };
            for (int index = 0; index < count; index++)
            {
                Vector3 seedPosition = new(random.Randf() - 0.5f, random.Randf() - 0.5f, random.Randf() - 0.5f);
                particles.SetInstanceTransform(index, new Transform3D(Basis.Identity, seedPosition * size));
                particles.SetInstanceCustomData(index, new Color(random.Randf(), random.Randf(), random.Randf(), random.Randf()));
            }
            AddChild(new MultiMeshInstance3D
            {
                Name = name, Position = center, Multimesh = particles, MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 48
            });
        }
    }

    internal static Material FixtureHaze(Color tint)
    {
        var haze = new ShaderMaterial { Shader = GD.Load<Shader>("res://fixture_haze.gdshader") };
        haze.SetShaderParameter("tint", tint);
        return haze;
    }

    private Vector3 NewDrop(int index, float y)
    {
        if (index < 865)
            return new Vector3(random.RandfRange(-17, 17), y, random.RandfRange(-49, -15));
        if (index < 1620)
            return new Vector3(random.RandfRange(Faultline.YardWest, -13), y, random.RandfRange(-33, Faultline.YardFront));
        if (index < 2570)
        {
            float x = random.RandfRange(13, Faultline.YardEast);
            float z = random.RandfRange(-33, Faultline.YardFront);
            if (Faultline.UnderServiceRoof(x, z)) z = z < 2.1f ? -9.2f : 13.55f;
            return new Vector3(x, y, z);
        }
        return new Vector3(random.RandfRange(-17, 17), y, random.RandfRange(16.1f, Faultline.YardFront));
    }

}
