using Godot;
using Jitter2.Collision;
using Jitter2.Collision.Shapes;
using Jitter2.Dynamics;
using Jitter2.LinearMath;
using JitterDemo;
using Bone = JitterDemo.Mannequin.Bone;

namespace FaultlineDemo;

public partial class Faultline
{
    private const float GuardWindup = 0.52f;
    private const float GuardAttackCooldown = 1.09f;
    private const float GuardRadius = 0.245f;
    private const float GuardHalf = 0.575f;
    private const float GuardEyeHeight = 1.50f;
    private const float GuardStepDistance = 0.68f;
    private static readonly Vector3 GuardProbe = new(0.82f, 0, 11.45f);

    private sealed class Guard(string label, Vector3[] route, bool boss)
    {
        public readonly string Label = label;
        public readonly Vector3[] Route = route;
        public readonly bool IsBoss = boss;
        public readonly float Scale = boss ? BossScale : 1;
        public float Health = boss ? BossMaxHealth : 1;
        public float TruckHitAvailable;
        public float WindupDuration => IsBoss ? 0.76f : GuardWindup;
        public readonly Transform3D[] Pose = new Transform3D[Mannequin.BoneCount];
        public readonly Vector3[] BoneVelocity = new Vector3[Mannequin.BoneCount];
        public readonly Vector3[] BoneSpin = new Vector3[Mannequin.BoneCount];
        public Vector3 Feet = route[0], Velocity;
        public Vector3 LastSeenPlayer;
        public float Pursuit;
        public float Yaw, Gait, GaitWeight, AlertPose, Windup, Cooldown, StrideSound = 0.26f;
        public int Waypoint = 1;
        public bool Chasing;
        public RigidBody? LiveBody;
        public RigidBody[]? Remains;
        public TransformedShape[]? LimbColliders;
        public Node3D? Visual;
        public Node3D[]? Bones;
        public MeshInstance3D? Eye, Badge;
        public bool Alive => LiveBody != null;

        public bool BlocksMovement(IDynamicTreeProxy proxy) => IsSentryTerrain(proxy) ||
            proxy is RigidBodyShape { RigidBody.Tag: LooseProp } ||
            proxy is RigidBodyShape { RigidBody.Tag: GuardPart other } && other.Owner != this && other.Owner.Alive;
    }

    private sealed record GuardPart(Guard Owner, int Index);

    private sealed class SentryFilter : IBroadPhaseFilter
    {
        private readonly HashSet<(ulong, ulong)> ignored = [];

        public bool Filter(IDynamicTreeProxy a, IDynamicTreeProxy b) =>
            a is not RigidBodyShape first || b is not RigidBodyShape second ||
            !ignored.Contains(Pair(first, second));

        public void Ignore(RigidBodyShape a, RigidBodyShape b) => ignored.Add(Pair(a, b));

        public void Reset() => ignored.Clear();

        private static (ulong, ulong) Pair(RigidBodyShape a, RigidBodyShape b) =>
            a.ShapeId < b.ShapeId ? (a.ShapeId, b.ShapeId) : (b.ShapeId, a.ShapeId);
    }

    private readonly List<Guard> guards = [];
    private readonly SentryFilter sentryFilter = new();
    private bool mannequinShowcase;
    private int standingGuards;
    private int mannequinStage;
    private Guard? smokeGuard;

    private void SpawnSentries()
    {
        guards.Clear();
        sentryFilter.Reset();
        standingGuards = mannequinStage = 0;
        smokeGuard = null;
        bossGuard = null;
        bossRetryAt = 0;
        if (showcase || rangeShowcase || yardShowcase || truckShowcase || grenadeShowcase || curtainShowcase) return;
        if (mannequinShowcase)
        {
            AddGuard(new(0.42f, 0, 10.67f), new(0.14f, 0, 14.8f));
            AddGuard(new(3.8f, 0, 11.42f), new(2.5f, 0, 14.76f));
            PlacePlayer(new Vector3(-0.55f, YardCheckpoint.Y, 16.1f), resetLook: false);
            TrackSentry(guards[0], 1);
            return;
        }

        // Keep the ragdoll test sentry outside the opening shot's spread at the glass.
        Vector3 probeStart = smoke ? GuardProbe + Vector3.Right * 1.45f : GuardProbe;
        smokeGuard = AddGuard(probeStart, new Vector3(2.08f, 0, 13.92f), new Vector3(3.0f, 0, 11.0f));
        AddGuard(new(-5.62f, 0, 26.55f), new(-2.2f, 0, 22.02f), new(-9.0f, 0, 21.44f));
        AddGuard(new(-33.95f, 0, 16.15f), new(-33.27f, 0, 6.72f), new(-34.02f, 0, -4.45f));
        // Keep the curtain test lane clear of a separate truck impact.
        if (!curtainSmoke)
            AddGuard(new(30.75f, 0, 6.9f), new(34.08f, 0, 11.78f), new(36.25f, 0, 2.65f));
        AddGuard(new(2.1f, 0, -13.51f), new(-1.3f, 0, -18.62f), new(2.04f, 0, -18.19f));
        AddGuard(new(21.95f, 0, 23.26f), new(20.85f, 0, 14.08f), new(19.45f, 0, 1.64f));
    }

    private Guard AddGuard(params Vector3[] route) => CreateSentry(false, route);

    private Guard CreateSentry(bool boss, Vector3[] route)
    {
        var guard = new Guard(boss ? BossName : $"Sentry {guards.Count + 1:00}", route, boss);
        Vector3 heading = route[1] - route[0];
        guard.Yaw = Mathf.Atan2(heading.X, heading.Z);
        var body = world.CreateRigidBody();
        body.MotionType = MotionType.Kinematic;
        guard.LiveBody = body;
        body.Tag = new GuardPart(guard, -1);
        if (boss)
        {
            guard.LimbColliders = new TransformedShape[Mannequin.BoneCount];
            for (int index = 0; index < guard.LimbColliders.Length; index++)
            {
                var limb = new TransformedShape(Mannequin.CreateSegmentShape((Bone)index, guard.Scale), JVector.Zero);
                guard.LimbColliders[index] = limb;
                body.AddShape(limb, MassInertiaUpdateMode.Preserve);
            }
        }
        else
        {
            body.AddShape(new TransformedShape(new CapsuleShape(0.205f, 1.07f), new JVector(0, 0.777f, 0)),
                MassInertiaUpdateMode.Preserve);
            body.AddShape(new TransformedShape(new CapsuleShape(0.155f, 0.08f), new JVector(0, 1.59f, 0.012f)),
                MassInertiaUpdateMode.Preserve);
            standingGuards++;
        }
        guards.Add(guard);
        BuildSentryVisual(guard);
        PoseSentry(guard, 0);
        SyncSentryCollider(guard);
        return guard;
    }

    private static void SyncSentryCollider(Guard guard)
    {
        RigidBody body = guard.LiveBody!;
        if (guard.LimbColliders is { } limbs)
        {
            for (int index = 0; index < limbs.Length; index++)
            {
                Transform3D pose = guard.Pose[index];
                limbs[index].Translation = Physics(pose.Origin - guard.Feet);
                limbs[index].Transformation = JMatrix.CreateFromQuaternion(Physics(SentryRotation(guard, pose)));
            }
        }
        else
        {
            var orientation = Physics(new Quaternion(Vector3.Up, guard.Yaw));
            if (body.Orientation != orientation) body.Orientation = orientation;
        }
        JVector position = Physics(guard.Feet);
        if (guard.IsBoss || body.Position != position) body.Position = position;
    }

    private void MoveSentries(float dt)
    {
        bool armed = !cinematic && (mannequinShowcase || GameplayInputAvailable);
        foreach (Guard guard in guards)
        {
            if (!guard.Alive) continue;
            if (!SentryGround(guard.Feet, out float ground))
            {
                DropSentry(new GuardPart(guard, -1), guard.Pose[0].Origin, Vector3.Zero, 0);
                continue;
            }
            guard.Feet.Y = ground;
            guard.Cooldown = Mathf.Max(0, guard.Cooldown - dt);
            Vector3 toPlayer = feet - guard.Feet;
            Vector3 toPlayerFlat = new(toPlayer.X, 0, toPlayer.Z);
            float sight = guard.IsBoss ? 34 : 15;
            bool canReach = armed && (!guard.IsBoss || feet.Z >= 22) && Mathf.Abs(toPlayer.Y) < (guard.IsBoss ? 3.2f : 1.05f) &&
                toPlayerFlat.LengthSquared() < sight * sight && SentryLineOfSight(guard);
            if (canReach)
            {
                guard.Pursuit = 1.25f;
                guard.LastSeenPlayer = feet;
            }
            else guard.Pursuit = armed ? Mathf.Max(0, guard.Pursuit - dt) : 0;
            bool following = guard.Pursuit > 0 && guard.Feet.DistanceSquaredTo(guard.LastSeenPlayer) > 0.55f * 0.55f;
            guard.Chasing = canReach || following;
            float reach = guard.IsBoss ? 4.25f : 1.42f;
            bool inRange = canReach && toPlayerFlat.LengthSquared() < reach * reach;
            Vector3 destination = guard.Chasing ? guard.LastSeenPlayer : guard.Route[guard.Waypoint];
            Vector3 heading = (destination - guard.Feet) with { Y = 0 };
            if (!guard.Chasing && heading.LengthSquared() < 0.28f * 0.28f)
            {
                guard.Waypoint = (guard.Waypoint + 1) % guard.Route.Length;
                heading = (guard.Route[guard.Waypoint] - guard.Feet) with { Y = 0 };
            }
            if (heading.LengthSquared() > 0.01f)
                guard.Yaw = Mathf.LerpAngle(guard.Yaw, Mathf.Atan2(heading.X, heading.Z), 1 - Mathf.Exp(-dt * 12));

            if (guard.Windup > 0)
            {
                guard.Windup -= dt;
                if (guard.Windup <= 0)
                {
                    guard.Cooldown = GuardAttackCooldown;
                    if (guard.IsBoss) ColossusSmash(guard);
                    if (inRange) SentryHitPlayer(guard);
                }
            }
            else if (inRange && guard.Cooldown <= 0)
            {
                guard.Windup = guard.WindupDuration;
            }

            Vector3 previous = guard.Feet;
            if (!inRange && guard.Windup <= 0)
            {
                float pace = guard.Chasing ? 2.68f : 1.22f;
                if (guard.IsBoss) pace *= 1.5f;
                Vector3 movement = heading.LimitLength(pace * dt);
                WalkSentry(guard, movement);
            }
            guard.Velocity = (guard.Feet - previous) / dt;
            float advance = new Vector2(guard.Feet.X - previous.X, guard.Feet.Z - previous.Z).Length();
            float stride = GuardStepDistance * guard.Scale;
            guard.Gait += advance * (Mathf.Pi / stride);
            guard.StrideSound -= advance;
            if (guard.StrideSound <= 0)
            {
                guard.StrideSound += stride;
                if (guard.Feet.DistanceSquaredTo(feet) < (guard.IsBoss ? 36 * 36 : 18 * 18))
                    audio?.SentryStep(guard.Feet, simulationRate, guard.IsBoss);
            }

            PoseSentry(guard, dt);
            SyncSentryCollider(guard);
        }
    }

    private void WalkSentry(Guard guard, Vector3 movement)
    {
        if (movement.LengthSquared() < 1e-7f) return;
        Vector3 start = guard.Feet;
        Vector3 axis = movement.Normalized();
        float length = movement.Length();
        JVector direction = Physics(axis);
        float radius = GuardRadius * guard.Scale;
        float half = GuardHalf * guard.Scale;
        Vector3 offset = Vector3.Up * (radius + half + 0.032f);
        if (world.DynamicTree.SweepCastCapsule(radius, half, JQuaternion.Identity,
            Physics(start + offset), direction, length + CollisionSkin,
            guard.BlocksMovement, result => JVector.Dot(result.Normal, direction) > 0.055f,
            out _, out _, out _, out JVector inward, out float lambda))
        {
            float travel = Mathf.Clamp(lambda - CollisionSkin, 0, length);
            start += axis * travel;
            Vector3 flatten = View(inward) with { Y = 0 };
            Vector3 remainder = axis * (length - travel);
            if (flatten.LengthSquared() > 0.001f)
                remainder = remainder.Slide(flatten.Normalized());
            // Allow a wall slide only through a second sweep, even at a tight corner.
            if (remainder.LengthSquared() > 1e-7f)
            {
                JVector side = Physics(remainder.Normalized());
                if (world.DynamicTree.SweepCastCapsule(radius, half, JQuaternion.Identity,
                    Physics(start + offset), side,
                    remainder.Length() + CollisionSkin, guard.BlocksMovement,
                    result => JVector.Dot(result.Normal, side) > 0.055f, out _, out _, out _, out _, out float sideLambda))
                    remainder = View(side) * Mathf.Clamp(sideLambda - CollisionSkin, 0, remainder.Length());
            }
            movement = (start - guard.Feet) + remainder;
        }

        Vector3 next = guard.Feet + movement;
        if (SentryGround(next, out float floor)) guard.Feet = next with { Y = floor };
    }

    private static bool IsSentryTerrain(IDynamicTreeProxy proxy) =>
        proxy is RigidBodyShape { RigidBody.Tag: Scenery or Truck or Piece { Original: true, Removed: false } };

    private bool SentryGround(Vector3 feetPosition, out float height)
    {
        if (Probe(feetPosition, out height)) return true;
        return Probe(feetPosition + Vector3.Right * 0.13f, out height) ||
            Probe(feetPosition + Vector3.Forward * 0.13f, out height) ||
            Probe(feetPosition - Vector3.Right * 0.13f, out height) ||
            Probe(feetPosition - Vector3.Forward * 0.13f, out height);

        bool Probe(Vector3 point, out float value)
        {
            Vector3 from = point + Vector3.Up * 0.22f;
            bool hit = world.DynamicTree.RayCast(Physics(from), Physics(Vector3.Down), 0.57f, IsSentryTerrain,
                null, out _, out JVector normal, out float distance) && normal.Y > 0.59f;
            value = from.Y - distance;
            return hit;
        }
    }

    private bool SentryLineOfSight(Guard guard)
    {
        Vector3 origin = guard.Feet + Vector3.Up * (GuardEyeHeight * guard.Scale);
        Vector3 target = feet + Vector3.Up * (EyeHeight * 0.84f);
        Vector3 delta = target - origin;
        return !world.DynamicTree.RayCast(Physics(origin), Physics(delta.Normalized()), delta.Length(),
            IsSentryTerrain, null, out _, out _, out _);
    }

    private void SentryHitPlayer(Guard guard)
    {
        lensRoll = guard.IsBoss ? 0.13f : 0.067f;
        shake = Mathf.Max(shake, guard.IsBoss ? 1.32f : 0.62f);
        audio?.SentryHit(guard.Feet + Vector3.Up, simulationRate, playerHit: true);
    }

    private void HitSentry(GuardPart strike, Vector3 point, Vector3 push, float pressure, float bossDamage)
    {
        Guard guard = strike.Owner;
        if (guard is { IsBoss: true, Alive: true })
        {
            guard.Health = Mathf.Max(0, guard.Health - bossDamage);
            if (guard.Health > 0)
            {
                audio?.SentryHit(point, simulationRate);
                effects?.Burst(point, -push.Normalized(), timber.Dust, 1.1f, false);
                return;
            }
        }
        DropSentry(strike, point, push, pressure);
    }

    private void DropSentry(GuardPart strike, Vector3 point, Vector3 push, float pressure)
    {
        Guard guard = strike.Owner;
        if (guard.LiveBody is RigidBody controller)
        {
            world.Remove(controller);
            guard.LiveBody = null;
            guard.LimbColliders = null;
            guard.Eye?.Hide();
            guard.Badge?.Hide();
            if (guard.IsBoss)
            {
                ShatterBoss(guard, point, push);
                return;
            }
            standingGuards--;
            var bodies = new Mannequin(world, sentryFilter.Ignore, JVector.Zero, JQuaternion.Identity, powered: false).Bodies;
            guard.Remains = bodies;
            int nearest = 0;
            float nearestDistance = float.PositiveInfinity;
            Vector3 pelvis = guard.Pose[(int)Bone.Pelvis].Origin;
            float height = Mathf.Clamp((point.Y - pelvis.Y) * 12, -4.9f, 4.9f);
            Vector3 tumble = Vector3.Up.Cross(push.Normalized()) * height;
            for (int index = 0; index < bodies.Length; index++)
            {
                RigidBody body = bodies[index];
                Transform3D pose = guard.Pose[index];
                body.Position = Physics(pose.Origin);
                body.Orientation = Physics(pose.Basis.GetRotationQuaternion());
                body.Velocity = Physics(guard.BoneVelocity[index] + push + tumble.Cross(pose.Origin - pelvis));
                body.AngularVelocity = Physics(guard.BoneSpin[index] + tumble);
                body.Tag = new GuardPart(guard, index);
                body.BeginCollide += SentryContact;
                float distance = pose.Origin.DistanceSquaredTo(point);
                if (distance < nearestDistance)
                {
                    nearest = index;
                    nearestDistance = distance;
                }
            }
            if (pressure > 0) KickSentryBone(bodies[nearest], point, push, 0.42f);
        }
        else if (guard.Remains is { } bodies && strike.Index >= 0)
        {
            // A local hit twists the limb. A small shared impulse prevents the joints and floor
            // from absorbing the entire reaction when the mannequin is lying flat.
            Vector3 lift = Vector3.Up * Mathf.Max(0.75f, push.Y * 0.26f);
            JVector shove = Physics((push with { Y = 0 }) * 0.26f + lift);
            if (!guard.IsBoss)
                foreach (RigidBody body in bodies) body.ApplyImpulse(shove * body.Mass);
            KickSentryBone(bodies[strike.Index], point, push with { Y = Mathf.Max(guard.IsBoss ? 1.0f : 0, push.Y) }, 0.82f);
        }
        else return;

        if (pressure <= 0) return;
        audio?.SentryHit(point, simulationRate);
        effects?.Burst(point, -push.Normalized(), timber.Dust, 0.60f + 0.26f * pressure, false);
    }

    private static void KickSentryBone(RigidBody body, Vector3 point, Vector3 push, float amount)
    {
        Vector3 center = View(body.Position);
        var contact = center + (point - center).LimitLength(0.12f);
        body.ApplyImpulse(Physics(push * ((float)body.Mass * amount)), Physics(contact));
    }

    private void SentryContact(Arbiter arbiter)
    {
        if (audio is not { CanNominateContact: true }) return;
        if (arbiter.Body1.Tag is GuardPart first && arbiter.Body2.Tag is GuardPart second && first.Owner == second.Owner) return;
        ref readonly ContactData manifold = ref arbiter.Handle.Data;
        float speed = (float)JVector.Dot(arbiter.Body1.Velocity - arbiter.Body2.Velocity, manifold.Normal);
        if (speed < 1.35f) return;
        Vector3 point = View((manifold.UsageMask & ContactData.MaskContact0) != 0
            ? arbiter.Body1.Position + manifold.Contact0.RelativePosition1
            : (arbiter.Body1.Position + arbiter.Body2.Position) * 0.5f);
        audio.NominateContact(point, "Timber", speed * 0.68f);
    }

    private void CullSentries()
    {
        foreach (Guard guard in guards)
        {
            if (guard.Remains is not { } bodies) continue;
            if (guard.IsBoss)
            {
                for (int index = 0; index < bodies.Length; index++)
                {
                    RigidBody body = bodies[index];
                    if (!body.IsValid || body.Position.Y > -29) continue;
                    world.Remove(body);
                    guard.Bones?[index].Hide();
                }
                continue;
            }
            if (bodies[0].Position.Y > -29) continue;
            foreach (RigidBody body in bodies) world.Remove(body);
            guard.Remains = null;
            guard.Visual?.QueueFree();
            guard.Visual = null;
            guard.Bones = null;
            guard.Eye = null;
            guard.Badge = null;
        }
    }

    private void TrackSentry(Guard guard, float weight)
    {
        Vector3 target = guard.Feet + Vector3.Up * 1.275f;
        cameraPose = cameraPose.InterpolateWith(cameraPose.LookingAt(target, Vector3.Up), weight);
        ReadCameraAngles();
    }

    private void RunMannequinShowcase()
    {
        if (mannequinStage == 0)
        {
            TrackSentry(guards[0], 0.19f);
            if (clock > 0.75f) slow = true;
            if (clock < 1.40f) return;
            Shoot();
            mannequinStage++;
        }
        else if (mannequinStage == 1 && clock >= 2.48f)
        {
            TrackSentry(guards[1], 0.14f);
            if (clock < 3.15f) return;
            Shoot();
            mannequinStage++;
        }
        else if (mannequinStage == 2 && clock > 3.82f)
        {
            slow = false;
            BeginReload();
            mannequinStage++;
        }
    }
}
