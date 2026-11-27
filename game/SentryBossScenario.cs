using Godot;
using Jitter2.Collision.Shapes;
using Jitter2.Dynamics;
using Bone = JitterDemo.Mannequin.Bone;

namespace FaultlineDemo;

public partial class Faultline
{
    private bool bossSmoke;
    private bool bossSmokeSawFade;
    private int bossSmokeStage;
    private float bossSmokeShatteredAt, bossSmokeSeparation;
    private double bossSmokeFinishTime;

    private void RunBossSmoke()
    {
        if (bossSmokeStage == 0)
        {
            foreach (Guard guard in guards.SkipLast(1))
                DropSentry(new GuardPart(guard, -1), guard.Feet, Vector3.Zero, 0);
            TrySpawnBoss();
            if (bossGuard != null || standingGuards != 1)
            {
                SmokeFailure("The Colossus must wait for the last standing sentry.");
                return;
            }
            Guard last = guards[^1];
            DropSentry(new GuardPart(last, -1), last.Feet, Vector3.Zero, 0);
            bossSmokeStage++;
            return;
        }

        if (bossSmokeStage == 1)
        {
            if (bossGuard == null && clock < 0.8f) return;
            if (bossGuard is not { Alive: true, Health: BossMaxHealth } boss || standingGuards != 0 ||
                boss.Pose[(int)Bone.Head].Origin.Y - boss.Feet.Y < 6 ||
                guards.Count(guard => guard.IsBoss) != 1)
            {
                SmokeFailure("Clearing the sentries failed to spawn one full-health giant.");
                return;
            }
            Vector3 swing = new Basis(Vector3.Up, boss.Yaw) * Vector3.Back;
            LooseProp crate = AddLooseProp("Smash test crate",
                boss.Feet + swing * 1.7f + new Vector3(0.86f, 0.39f, 0), timber, 7, [new BoxShape(0.68f)]);
            ColossusSmash(boss);
            bool movedCrate = crate.Body.Velocity.LengthSquared() > 4;
            world.Remove(crate.Body);
            crate.Visual.QueueFree();
            looseProps.Remove(crate);
            if (!movedCrate)
            {
                SmokeFailure("A Colossus smash failed to scatter nearby loose cargo.");
                return;
            }
            float health = boss.Health;
            if (!ShootBossForSmoke(boss) || !boss.Alive || boss.Remains != null || boss.Health >= health)
            {
                SmokeFailure("The first shotgun hit must hurt the giant and leave it standing.");
                return;
            }
            health = boss.Health;
            DetonateGrenade(boss.Feet + new Vector3(0.15f, 0.09f, -2.1f));
            if (!boss.Alive || boss.Health >= health)
            {
                SmokeFailure("A nearby ground burst missed the giant's legs.");
                return;
            }
            bossSmokeStage++;
        }

        if (bossSmokeStage == 2 && bossGuard is { } target)
        {
            if (target.Alive && !ShootBossForSmoke(target))
            {
                SmokeFailure("The giant's live hitboxes drifted away from its pose.");
                return;
            }
            if (target.Alive) return;
            if (target.Health != 0 || !runComplete || runElapsed <= 0 || target.Remains is not { Length: 15 } pieces ||
                pieces.Any(body => body.MotionType != MotionType.Dynamic || body.Constraints.Count != 0))
            {
                SmokeFailure("The final hit must scatter fifteen separate dynamic bodies.");
                return;
            }
            bossSmokeSeparation = Separation(pieces);
            bossSmokeShatteredAt = clock;
            bossSmokeFinishTime = runElapsed;
            bossSmokeStage++;
        }

        if (bossSmokeStage == 3 && clock > bossSmokeShatteredAt + 1.55f)
        {
            if (bossGuard?.Remains is not { } pieces || Separation(pieces) < bossSmokeSeparation + 0.6f ||
                pieces.Any(body => !body.IsValid || !View(body.Position).IsFinite()) || guards.Count(guard => guard.IsBoss) != 1 ||
                runElapsed != bossSmokeFinishTime)
            {
                SmokeFailure("The giant's pieces did not settle, the timer kept running, or another boss spawned.");
                return;
            }
            bossSmokeStage++;
        }

        if (bossSmokeStage == 4)
        {
            if (bossGuard != null)
            {
                bossSmokeSawFade |= bossWhiteout.Visible && bossWhiteout.Color.A is > 0.15f and < 0.90f;
                if (clock > bossSmokeShatteredAt + 4) SmokeFailure("The boss fade did not trigger a rebuild.");
                return;
            }
            if (!bossSmokeSawFade || !bossWhiteout.Visible || bossWhiteout.Color.A < 0.999f ||
                standingGuards != 6 || shells != Magazine || grenadeCount != GrenadeCapacity ||
                runComplete || Math.Abs(runElapsed - clock) > 0.01 ||
                feet.DistanceTo(YardCheckpoint) > 0.10f)
            {
                SmokeFailure("The arena must reset to Gate 04 with a full white screen.");
                return;
            }
            bossSmokeStage++;
        }

        if (bossSmokeStage == 5)
        {
            if (bossWhiteout.Visible)
            {
                if (clock > 2) SmokeFailure("The whiteout did not fade back to gameplay.");
                return;
            }
            if (bossResetTween != null || bossWhiteout.Color.A > 0.001f || bossGuard != null)
            {
                SmokeFailure("The boss transition did not finish cleanly.");
                return;
            }
            GD.Print("FAULTLINE boss smoke passed: deployment, smash physics, damage, final shatter, timer, whiteout and rebuild.");
            bossSmokeStage++;
            GetTree().Quit();
        }

        static float Separation(RigidBody[] pieces) =>
            View(pieces[(int)Bone.Head].Position).DistanceTo(View(pieces[(int)Bone.FootLeft].Position));
    }

    private bool ShootBossForSmoke(Guard boss)
    {
        Vector3 target = boss.Pose[(int)Bone.Chest].Origin;
        Vector3 eye = boss.Feet + new Vector3(0, EyeHeight, -7.4f);
        cameraPose = new Transform3D(Basis.Identity, eye).LookingAt(target, Vector3.Up);
        if (Aim()?.Sentry?.Owner != boss) return false;
        float health = boss.Health;
        shells = Magazine;
        shotAvailable = clock;
        Shoot();
        return boss.Health < health;
    }
}
