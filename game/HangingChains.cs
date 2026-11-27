using Godot;
using Jitter2.Collision.Shapes;
using Jitter2.Dynamics;
using Jitter2.Dynamics.Constraints;
using Jitter2.LinearMath;

namespace FaultlineDemo;

public partial class Faultline
{
    private const float ChainPitch = 0.227f;
    private const float LinkBend = 0.069f;
    private const float LinkStraight = 0.068f;
    private const float LinkWire = 0.021f;

    private sealed class HangingChain(string name, int length)
    {
        public readonly string Name = name;
        public readonly RigidBody[] Links = new RigidBody[length];
        public readonly MeshInstance3D?[] Meshes = new MeshInstance3D?[length];
        public float NextRattle;
        public bool WasActive;
    }

    private sealed record ChainLink(HangingChain Chain, int Index)
    {
        public RigidBody Body => Chain.Links[Index];
    }

    private readonly List<HangingChain> hangingChains = [];
    private ArrayMesh? chainMesh;
    private Material? chainEndPaint;

    private void BuildHangingChain(string name, Node3D mount, RigidBody support, Vector3 anchor, int length, float yaw)
    {
        var chain = new HangingChain(name, length);
        hangingChains.Add(chain);
        Node3D? visual = null;
        if (!smoke)
        {
            visual = new Node3D { Name = name };
            construction.AddChild(visual);
            chainMesh ??= BuildChainMesh(Plain(new Color("#aab0b0"), 0.81f, 0.30f));
            chainEndPaint ??= Plain(new Color("#b28234"), 0.38f, 0.42f);
            Vector3 eye = mount.ToLocal(anchor);
            var bracket = new WarehouseMesh();
            bracket.Box(eye + Vector3.Up * 0.10f, new Vector3(0.31f, 0.085f, 0.27f), steel.Cut);
            bracket.Box(eye + Vector3.Up * 0.018f, new Vector3(0.13f, 0.13f, 0.09f), steel.Skin);
            for (int side = -1; side <= 1; side += 2)
                bracket.Tube(eye + new Vector3(side * 0.115f, 0.036f, 0),
                    eye + new Vector3(side * 0.115f, 0.066f, 0), 0.027f, steel.Cut, hex: true);
            bracket.Mount(mount, name + " bracket");
        }

        RigidBody previous = support;
        for (int index = 0; index < length; index++)
        {
            Vector3 pivot = anchor + Vector3.Down * (index * ChainPitch);
            var rotation = new Quaternion(Vector3.Up, yaw + (index % 2) * (Mathf.Pi * 0.5f));
            RigidBody body = world.CreateRigidBody();
            body.Position = Physics(pivot + Vector3.Down * (ChainPitch * 0.5f));
            body.Orientation = Physics(rotation);
            body.Tag = new ChainLink(chain, index);
            body.Friction = 0.49f;
            body.Restitution = 0.06f;
            body.Damping = (0.035f, 0.14f);

            // Keep the opening clear for raycasts and contacts. Capsules overlap at the corners.
            for (int side = -1; side <= 1; side += 2)
            {
                body.AddShape(new TransformedShape(new CapsuleShape(0.022f, 0.173f),
                    new JVector(side * LinkBend, 0, 0)), MassInertiaUpdateMode.Preserve);
                body.AddShape(new TransformedShape(new CapsuleShape(0.027f, 0.073f),
                    new JVector(0, side * 0.114f, 0), JMatrix.CreateRotationZ(Mathf.Pi * 0.5f)),
                    MassInertiaUpdateMode.Preserve);
            }
            body.SetMassInertia(1.35f);
            chain.Links[index] = body;
            BallSocket joint = world.CreateConstraint<BallSocket>(previous, body);
            joint.Initialize(Physics(pivot));
            // A little compliance keeps positional corrections stable along the loaded chain.
            joint.Softness = 0.00010f;
            // Neighboring collars overlap at the pivot, so the angular stops stand in for their contacts.
            if (index > 0)
            {
                ConeLimit swing = world.CreateConstraint<ConeLimit>(previous, body);
                swing.Initialize(JVector.UnitY, AngularLimit.FromDegree(0, 76));
                TwistAngle twist = world.CreateConstraint<TwistAngle>(previous, body);
                twist.Initialize(JVector.UnitY, JVector.UnitY, AngularLimit.FromDegree(-38, 38));
            }
            previous = body;

            if (visual != null)
            {
                var mesh = new MeshInstance3D
                {
                    Mesh = chainMesh,
                    MaterialOverride = index == length - 1 ? chainEndPaint : null,
                    Transform = new Transform3D(new Basis(rotation), View(body.Position))
                };
                chain.Meshes[index] = mesh;
                visual.AddChild(mesh);
            }
        }
    }

    private static ArrayMesh BuildChainMesh(Material metal)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(metal);
        const int semicircle = 12, tube = 10, stationCount = (semicircle + 1) * 2;
        for (int station = 0; station < stationCount; station++)
        {
            bool top = station <= semicircle;
            float angle = (top ? station : station - 1) * (Mathf.Pi / semicircle);
            var planar = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
            Vector3 center = planar * LinkBend + Vector3.Up * (top ? LinkStraight : -LinkStraight);
            for (int spoke = 0; spoke < tube; spoke++)
            {
                float roll = spoke * (Mathf.Tau / tube);
                Vector3 normal = planar * Mathf.Cos(roll) + Vector3.Back * Mathf.Sin(roll);
                surface.SetNormal(normal);
                surface.AddVertex(center + normal * LinkWire);
            }
        }
        for (int station = 0; station < stationCount; station++)
        for (int spoke = 0; spoke < tube; spoke++)
        {
            int ring = station * tube, nextRing = ((station + 1) % stationCount) * tube;
            int next = (spoke + 1) % tube;
            surface.AddIndex(ring + spoke);
            surface.AddIndex(ring + next);
            surface.AddIndex(nextRing + spoke);
            surface.AddIndex(ring + next);
            surface.AddIndex(nextRing + next);
            surface.AddIndex(nextRing + spoke);
        }
        return surface.Commit();
    }

    private static void HitChain(ChainLink hit, Vector3 point, Vector3 direction, float pressure, float share)
    {
        const int reach = 2;
        RigidBody[] links = hit.Chain.Links;
        int first = Math.Max(0, hit.Index - reach), last = Math.Min(links.Length - 1, hit.Index + reach);
        int totalWeight = 0;
        for (int index = first; index <= last; index++)
            totalWeight += reach + 1 - Math.Abs(index - hit.Index);

        // Share the kick along the chain to get a swing without yanking one joint out of line.
        JVector impulseUnit = Physics(direction * (Mathf.Lerp(5.5f, 39.0f, pressure) * share / totalWeight));
        for (int index = first; index <= last; index++)
        {
            JVector impulse = impulseUnit * (reach + 1 - Math.Abs(index - hit.Index));
            if (index == hit.Index) links[index].ApplyImpulse(impulse, Physics(point));
            else links[index].ApplyImpulse(impulse);
        }
    }

    private void PresentChains()
    {
        if (smoke) return;
        foreach (HangingChain chain in hangingChains)
        {
            // Connected links sleep and wake together. Present the final pose on the frame they settle.
            bool active = chain.Links[0].IsActive;
            if (!active && !chain.WasActive) continue;
            chain.WasActive = active;
            for (int index = 0; index < chain.Links.Length; index++)
            {
                RigidBody link = chain.Links[index];
                chain.Meshes[index]!.Transform = new Transform3D(new Basis(View(link.Orientation)), View(link.Position));
            }
        }
    }

    private void RattleChains()
    {
        if (audio == null) return;
        foreach (HangingChain chain in hangingChains)
        {
            if (clock < chain.NextRattle) continue;
            RigidBody? loudest = null;
            float strength = 1.3f;
            foreach (RigidBody link in chain.Links)
            {
                if (!link.IsActive || View(link.Position).DistanceSquaredTo(feet) > 19 * 19) continue;
                float motion = (float)(link.Velocity.Length() + link.AngularVelocity.Length() * 0.12f);
                if (motion <= strength) continue;
                strength = motion;
                loudest = link;
            }
            if (loudest == null) continue;
            audio.ChainRattle(View(loudest.Position), strength, simulationRate);
            chain.NextRattle = clock + Mathf.Lerp(0.23f, 0.11f, Mathf.Clamp(strength * 0.18f, 0, 1));
        }
    }
}
