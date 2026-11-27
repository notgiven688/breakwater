using Godot;
using Jitter2.Collision;
using Jitter2.Collision.Shapes;
using Jitter2.Dynamics;
using Jitter2.LinearMath;

namespace FaultlineDemo;

public partial class Faultline
{
    private const int GrenadeCapacity = 999;
    private const float GrenadeRadius = 0.115f;
    private const float GrenadeFuse = 1.46f;
    private const float GrenadeThrowRecovery = 0.20f;
    private const float BlastRadius = 5.4f;
    private const float FuseWarning = 0.34f;

    private sealed class Grenade(RigidBody body, Node3D visual, MeshInstance3D? signal)
    {
        public readonly RigidBody Body = body;
        public readonly Node3D Visual = visual;
        public readonly MeshInstance3D? Signal = signal;
        public float Fuse = GrenadeFuse;
        public float BouncedAt = float.NegativeInfinity;
        public bool Warned;
        public Vector3 ApproachVelocity;
    }

    private readonly record struct GrenadeHit(Piece Target, float Distance, Vector3 Point, Vector3 Normal);
    private readonly List<Grenade> grenades = [];
    private int grenadeCount;
    private float grenadeThrownAt, heavyShotAt;
    private float grenadeBlockedUntil;
    private Material grenadeFinish = null!, grenadeSignal = null!;

    private void LoadGrenadeMaterials()
    {
        grenadeFinish = Plain(new Color("#98633c"), 0.45f, 0.44f);
        grenadeSignal = Paint("#ff6b32", 5.5f);
    }

    private void ResetGrenades()
    {
        grenades.Clear();
        grenadeCount = GrenadeCapacity;
        grenadeThrownAt = heavyShotAt = float.NegativeInfinity;
        grenadeBlockedUntil = 0;
    }

    private void ThrowGrenade()
    {
        if (cinematic || driving != null || clock - grenadeThrownAt < GrenadeThrowRecovery) return;
        if (grenadeCount == 0)
        {
            audio?.Empty();
            return;
        }

        Basis aim = cameraPose.Basis;
        Vector3 forward = -aim.Z;
        Vector3 offset = forward * 0.58f + aim.X * 0.28f - aim.Y * 0.12f;
        float reach = offset.Length();
        JVector heading = Physics(offset / reach);
        Vector3 origin = cameraPose.Origin;
        if (world.DynamicTree.SweepCastSphere(GrenadeRadius, Physics(origin), heading, reach, IsThrowObstacle,
                null, out _, out _, out _, out _, out float distance))
        {
            if (distance < 0.035f)
            {
                if (clock >= grenadeBlockedUntil)
                {
                    grenadeBlockedUntil = clock + 0.6f;
                    PostNotice("Step back to throw", 1.0f);
                }
                return;
            }
            offset *= Mathf.Max(0, distance - 0.035f) / reach;
        }

        var body = world.CreateRigidBody();
        body.Position = Physics(origin + offset);
        body.Orientation = Physics(aim.GetRotationQuaternion());
        body.AddShape(new SphereShape(GrenadeRadius));
        body.SetMassInertia(0.46f);
        body.Friction = 0.55f;
        body.Restitution = 0.57f;
        body.Damping = (0.008f, 0.038f);
        body.EnableCcd = true;
        body.Velocity = Physics(forward * 10.8f + Vector3.Up * 2.45f + walkVelocity * 0.42f);
        body.AngularVelocity = Physics(aim.X * 9 + aim.Z * 4);

        Node3D visual = BuildGrenade(out MeshInstance3D? signal);
        var grenade = new Grenade(body, visual, signal);
        body.Tag = grenade;
        body.BeginCollide += contact => GrenadeBounce(grenade, contact);
        grenades.Add(grenade);
        grenadeCount--;
        grenadeThrownAt = clock;
        heavyShotAt = float.NegativeInfinity;
        StopReload();
        audio?.GrenadeThrow();
    }

    private static bool IsThrowObstacle(IDynamicTreeProxy proxy) =>
        proxy is RigidBodyShape { RigidBody.Tag: not (Grenade or ClothInteractor) };

    private Node3D BuildGrenade(out MeshInstance3D? signal)
    {
        var visual = new Node3D { Name = "Grenade" };
        construction.AddChild(visual);
        signal = null;
        if (smoke) return visual;

        AddRing(0, 0.086f, 0.166f, grenadeFinish, 12);
        AddRing(-0.066f, 0.092f, 0.029f, steel.Skin);
        AddRing(0.065f, 0.091f, 0.028f, steel.Skin);
        AddRing(0.086f, 0.056f, 0.025f, steel.Cut);
        signal = AddRing(0.035f, 0.090f, 0.014f, grenadeSignal);
        return visual;

        MeshInstance3D AddRing(float y, float radius, float height, Material material, int sides = 20)
        {
            var instance = new MeshInstance3D
            {
                Position = Vector3.Up * y,
                Mesh = new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = height, RadialSegments = sides },
                MaterialOverride = material
            };
            visual.AddChild(instance);
            return instance;
        }
    }

    private void PresentGrenades()
    {
        foreach (Grenade grenade in grenades)
        {
            grenade.Visual.Transform = new Transform3D(new Basis(View(grenade.Body.Orientation)), View(grenade.Body.Position));
            effects?.Motion.Track(grenade.Body, 5.5f, grenade: true);
            if (grenade.Signal != null)
                grenade.Signal.Visible = grenade.Fuse <= FuseWarning || Mathf.PosMod(grenade.Fuse, 0.31f) > 0.105f;
        }
    }

    private void GrenadeBounce(Grenade grenade, Arbiter contact)
    {
        if (audio == null || clock - grenade.BouncedAt < 0.10f) return;
        ref readonly ContactData manifold = ref contact.Handle.Data;
        bool first = contact.Body1 == grenade.Body;
        RigidBody obstacle = first ? contact.Body2 : contact.Body1;
        Vector3 velocity = grenade.ApproachVelocity - View(obstacle.Velocity);
        float closing = velocity.Dot(View(manifold.Normal)) * (first ? 1 : -1);
        if (closing < 1.1f) return;
        grenade.BouncedAt = clock;
        audio.GrenadeBounce(View(grenade.Body.Position), closing, simulationRate);
    }

    private void AdvanceGrenades(float step)
    {
        for (int index = grenades.Count - 1; index >= 0; index--)
        {
            Grenade grenade = grenades[index];
            grenade.Fuse -= step;
            Vector3 position = View(grenade.Body.Position);
            if (!grenade.Warned && grenade.Fuse <= FuseWarning && position.Y > -2)
            {
                grenade.Warned = true;
                audio?.GrenadeWarning(position, simulationRate);
            }
            if (grenade.Fuse > 0 && position.Y > -12) continue;
            world.Remove(grenade.Body);
            grenade.Visual.Hide();
            grenade.Visual.QueueFree();
            grenades.RemoveAt(index);
            if (position.Y > -2) DetonateGrenade(position);
        }
    }

    private void DetonateGrenade(Vector3 position)
    {
        Vector3 origin = position + Vector3.Up * 0.065f;
        TriggerAutomaticFocus(0.65f);
        PresentGrenadeBlast(position);
        audio?.GrenadeBlast(position, simulationRate);
        float eyeDistance = origin.DistanceTo(feet + Vector3.Up * EyeHeight);
        shake = Mathf.Max(shake, 1.24f * (1 - Mathf.SmoothStep(2.5f, 25, eyeDistance)));

        var targets = new List<GrenadeHit>();
        foreach (Piece piece in pieces)
        {
            if (piece.Removed || clock < piece.ArmedAt) continue;
            RigidBodyShape collider = piece.Body.Shapes[0];
            JBoundingBox bounds = collider.WorldBoundingBox;
            Vector3 near = origin.Clamp(View(bounds.Min), View(bounds.Max));
            if (origin.DistanceSquaredTo(near) >= BlastRadius * BlastRadius) continue;

            if (TryBlastPoint(origin, near, collider, out Vector3 point, out float distance, out Vector3 normal) ||
                TryBlastPoint(origin, View(piece.Body.Position), collider, out point, out distance, out normal))
                targets.Add(new GrenadeHit(piece, distance, point, normal));
        }

        foreach (GrenadeHit hit in targets.OrderBy(hit => hit.Distance).Take(28))
        {
            if (hit.Target.Stock != glass)
                ScorchBlastSurface(hit.Target.Visual, hit.Target.Body, hit.Point, hit.Normal, hit.Distance);
            float strength = 1 - hit.Distance / BlastRadius;
            float energy = 58 * strength;
            if (hit.Target.Anchored && energy < hit.Target.Stock.Toughness) continue;
            Enqueue(hit.Target, hit.Point, BlastKick(origin, hit.Point, strength), energy, hit.Distance * 0.012f);
        }

        foreach (Guard guard in guards)
        {
            if (guard is { IsBoss: true, Alive: true })
            {
                BlastBoss(guard, origin);
            }
            else if (guard.Alive)
            {
                Vector3 point = guard.Feet + Vector3.Up * 1.02f;
                float strength = BlastStrength(origin, point);
                if (strength > 0.12f) DropSentry(new GuardPart(guard, -1), point, BlastKick(origin, point, strength), strength);
            }
            else if (guard.Remains is { } bodies)
            {
                foreach (RigidBody body in bodies)
                    if (body.IsValid) PushBlastBody(body, 0.77f);
            }
        }
        foreach (Truck truck in trucks) PushBlastBody(truck.Body, 0.14f);
        foreach (LooseProp prop in looseProps) PushBlastProp(prop, origin);
        foreach (HangingChain chain in hangingChains)
        foreach (RigidBody link in chain.Links)
            PushBlastBody(link, 0.46f);
        BlastCurtain(origin);
        BlastCargoNet(origin);

        if (!cinematic && driving == null && BlastStrength(origin, feet + Vector3.Up * 0.94f) > 0.08f)
            lensRoll = 0.09f;

        void PushBlastBody(RigidBody body, float weight)
        {
            Vector3 at = View(body.Position);
            // The body can shield other targets, but it cannot shield itself.
            float strength = BlastStrength(origin, at, body);
            if (strength > 0) body.ApplyImpulse(Physics(BlastKick(origin, at, strength) * ((float)body.Mass * weight)));
        }
    }

    private void PushBlastProp(LooseProp prop, Vector3 origin)
    {
        RigidBody body = prop.Body;
        Vector3 contact = default, normal = default;
        float nearest = BlastRadius;
        foreach (RigidBodyShape collider in body.Shapes)
        {
            collider.CalculateBoundingBox(body.Orientation, body.Position, out JBoundingBox bounds);
            Vector3 min = View(bounds.Min), max = View(bounds.Max);
            if (origin.DistanceSquaredTo(origin.Clamp(min, max)) >= nearest * nearest) continue;

            Vector3 center = (min + max) * 0.5f;
            float inset = (max.Y - min.Y) * 0.15f;
            // Aim near the height of the blast so a ground burst catches an upright drum low.
            Vector3 sample = center with { Y = Mathf.Clamp(origin.Y, min.Y + inset, max.Y - inset) };
            if (!TryBlastPoint(origin, sample, collider, out Vector3 surface, out float distance, out Vector3 surfaceNormal) &&
                !TryBlastPoint(origin, center, collider, out surface, out distance, out surfaceNormal)) continue;
            if (distance >= nearest) continue;
            nearest = distance;
            contact = surface;
            normal = surfaceNormal;
        }

        if (nearest >= BlastRadius) return;
        ScorchBlastSurface(prop.Visual, body, contact, normal, nearest, loose: true);
        float strength = 1 - nearest / BlastRadius;
        float massFactor = Mathf.Min(0.85f * (float)body.Mass, 9);
        body.ApplyImpulse(Physics(BlastKick(origin, contact, strength) * massFactor), Physics(contact));
        if (strength >= 0.33f) IgnitePropane(prop);
    }

    private void ScorchBlastSurface(Node3D receiver, RigidBody body, Vector3 point, Vector3 normal, float distance,
        bool loose = false)
    {
        if (effects == null || distance >= BlastSurfaceReach || normal.IsZeroApprox()) return;
        float strength = 1 - Mathf.SmoothStep(0.27f, BlastSurfaceReach, distance);
        if (strength < 0.06f) return;
        // Blast contacts use current physics poses. The model may still have last frame's transform.
        Basis worldToLocal = new Basis(View(body.Orientation)).Transposed();
        effects.Scorch(receiver, worldToLocal * (point - View(body.Position)), worldToLocal * normal, strength, loose);
    }

    private bool TryBlastPoint(Vector3 origin, Vector3 sample, RigidBodyShape collider, out Vector3 surface,
        out float distance, out Vector3 normal)
    {
        surface = default;
        distance = 0;
        normal = default;
        Vector3 direction = (sample - origin).Normalized();
        if (direction.IsZeroApprox() || !collider.RayCast(Physics(origin), Physics(direction), out JVector hitNormal, out distance) ||
            distance >= BlastRadius) return false;
        surface = origin + direction * distance;
        normal = View(hitNormal);
        return !BlastBlocked(origin, surface, collider.RigidBody);
    }

    private float BlastStrength(Vector3 origin, Vector3 point, RigidBody? target = null)
    {
        float distance = origin.DistanceTo(point);
        return distance >= BlastRadius || BlastBlocked(origin, point, target) ? 0 : 1 - distance / BlastRadius;
    }

    private bool BlastBlocked(Vector3 from, Vector3 to, RigidBody? target)
    {
        Vector3 ray = to - from;
        float distance = ray.Length();
        return distance > 0.055f && world.DynamicTree.RayCast(Physics(from), Physics(ray / distance), distance - 0.035f,
            proxy => proxy is RigidBodyShape shape && shape.RigidBody != target &&
                (shape.RigidBody.Tag is Scenery or LooseProp or Truck ||
                 shape.RigidBody.Tag is Piece { Anchored: true, Removed: false } piece && piece.Stock != glass),
            null, out _, out _, out _);
    }

    private static Vector3 BlastKick(Vector3 origin, Vector3 point, float strength) =>
        ((point - origin).Normalized() + Vector3.Up * 0.44f) * (2.7f + 10.6f * strength);
}
