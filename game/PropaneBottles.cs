using Godot;
using Jitter2.Collision.Shapes;
using Jitter2.LinearMath;

namespace FaultlineDemo;

public partial class Faultline
{
    private const float PropaneDuration = 14;
    private const float RocketDuration = 4.2f;
    private const float RocketBoost = 1.85f;
    private static readonly Vector3 BottleNozzle = new(0.061f, 0.457f, 0);
    private static readonly Vector3 BottleJet = new Vector3(0.67f, 0.74f, 0).Normalized();
    private ArrayMesh? propaneMesh;
    private Shader? propaneFire;
    private int propaneIgnitions;

    private sealed class BottleBurn
    {
        public float Remaining, NextPuff;
        public bool Ignited, Rocket;
        public Vector3 LaunchHeading;
        public float Duration => Rocket ? RocketDuration : PropaneDuration;
        public Vector3 Exhaust => Rocket ? Vector3.Up : BottleJet;
        public Node3D? Effect;
        public ShaderMaterial? Flame;
        public OmniLight3D? Light;
        public AudioStreamPlayer3D? Hiss;
        public string Label => Remaining > 0 ? Rocket ? "Propane bottle · Rocket" : "Propane bottle · Burning" :
            Ignited ? "Propane bottle · Spent" : "Propane bottle";
    }

    private void BuildPropaneBottles()
    {
        propaneIgnitions = 0;
        AddPropaneBottle(new Vector3(12.82f, 0, 31.7f), -1.75f);
        AddPropaneBottle(new Vector3(13.42f, 0, 31.89f), -2.2f);
        AddPropaneBottle(new Vector3(37.93f, 0, -0.6f), -0.9f);
        AddPropaneBottle(new Vector3(38.53f, 0, -0.80f), -1.45f);
        AddPropaneBottle(new Vector3(8.68f, 0, 3.02f), 0.32f);
    }

    private void AddPropaneBottle(Vector3 at, float yaw)
    {
        LooseProp bottle = AddLooseProp("Propane bottle", at + Vector3.Up * 0.442f, steel, 13,
        [
            new TransformedShape(new CapsuleShape(0.218f, 0.322f), new JVector(0, -0.044f, 0)),
            new TransformedShape(new CylinderShape(0.092f, 0.175f), new JVector(0, -0.389f, 0)),
            new TransformedShape(new CylinderShape(0.181f, 0.129f), new JVector(0, 0.403f, 0))
        ], yaw);
        bottle.Propane = new BottleBurn();
        if (smoke) return;

        propaneMesh ??= BuildPropaneMesh();
        bottle.Visual.AddChild(new MeshInstance3D { Name = "Welded tank and valve", Mesh = propaneMesh });
        bottle.Visual.AddChild(new Label3D
        {
            Name = "Bottle markings", Text = "PROPANE", Font = DepotTypography.Mono, FontSize = 32, OutlineSize = 0,
            Position = new Vector3(0, 0.035f, 0.218f), PixelSize = 0.00092f,
            Modulate = new Color("#f5debc"), Shaded = true
        });
    }

    private ArrayMesh BuildPropaneMesh()
    {
        var finish = (ShaderMaterial)PaintedSteel();
        finish.SetShaderParameter("paint_base", new Vector3(0.48f, 0.105f, 0.046f));
        finish.SetShaderParameter("enamel", 0.62f);
        Material edge = Plain(new Color("#7d4b3d"), 0.53f, 0.58f);
        Material brass = Plain(new Color("#b68d4f"), 0.65f, 0.33f);
        Material knob = Plain(new Color("#354048"), 0.39f, 0.60f);

        var hardware = new WarehouseMesh();
        hardware.Tube(new Vector3(0, 0.291f, 0), new Vector3(0, 0.451f, 0), 0.043f, brass, hex: true);
        hardware.Tube(new Vector3(0, 0.408f, 0), BottleNozzle, 0.023f, brass, hex: true);
        hardware.Tube(new Vector3(0, 0.449f, 0), new Vector3(0, 0.485f, 0), 0.049f, knob, hex: true);
        ArrayMesh mesh = hardware.Commit();

        Revolve(mesh, finish,
        [
            new(0.09f, -0.377f), new(0.141f, -0.366f), new(0.185f, -0.335f), new(0.211f, -0.295f),
            new(0.218f, -0.247f), new(0.218f, 0.147f), new(0.216f, 0.190f), new(0.200f, 0.232f),
            new(0.172f, 0.265f), new(0.129f, 0.292f), new(0.073f, 0.311f), new(0.029f, 0.312f)
        ]);
        Revolve(mesh, edge,
        [
            new(0.145f, -0.405f), new(0.146f, -0.431f), new(0.160f, -0.435f), new(0.173f, -0.427f),
            new(0.175f, -0.408f), new(0.163f, -0.346f), new(0.151f, -0.347f), new(0.145f, -0.405f)
        ]);
        Revolve(mesh, edge,
        [
            new(0.217f, -0.124f), new(0.222f, -0.120f), new(0.222f, -0.113f), new(0.217f, -0.109f)
        ]);
        for (int side = 0; side < 2; side++)
            Revolve(mesh, finish,
            [
                new(0.092f, 0.315f), new(0.118f, 0.340f), new(0.124f, 0.432f), new(0.129f, 0.486f),
                new(0.124f, 0.498f), new(0.112f, 0.494f), new(0.112f, 0.471f), new(0.108f, 0.367f),
                new(0.092f, 0.315f)
            ], side * Mathf.Pi + 0.61f, 1.73f);
        return mesh;
    }

    private static void Revolve(ArrayMesh mesh, Material material, Vector2[] profile, float start = 0, float arc = Mathf.Tau,
        Vector3 offset = default, int sides = 36)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(material);
        for (int ring = 0; ring < profile.Length; ring++)
        {
            Vector2 point = profile[ring];
            Vector2 slope = profile[Math.Min(profile.Length - 1, ring + 1)] - profile[Math.Max(0, ring - 1)];
            Vector2 normal = new Vector2(slope.Y, -slope.X).Normalized();
            for (int side = 0; side <= sides; side++)
            {
                float spin = start + arc * side / sides;
                var radial = new Vector3(Mathf.Cos(spin), 0, Mathf.Sin(spin));
                surface.SetNormal(radial * normal.X + Vector3.Up * normal.Y);
                surface.SetUV(new Vector2(spin / Mathf.Tau, (point.Y + 0.435f) / 0.94f));
                surface.AddVertex(offset + radial * point.X + Vector3.Up * point.Y);
            }
        }
        for (int ring = 0; ring < profile.Length - 1; ring++)
        for (int side = 0; side < sides; side++)
        {
            int a = ring * (sides + 1) + side, b = a + sides + 1;
            surface.AddIndex(a);
            surface.AddIndex(a + 1);
            surface.AddIndex(b);
            surface.AddIndex(a + 1);
            surface.AddIndex(b + 1);
            surface.AddIndex(b);
        }
        surface.GenerateTangents();
        surface.Commit(mesh);
    }

    private void IgnitePropane(LooseProp prop)
    {
        if (prop.Propane is not { Ignited: false } burn) return;
        burn.Ignited = true;
        burn.Rocket = ++propaneIgnitions % 5 == 0;
        burn.Remaining = burn.Duration;
        if (burn.Rocket)
        {
            Vector3 position = View(prop.Body.Position);
            Vector3 heading = View(prop.Body.Velocity) with { Y = 0 };
            if (heading.LengthSquared() < 0.20f) heading = (position - feet) with { Y = 0 };
            if (heading.LengthSquared() < 0.20f) heading = -cameraPose.Basis.Z with { Y = 0 };
            if (heading.LengthSquared() < 0.20f) heading = Vector3.Forward;
            heading = heading.Normalized();
            burn.LaunchHeading = (heading + Vector3.Up * 0.38f).Normalized();
            prop.Body.ApplyImpulse(Physics(heading * 3.7f + Vector3.Up * 6.9f) * prop.Body.Mass);
            shake = Mathf.Max(shake, 0.47f / (1 + feet.DistanceTo(position) * 0.11f));
            if (feet.DistanceSquaredTo(position) < 28 * 28) PostNotice("Propane rocket");
        }
        if (effects == null) return;

        propaneFire ??= GD.Load<Shader>("res://propane_fire.gdshader");
        var rig = new Node3D { Name = "Burning propane", Position = BottleNozzle };
        prop.Visual.AddChild(rig);
        burn.Effect = rig;
        var flame = new ShaderMaterial { Shader = propaneFire };
        flame.SetShaderParameter("turbulence", effects.Turbulence);
        flame.SetShaderParameter("seed", (float)(prop.Body.Position.X * 0.93 + prop.Body.Position.Z * 0.17));
        burn.Flame = flame;
        Vector3 exhaust = burn.Exhaust;
        var basis = new Basis(new Quaternion(Vector3.Up, exhaust));
        float flameLength = burn.Rocket ? 1.21f : 0.88f;
        float flameWidth = burn.Rocket ? 0.57f : 0.45f;
        rig.AddChild(new MeshInstance3D
        {
            Name = "Valve flame", Mesh = effects.FireVolumeMesh, MaterialOverride = flame,
            Transform = new Transform3D(basis.ScaledLocal(new Vector3(flameWidth, flameLength, flameWidth)),
                exhaust * flameLength),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        burn.Light = new OmniLight3D
        {
            Position = exhaust * 0.54f, LightColor = new Color("#ff9c53"), LightEnergy = 1.6f,
            OmniRange = 3.9f, OmniAttenuation = 1.32f, LightVolumetricFogEnergy = 0.18f
        };
        rig.AddChild(burn.Light);
        burn.Hiss = audio?.AttachPropaneHiss(rig);
    }

    private void AdvancePropane(float dt)
    {
        foreach (LooseProp prop in looseProps)
        {
            if (prop.Propane is not { Remaining: > 0 } burn) continue;
            burn.Remaining = Mathf.Max(0, burn.Remaining - dt);
            if (burn.Remaining <= 0)
            {
                burn.Hiss?.Stop();
                burn.Effect?.Hide();
                burn.Effect?.QueueFree();
                burn.Hiss = null;
                burn.Effect = null;
                burn.Flame = null;
                burn.Light = null;
                continue;
            }
            float age = burn.Duration - burn.Remaining;
            var rotation = new Basis(View(prop.Body.Orientation));
            Vector3 front = rotation * burn.Exhaust;
            float boost = burn.Rocket && age < RocketBoost ? ThrustBottle(prop, burn, front, age, dt) : 0;
            if (burn.Flame == null) continue;

            float envelope = Mathf.SmoothStep(0, 0.17f, age) * Mathf.SmoothStep(0.0f, 1.18f, burn.Remaining);
            if (burn.Rocket) envelope *= 0.48f + boost * 0.52f;
            float flicker = 0.87f + 0.11f * Mathf.Sin(age * 26.7f) + 0.08f * Mathf.Sin(age * 49.3f);
            burn.Flame.SetShaderParameter("age", age);
            burn.Flame.SetShaderParameter("feed", envelope);
            burn.Light!.LightEnergy = envelope * flicker * (2.25f + 1.9f * boost);
            if (burn.Hiss != null)
            {
                burn.Hiss.VolumeDb = Mathf.Lerp(-44, -13.4f, envelope) + 7.5f * boost;
                burn.Hiss.PitchScale = Mathf.Lerp(0.76f, 1.0f, simulationRate) * (1 - 0.16f * boost);
            }
            burn.NextPuff -= dt;
            if (burn.NextPuff > 0 || envelope < 0.25f) continue;
            burn.NextPuff = Mathf.Lerp(0.31f, 0.057f, boost);
            Vector3 source = View(prop.Body.Position) + rotation * BottleNozzle;
            effects?.PropaneSmoke(source + front * Mathf.Lerp(0.78f, 1.22f, boost), front, boost);
        }
    }

    private static float ThrustBottle(LooseProp prop, BottleBurn burn, Vector3 exhaust, float age, float dt)
    {
        var body = prop.Body;
        Vector3 forward = -exhaust;
        if (age < 0.39f)
        {
            // Turn the airborne bottle onto its departure heading, then let contacts steer it.
            Vector3 axis = forward.Cross(burn.LaunchHeading);
            float angle = forward.AngleTo(burn.LaunchHeading);
            if (axis.LengthSquared() < 1e-6f && angle > 1)
                axis = forward.Cross(Vector3.Right);
            Vector3 turn = axis.Normalized() * Mathf.Min(14, angle * 11);
            body.AngularVelocity = Physics(View(body.AngularVelocity).Lerp(turn, 1 - Mathf.Exp(-dt * 27)));
        }

        float boost = Mathf.SmoothStep(0.05f, 0.30f, age) * (1 - Mathf.SmoothStep(1.39f, RocketBoost, age));
        float speed = forward.Dot(View(body.Velocity));
        float gain = Mathf.Clamp((29 - speed) / 8, 0, 1);
        body.ApplyImpulse(Physics(forward * (boost * gain * 28 * dt)) * body.Mass);
        return boost;
    }
}
