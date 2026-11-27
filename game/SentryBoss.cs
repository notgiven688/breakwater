using Godot;
using Jitter2.Collision;
using Jitter2.Collision.Shapes;
using Jitter2.Dynamics;
using Jitter2.LinearMath;
using Bone = JitterDemo.Mannequin.Bone;

namespace FaultlineDemo;

public partial class Faultline
{
    internal const string BossName = "Sentry Colossus";
    private const float BossScale = 4.2f;
    private const float BossMaxHealth = 280;
    private static readonly Vector3[] BossSpawnPads =
    [
        new(0, 0, 35.8f), new(0, 0, 29.4f), new(3.9f, 0, 34.5f), new(-3.7f, 0, 30.4f),
        new(-3.6f, 0, 36.8f), new(3.8f, 0, 29.3f), new(0, 0, 25.0f)
    ];
    private Guard? bossGuard;
    private float bossRetryAt;

    private void TrySpawnBoss()
    {
        if (bossGuard != null || guards.Count == 0 || standingGuards != 0 || mannequinShowcase ||
            cinematic || clock < bossRetryAt) return;

        bossRetryAt = clock + 0.30f;
        var nearby = new List<IDynamicTreeProxy>();
        foreach (Vector3 pad in BossSpawnPads)
        {
            if (pad.DistanceSquaredTo(feet) < 4 * 4 || !SentryGround(pad, out float ground)) continue;
            Vector3 spawn = pad with { Y = ground };
            var bounds = new JBoundingBox(Physics(spawn + new Vector3(-1.35f, 0.23f, -1.35f)),
                Physics(spawn + new Vector3(1.35f, 7.55f, 1.35f)));
            nearby.Clear();
            world.DynamicTree.Query(nearby, bounds);
            if (nearby.Any(static proxy => proxy is RigidBodyShape
                { RigidBody.Tag: not Piece { Original: false } })) continue;

            Vector3 towardPlayer = (feet - spawn) with { Y = 0 };
            Vector3 firstStep = towardPlayer.Normalized() * 1.5f;
            firstStep.Z = Mathf.Clamp(spawn.Z + firstStep.Z, 27.5f, 37.4f) - spawn.Z;
            bossGuard = CreateSentry(true, [spawn, spawn + firstStep, new(-2.0f, ground, 30.9f)]);
            bossGuard.Chasing = true;
            status = BossName + " · Gate 04";
            audio?.SentryStep(spawn, simulationRate, heavy: true);
            shake = Mathf.Max(shake, 0.65f / (1 + feet.DistanceTo(spawn) * 0.035f));
            return;
        }
    }

    private void BlastBoss(Guard guard, Vector3 origin)
    {
        float closest = BlastRadius;
        Vector3 impact = default;
        foreach (TransformedShape limb in guard.LimbColliders!)
        {
            JBoundingBox bounds = limb.WorldBoundingBox;
            Vector3 supported = origin.Clamp(View(bounds.Min), View(bounds.Max));
            if (origin.DistanceSquaredTo(supported) >= closest * closest) continue;
            Vector3 center = View(bounds.Center);
            Vector3 sample = center with { Y = Mathf.Clamp(origin.Y, View(bounds.Min).Y + 0.03f, View(bounds.Max).Y - 0.03f) };
            if (!TryBlastPoint(origin, sample, limb, out Vector3 point, out float distance, out _) || distance >= closest) continue;
            closest = distance;
            impact = point;
        }

        if (closest >= BlastRadius) return;
        float strength = 1 - closest / BlastRadius;
        HitSentry(new GuardPart(guard, -1), impact, BlastKick(origin, impact, strength), strength, 78 * strength);
    }

    private void ColossusSmash(Guard boss)
    {
        Vector3 aim = new Basis(Vector3.Up, boss.Yaw) * Vector3.Back;
        Vector3 contact = boss.Feet + aim * 1.7f;
        if (SentryGround(contact, out float ground)) contact.Y = ground;
        float intensity = 1 - Mathf.SmoothStep(3, 16, feet.DistanceTo(contact));
        Wave(contact + Vector3.Up * 0.08f, 4.1f, 12, intensity * 0.64f);
        audio?.Cascade(contact);
    }

    private void ShatterBoss(Guard guard, Vector3 point, Vector3 push)
    {
        guard.Health = 0;
        runComplete = true;
        status = "Colossus destroyed";
        TriggerAutomaticFocus(1.15f);
        shake = Mathf.Max(shake, 1.15f / (1 + feet.DistanceTo(guard.Feet) * 0.04f));
        audio?.Cascade(guard.Feet);

        Vector3 core = guard.Pose[(int)Bone.Pelvis].Origin;
        var bodies = new RigidBody[guard.Pose.Length];
        guard.Remains = bodies;
        for (int index = 0; index < bodies.Length; index++)
        {
            Transform3D pose = guard.Pose[index];
            Vector3 offset = pose.Origin - core;
            Vector3 outward = (offset + (pose.Origin - point).Normalized() * 0.75f).Normalized();
            Vector3 scatter = outward * (5.2f + 0.5f * offset.Length()) + Vector3.Up * 3.1f;
            var body = world.CreateRigidBody();
            body.Position = Physics(pose.Origin);
            body.Orientation = Physics(SentryRotation(guard, pose));
            body.AddShape(JitterDemo.Mannequin.CreateSegmentShape((Bone)index, guard.Scale));
            // A hollow giant can scatter across the set while still bowling over loose freight.
            body.SetMassInertia(body.Mass * 18);
            body.Friction = 0.70f;
            body.Damping = (0.002f, 0.02f);
            body.Velocity = Physics(guard.BoneVelocity[index] * 0.4f + push.LimitLength(9) * 0.45f + scatter);
            body.AngularVelocity = Physics(guard.BoneSpin[index] * 0.25f +
                Vector3.Up.Cross(outward) * (index % 2 == 0 ? 5 : -5));
            body.Tag = new GuardPart(guard, index);
            body.BeginCollide += SentryContact;
            bodies[index] = body;
        }

        effects?.Fracture(core, push, timber.Dust.Darkened(0.14f), 1.35f, true, timber.Name);
        effects?.Burst(point, push.Normalized(), timber.Dust, 1.8f, false);
        QueueBossReset();
    }
}
