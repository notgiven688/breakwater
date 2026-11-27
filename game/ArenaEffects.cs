using Godot;

namespace FaultlineDemo;

internal partial class ArenaEffects : Node3D
{
    private const int GrainLimit = 680;
    private const int WaveLimit = 26;
    private const int DustLimit = 96;
    private const int FireLimit = 8;
    private const int ScarLimit = 96;
    internal const int BlastSurfaceLimit = 3;
    private const float MuzzleFlashLife = 0.09f;
    private const float BlastFireLife = 0.54f;

    private struct Grain
    {
        internal Vector3 Position, Velocity;
        internal Color Color;
        internal float Radius, Time, Duration;
        internal bool Spark;
    }

    private sealed record Shockwave(MeshInstance3D Node, ShaderMaterial Material,
        Vector3 StartScale, Vector3 EndScale, float Duration)
    {
        internal float Time;
    }

    private record struct Dust(Vector3 Origin, Vector3 Drift, Color Tint, float Radius, float Lifetime, float Seed, float Soot)
    {
        public float Age, Distance;
        public Vector3 Travel;
        public BlastSurface[]? Surfaces;
        public readonly Vector3 Center => Origin + Drift * (Age / (1 + Age * 0.42f)) + Travel;
    }

    private sealed class ExplosionLight(OmniLight3D node)
    {
        public readonly OmniLight3D Node = node;
        public float Age;
    }

    private sealed record BlastFire(MeshInstance3D Node, ShaderMaterial Material, Vector3 Origin, BlastSurface[] Surfaces)
    {
        internal float Time;
        internal int SurfaceMask = -1;
    }

    private readonly List<Grain> grains = [];
    private readonly List<Shockwave> waves = [];
    private readonly List<Dust> clouds = [];
    private readonly List<ExplosionLight> explosionLights = [];
    private readonly List<BlastFire> fire = [];
    private readonly Queue<MeshInstance3D> scars = new();
    private readonly OmniLight3D muzzle = new()
    {
        LightColor = new Color("#ffb77d"), OmniRange = 10.8f, OmniAttenuation = 1.38f,
        LightEnergy = 0, LightVolumetricFogEnergy = 0
    };
    private readonly RandomNumberGenerator random = new() { Seed = 9381 };
    private MultiMesh motes = null!, dust = null!;
    private Mesh waveDisc = null!, volumeBox = null!;
    private Shader waveShader = null!, fireShader = null!, scarShader = null!;
    private NoiseTexture3D turbulence = null!;
    internal NoiseTexture3D Turbulence => turbulence;
    internal Mesh FireVolumeMesh => volumeBox;
    private float muzzleTime;
    internal MotionTrails Motion { get; } = new();

    public override void _Ready()
    {
        motes = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = new PrismMesh
            {
                Size = Vector3.One,
                Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://impact_grain.gdshader") }
            },
            InstanceCount = GrainLimit,
            VisibleInstanceCount = 0,
            CustomAabb = new Aabb(new Vector3(-100, -65, -100), new Vector3(200, 165, 200))
        };
        AddChild(new MultiMeshInstance3D
        {
            Multimesh = motes, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        dust = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true, UseCustomData = true, Mesh = new BoxMesh { Size = Vector3.One * 2 },
            InstanceCount = DustLimit, VisibleInstanceCount = 0,
            CustomAabb = new Aabb(new Vector3(-80, -35, -80), new Vector3(160, 100, 160))
        };
        var smokeMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://fracture_dust.gdshader") };
        turbulence = new NoiseTexture3D
        {
            Width = 64, Height = 64, Depth = 64, Seamless = true, SeamlessBlendSkirt = 0.16f,
            Noise = new FastNoiseLite
            {
                Seed = 1745, NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth,
                Frequency = 0.093f, FractalOctaves = 3
            }
        };
        smokeMaterial.SetShaderParameter("turbulence", turbulence);
        AddChild(new MultiMeshInstance3D
        {
            Multimesh = dust, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = smokeMaterial
        });
        AddChild(muzzle);
        waveDisc = new PlaneMesh { Size = Vector2.One * 2 };
        waveShader = GD.Load<Shader>("res://blast_wave.gdshader");
        volumeBox = new BoxMesh { Size = Vector3.One * 2 };
        fireShader = GD.Load<Shader>("res://grenade_fire.gdshader");
        scarShader = GD.Load<Shader>("res://shot_scar.gdshader");
        AddChild(Motion);
    }

    internal void Burst(Vector3 at, Vector3 normal, Color color, float size, bool wave)
    {
        int amount = wave ? 62 : 15;
        float radius = Mathf.Clamp(size * 0.14f, 0.13f, 0.7f);
        for (int index = 0; index < amount && grains.Count < GrainLimit; index++)
        {
            Vector3 radial = Faultline.RandomDirection(random);
            float life = random.RandfRange(0.19f, wave ? 0.96f : 0.56f);
            var velocity = radial * random.RandfRange(2, 9) * Mathf.Min(size + 0.6f, 2.5f) +
                normal * random.RandfRange(1, 4);
            grains.Add(new Grain
            {
                Position = at + radial * radius, Velocity = velocity,
                Radius = random.RandfRange(0.009f, 0.030f) * Mathf.Clamp(size + 0.3f, 0.6f, 1.8f),
                Color = color.Lightened(random.RandfRange(0, 0.30f)), Time = life, Duration = life
            });
        }
        if (wave)
        {
            Vector3 end = new(size * 3.8f, 0.26f, size * 3.8f);
            ShowShockwave(at, Basis.Identity, color, new Vector3(0.24f, 0.35f, 0.24f), end, 0.51f);
            ShowShockwave(at + Vector3.Up * 0.12f, new Basis(Vector3.Right, Mathf.Pi * 0.5f), color,
                new Vector3(0.16f, 0.32f, 0.16f), end * 0.64f, 0.33f);
        }
    }

    internal void Muzzle(Vector3 at, Vector3 direction)
    {
        muzzle.Position = at;
        muzzleTime = MuzzleFlashLife;
        var smoke = new Color("#bbb2a2");
        Cloud(at + direction * 0.10f, direction * 3.9f + Vector3.Up * 0.32f, smoke, 0.46f, 0.73f, soot: 0.32f);
        Cloud(at + direction * 0.32f, direction * 1.75f + Vector3.Up * 0.60f, smoke, 0.77f, 1.06f, soot: 0.32f);
        Cloud(at - Vector3.Up * 0.07f, direction * 0.75f + Vector3.Up * 0.85f, smoke, 0.47f, 0.80f, soot: 0.32f);
    }

    internal void Detonation(Vector3 at, BlastSurface[] surfaces)
    {
        var hot = new Color(0.95f, 0.48f, 0.20f);
        Vector3 center = at + 0.18f * Vector3.Up;
        if (fire.Count == FireLimit)
        {
            fire[0].Node.Hide();
            fire[0].Node.QueueFree();
            fire.RemoveAt(0);
        }
        var flame = new ShaderMaterial { Shader = fireShader, RenderPriority = 2 };
        flame.SetShaderParameter("turbulence", turbulence);
        flame.SetShaderParameter("seed", random.Randf());
        var volume = new MeshInstance3D
        {
            Mesh = volumeBox, MaterialOverride = flame, Position = center, Scale = Vector3.One * 0.38f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(volume);
        var fireball = new BlastFire(volume, flame, center, surfaces);
        fire.Add(fireball);
        SetFireSurfaces(fireball);
        foreach (BlastSurface surface in surfaces)
        {
            float height = surface.Distance(center);
            if (surface.Normal.Y < 0.62f || height > 1.05f || !surface.ContainsProjection(center)) continue;
            var orientation = new Basis(new Quaternion(Vector3.Up, surface.Normal));
            ShowShockwave(center - (height - 0.028f) * surface.Normal, orientation, hot,
                new Vector3(0.44f, 1, 0.44f), new Vector3(5.6f, 1, 5.6f), 0.31f);
            break;
        }
        Burst(center, Vector3.Up, new Color("#f6a258"), 2.14f, false);
        Sparks(center);
        for (int index = 0; index < 10; index++)
        {
            float angle = index * (Mathf.Tau / 10) + random.RandfRange(-0.16f, 0.16f);
            Vector3 direction = new(Mathf.Cos(angle), random.RandfRange(0.18f, 0.67f), Mathf.Sin(angle));
            foreach (BlastSurface surface in surfaces)
            {
                float toward = direction.Dot(surface.Normal);
                float influence = 1 - Mathf.SmoothStep(0.20f, 1.45f, surface.Distance(center));
                if (toward < 0 && surface.ContainsProjection(center, 0.25f))
                    direction -= surface.Normal * (toward * influence * 1.24f);
            }
            Cloud(center + direction * 0.36f, direction * random.RandfRange(1.65f, 3.5f),
                new Color("#908277").Darkened(random.RandfRange(0, 0.17f)),
                random.RandfRange(1.06f, 1.72f), random.RandfRange(1.52f, 2.65f), surfaces, soot: 0.18f);
        }
        for (int index = 0; index < 4; index++)
        {
            Vector3 lean = new(random.RandfRange(-0.65f, 0.65f), random.RandfRange(1.7f, 2.8f),
                random.RandfRange(-0.65f, 0.65f));
            Cloud(center + lean * 0.12f, lean, new Color("#686764"),
                random.RandfRange(1.25f, 1.85f), random.RandfRange(2.60f, 3.55f), surfaces, soot: 0.84f);
        }

        var light = new OmniLight3D
        {
            Position = center, LightColor = new Color("#ff9e60"), LightEnergy = 25, OmniRange = 13,
            OmniAttenuation = 1.15f, LightVolumetricFogEnergy = 0
        };
        AddChild(light);
        explosionLights.Add(new ExplosionLight(light));
    }

    private static void SetFireSurfaces(BlastFire blast)
    {
        int mask = 0;
        for (int index = 0; index < blast.Surfaces.Length; index++)
            if (blast.Surfaces[index].Present) mask |= 1 << index;
        if (mask == blast.SurfaceMask) return;
        blast.SurfaceMask = mask;
        var planes = new Vector4[BlastSurfaceLimit];
        var faces = new Vector4[BlastSurfaceLimit];
        var axes = new Vector4[BlastSurfaceLimit];
        int count = 0;
        for (int index = 0; index < blast.Surfaces.Length; index++)
        {
            if ((mask & (1 << index)) == 0) continue;
            BlastSurface surface = blast.Surfaces[index];
            Vector3 normal = surface.Normal, center = surface.Center, tangent = surface.Tangent;
            planes[count] = new Vector4(normal.X, normal.Y, normal.Z, normal.Dot(center));
            faces[count] = new Vector4(center.X, center.Y, center.Z, surface.HalfSize.Y);
            axes[count++] = new Vector4(tangent.X, tangent.Y, tangent.Z, surface.HalfSize.X);
        }
        blast.Material.SetShaderParameter("surface_count", count);
        if (count == 0) return;
        blast.Material.SetShaderParameter("surface_planes", planes);
        blast.Material.SetShaderParameter("surface_faces", faces);
        blast.Material.SetShaderParameter("surface_axes", axes);
    }

    internal void Scar(Node3D surface, Vector3 at, Vector3 normal, Color chips, float pressure)
    {
        float radius = Mathf.Lerp(0.12f, 0.24f, pressure);
        var material = new ShaderMaterial { Shader = scarShader, RenderPriority = -2 };
        material.SetShaderParameter("chips", chips);
        Transform3D projection = ScarProjection(at, normal, radius, radius * 0.35f);
        AddScar(surface, surface.GlobalTransform.AffineInverse() * projection, material, "Shot scar");
    }

    internal void Scorch(Node3D surface, Vector3 localPoint, Vector3 localNormal, float strength, bool loose)
    {
        float radius = Mathf.Lerp(0.38f, loose ? 0.70f : 1.55f, strength);
        var material = new ShaderMaterial { Shader = scarShader, RenderPriority = -3 };
        material.SetShaderParameter("scorch_strength", strength);
        material.SetShaderParameter("scorch_seed", random.Randf() * 71);
        Transform3D projection = ScarProjection(localPoint, localNormal, radius, loose ? 0.16f : 0.10f);
        AddScar(surface, projection, material, "Grenade scorch");
    }

    private Transform3D ScarProjection(Vector3 at, Vector3 normal, float radius, float depth)
    {
        Vector3 up = Mathf.Abs(normal.Y) > 0.94f ? Vector3.Right : Vector3.Up;
        Basis tangent = Basis.LookingAt(-normal, up).Rotated(normal, random.Randf() * Mathf.Tau);
        return new Transform3D(tangent.ScaledLocal(new Vector3(radius, radius, depth)), at);
    }

    private void AddScar(Node3D surface, Transform3D projection, Material material, string name)
    {
        if (scars.Count == ScarLimit && scars.Dequeue() is { } oldest && GodotObject.IsInstanceValid(oldest))
        {
            oldest.Hide();
            oldest.QueueFree();
        }
        var scar = new MeshInstance3D
        {
            Mesh = volumeBox, MaterialOverride = material, Name = name, Transform = projection,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        surface.AddChild(scar);
        scars.Enqueue(scar);
    }

    internal void ShotImpact(Vector3 at, Vector3 normal, Color color, float pressure, string material)
    {
        Burst(at, normal, color, Mathf.Lerp(0.44f, 1.32f, pressure), false);
        if (material == "Steel" && pressure > 0.30f) Sparks(at);
        if (material == "Glass") return;
        int plumes = pressure > 0.55f ? 4 : 2;
        for (int index = 0; index < plumes; index++)
        {
            Vector3 spread = Faultline.RandomDirection(random);
            Vector3 lateral = spread - normal * spread.Dot(normal);
            Cloud(at + normal * 0.15f + lateral * (0.10f + pressure * 0.38f),
                normal * 0.71f + lateral * (0.64f + pressure) + Vector3.Up * 0.55f,
                color, 0.46f + pressure * 0.68f, random.RandfRange(0.75f, 1.26f));
        }
    }

    internal void Fracture(Vector3 at, Vector3 kick, Color color, float size, bool original, string material)
    {
        Burst(at, kick.Normalized(), color, size * 0.8f, false);
        if (material == "Glass") return;
        int count = original ? 3 : 1;
        for (int index = 0; index < count; index++)
        {
            Vector3 spread = Faultline.RandomDirection(random);
            Vector3 drift = kick.LimitLength(9) * 0.08f + spread * 0.38f + Vector3.Up * 0.54f;
            Cloud(at + spread * size * 0.37f, drift, color,
                random.RandfRange(0.67f, 1.21f) * size, random.RandfRange(1.2f, 2.4f));
        }
    }

    internal void Sparks(Vector3 at)
    {
        for (int index = 0; index < 29 && grains.Count < GrainLimit; index++)
        {
            Vector3 spread = Faultline.RandomDirection(random);
            float life = random.RandfRange(0.25f, 0.74f);
            grains.Add(new Grain
            {
                Position = at + spread * 0.14f,
                Velocity = spread * random.RandfRange(2.7f, 8.3f) + Vector3.Down * 1.2f,
                Color = new Color("#ff9954").Lightened(random.RandfRange(0, 0.52f)),
                Radius = random.RandfRange(0.007f, 0.017f), Time = life, Duration = life, Spark = true
            });
        }
    }

    private void Cloud(Vector3 at, Vector3 drift, Color color, float size, float duration,
        BlastSurface[]? surfaces = null, float soot = 0)
    {
        if (clouds.Count < DustLimit)
            clouds.Add(new Dust(at, drift, color, size, duration, random.Randf(), soot) { Surfaces = surfaces });
    }

    internal void PropaneSmoke(Vector3 at, Vector3 direction, float boost) =>
        Cloud(at, direction * (0.85f + boost * 1.55f) + Vector3.Up * 1.05f,
            new Color("#55514d"), random.RandfRange(0.18f, 0.29f) + boost * 0.23f,
            random.RandfRange(0.82f, 1.44f) + boost * 0.49f, soot: 0.80f);

    private void ShowShockwave(Vector3 at, Basis orientation, Color color, Vector3 start, Vector3 end,
        float duration)
    {
        if (waves.Count >= WaveLimit) return;
        var material = new ShaderMaterial { Shader = waveShader };
        material.SetShaderParameter("tint", color);
        var node = new MeshInstance3D
        {
            Mesh = waveDisc, MaterialOverride = material, Transform = new Transform3D(orientation, at),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(node);
        node.Scale = start;
        waves.Add(new Shockwave(node, material, start, end, duration));
    }

    internal void Animate(float dt, Vector3 eye, Vector3 wind)
    {
        muzzleTime = Mathf.Max(0, muzzleTime - dt);
        muzzle.LightEnergy = 23 * Mathf.Pow(muzzleTime / MuzzleFlashLife, 1.8f);
        for (int index = explosionLights.Count - 1; index >= 0; index--)
        {
            ExplosionLight light = explosionLights[index];
            light.Age += dt;
            if (light.Age >= 0.19f)
            {
                light.Node.QueueFree();
                explosionLights.RemoveAt(index);
                continue;
            }
            light.Node.LightEnergy = 25 * Mathf.Pow(1 - light.Age / 0.19f, 2);
        }
        for (int index = grains.Count - 1; index >= 0; index--)
        {
            Grain grain = grains[index];
            grain.Time -= dt;
            if (grain.Time <= 0)
            {
                grains[index] = grains[^1];
                grains.RemoveAt(grains.Count - 1);
                continue;
            }
            grain.Position += grain.Velocity * dt;
            grain.Velocity += Vector3.Down * (12 * dt);
            grains[index] = grain;
        }
        motes.VisibleInstanceCount = grains.Count;
        for (int index = 0; index < grains.Count; index++)
        {
            Grain grain = grains[index];
            float fade = Mathf.Sqrt(grain.Time / grain.Duration);
            float scale = grain.Radius * fade;
            float speed = grain.Velocity.Length();
            Vector3 direction = speed > 0.01f ? grain.Velocity / speed : Vector3.Forward;
            Vector3 up = Mathf.Abs(direction.Y) > 0.94f ? Vector3.Right : Vector3.Up;
            float length = grain.Spark ? (0.034f + speed * 0.026f) * fade : scale * 2.25f;
            Basis basis = Basis.LookingAt(direction, up).ScaledLocal(new Vector3(scale, scale, length));
            motes.SetInstanceTransform(index, new Transform3D(basis, grain.Position));
            motes.SetInstanceColor(index, new Color(grain.Color, grain.Spark ? 1 : 0));
        }

        AnimateDust(dt, eye, wind);
        for (int index = fire.Count - 1; index >= 0; index--)
        {
            BlastFire blast = fire[index];
            blast.Time += dt;
            if (blast.Time >= BlastFireLife)
            {
                blast.Node.Hide();
                blast.Node.QueueFree();
                fire.RemoveAt(index);
                continue;
            }
            float age = blast.Time / BlastFireLife;
            float expansion = 1 - Mathf.Pow(1 - age, 3.2f);
            Vector3 scale = new(1.86f, 1.60f, 1.86f);
            Vector3 lift = Vector3.Up * (expansion * 0.38f + age * 0.73f);
            float contact = 0;
            foreach (BlastSurface surface in blast.Surfaces)
            {
                if (!surface.Present || !surface.ContainsProjection(blast.Origin, 0.35f)) continue;
                float influence = 1 - Mathf.SmoothStep(0.23f, 1.42f, surface.Distance(blast.Origin));
                Vector3 axis = surface.Normal.Abs();
                float pressure = influence * (1 - age * 0.70f);
                scale += (Vector3.One * 0.54f - axis * 0.91f) * pressure;
                lift += surface.Normal * (expansion * pressure * 0.22f);
                contact = Mathf.Max(contact, pressure);
            }
            blast.Node.Scale = scale * Mathf.Lerp(0.20f, 1, expansion);
            blast.Node.Position = blast.Origin + lift;
            SetFireSurfaces(blast);
            blast.Material.SetShaderParameter("surface_pressure", contact);
            blast.Material.SetShaderParameter("age", age);
        }

        for (int index = waves.Count - 1; index >= 0; index--)
        {
            Shockwave wave = waves[index];
            wave.Time += dt;
            if (wave.Time >= wave.Duration)
            {
                wave.Node.QueueFree();
                waves.RemoveAt(index);
                continue;
            }
            float age = wave.Time / wave.Duration;
            wave.Node.Scale = wave.StartScale.Lerp(wave.EndScale, 1 - (1 - age) * (1 - age));
            wave.Material.SetShaderParameter("progress", age);
        }
    }

    private void AnimateDust(float dt, Vector3 eye, Vector3 wind)
    {
        int cloudIndex = 0;
        while (cloudIndex < clouds.Count)
        {
            Dust plume = clouds[cloudIndex];
            Vector3 previous = plume.Center;
            plume.Age += dt;
            if (plume.Age >= plume.Lifetime)
            {
                clouds[cloudIndex] = clouds[^1];
                clouds.RemoveAt(clouds.Count - 1);
                continue;
            }
            float coupling = Mathf.SmoothStep(0, 0.48f, plume.Age) * (0.67f + 0.24f * plume.Seed);
            plume.Travel += DepotWeather.LocalWind(wind, plume.Center) * (dt * coupling);
            if (plume.Surfaces is { Length: > 0 } surfaces)
            {
                Vector3 halfSize = CloudHalfSize(plume);
                foreach (BlastSurface surface in surfaces)
                {
                    float radius = (surface.Normal * halfSize).Length() * 0.92f;
                    Vector3 center = plume.Center;
                    float distance = surface.Distance(center);
                    if (!surface.Present || distance >= radius || surface.Distance(previous) < -0.34f ||
                        !surface.ContainsProjection(center, radius * 0.14f)) continue;
                    plume.Travel += surface.Normal * (radius - distance);
                }
            }
            plume.Distance = eye.DistanceSquaredTo(plume.Center);
            clouds[cloudIndex++] = plume;
        }
        clouds.Sort(static (a, b) => b.Distance.CompareTo(a.Distance));
        for (int index = 0; index < clouds.Count; index++)
        {
            Dust plume = clouds[index];
            float age = plume.Age / plume.Lifetime;
            dust.SetInstanceTransform(index, new Transform3D(Basis.FromScale(CloudHalfSize(plume)), plume.Center));
            dust.SetInstanceColor(index, plume.Tint);
            dust.SetInstanceCustomData(index, new Color(age, plume.Seed, plume.Soot, 1));
        }
        dust.VisibleInstanceCount = clouds.Count;
    }

    private static Vector3 CloudHalfSize(Dust plume)
    {
        float age = plume.Age / plume.Lifetime;
        float radius = plume.Radius * (0.235f + 0.81f * Mathf.Sqrt(age));
        return new Vector3(1.06f, 0.92f + age * (0.16f + 0.44f * plume.Soot), 0.96f) * radius;
    }

    internal void ClearEffects()
    {
        grains.Clear();
        clouds.Clear();
        dust.VisibleInstanceCount = 0;
        Motion.Clear();
        muzzleTime = muzzle.LightEnergy = 0;
        foreach (Shockwave wave in waves)
        {
            wave.Node.Hide();
            wave.Node.QueueFree();
        }
        waves.Clear();
        foreach (ExplosionLight light in explosionLights)
        {
            light.Node.Hide();
            light.Node.QueueFree();
        }
        explosionLights.Clear();
        foreach (BlastFire blast in fire)
        {
            blast.Node.Hide();
            blast.Node.QueueFree();
        }
        fire.Clear();
        while (scars.TryDequeue(out MeshInstance3D? scar))
        {
            if (!GodotObject.IsInstanceValid(scar)) continue;
            scar.Hide();
            scar.QueueFree();
        }
        motes.VisibleInstanceCount = 0;
    }

}
