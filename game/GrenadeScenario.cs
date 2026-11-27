using Godot;
using Jitter2.Collision.Shapes;

namespace FaultlineDemo;

public partial class Faultline
{
    private static readonly Vector3 GrenadeShowcasePost = new(-10.74f, 1.30f, 15.20f);
    private static readonly Vector3 GrenadeShowcaseFloor = new(-10.68f, 0.12f, 15.39f);
    private bool grenadeShowcase, grenadeSmoke;
    private int grenadeReelStage, grenadeSmokeStage;
    private Piece? grenadeSmokeHeavy, grenadeSmokeLight, grenadeSmokeCover;
    private Guard? grenadeSmokeSentry;
    private Vector3 grenadeSmokeLastPosition;
    private LooseProp? grenadeSmokeDrum;
    private float grenadeSmokeDrumBlastAt;

    private void SetGrenadeShowcaseStart()
    {
        grenadeReelStage = 0;
        PlacePlayer(new Vector3(-8.35f, YardCheckpoint.Y, 21.43f), resetLook: false);
        AimGrenadeScene(GrenadeShowcasePost, 1);
    }

    private void RunGrenadeShowcase()
    {
        switch (grenadeReelStage)
        {
            case 0 when clock > 0.72f:
                Shoot();
                grenadeReelStage++;
                break;
            case 1 when clock > 1.61f:
                AimGrenadeScene(GrenadeShowcaseFloor, 0.13f);
                if (clock < 2.12f) break;
                ThrowGrenade();
                grenadeReelStage++;
                break;
            case 2:
                if (grenades.Count == 0)
                {
                    slow = false;
                    grenadeReelStage++;
                    break;
                }
                slow = clock is > 2.62f and < 3.73f;
                Vector3 position = View(grenades[0].Body.Position);
                AimGrenadeScene(position.Lerp(GrenadeShowcasePost, 0.43f) + Vector3.Up * 0.24f, 0.089f);
                break;
            case 3:
                AimGrenadeScene(GrenadeShowcasePost + Vector3.Up * 0.55f, 0.035f);
                break;
        }
    }

    private void AimGrenadeScene(Vector3 target, float weight)
    {
        cameraPose = cameraPose.InterpolateWith(
            new Transform3D(cameraPose.Basis, feet + Vector3.Up * EyeHeight).LookingAt(target, Vector3.Up), weight);
        ReadCameraAngles();
    }

    private void RunGrenadeSmoke()
    {
        switch (grenadeSmokeStage)
        {
            case 0:
                grenadeSmokeHeavy = Box("Grenade test structure", new Vector3(0, 0.85f, 27.8f), new Vector3(2.50f, 1.70f, 0.98f), steel);
                grenadeSmokeLight = Box("Shotgun test crate", new Vector3(2.45f, 0.44f, 34.15f), new Vector3(0.78f, 0.88f, 0.73f), timber);
                grenadeSmokeCover = Box("Covered grenade target", new Vector3(4.05f, 0.54f, 29.65f), new Vector3(0.81f, 1.08f, 0.80f), timber);
                FixedBox("Grenade test cover", new Vector3(2.64f, 1.08f, 29.35f), new Vector3(0.37f, 2.16f, 4.4f),
                    concrete, tally: false);
                grenadeSmokeSentry = AddGuard(new Vector3(-1.87f, 0, 29.84f), new Vector3(-2.20f, 0, 29.36f));
                PlacePlayer(new Vector3(0, YardCheckpoint.Y, 30.58f), resetLook: false);
                AimGrenadeScene(new Vector3(0, 1.08f, 27.8f), 1);
                if (Aim()?.Target != grenadeSmokeHeavy) { GrenadeSmokeFailure("The heavy shotgun target was occluded."); return; }
                Shoot();
                if (shells != Magazine - 1 || grenadeSmokeHeavy.Queued)
                {
                    GrenadeSmokeFailure("A close shotgun blast fractured the heavy target.");
                    return;
                }
                grenadeSmokeStage++;
                break;
            case 1 when clock > 0.73f:
                PlacePlayer(new Vector3(2.45f, YardCheckpoint.Y, 36.48f), resetLook: false);
                AimGrenadeScene(new Vector3(2.45f, 0.62f, 34.15f), 1);
                Shoot();
                if (shells != Magazine - 2 || grenadeSmokeLight is not { Queued: true })
                {
                    GrenadeSmokeFailure("A close shotgun blast did not fracture the small crate.");
                    return;
                }
                slow = true;
                grenadeSmokeStage++;
                break;
            case 2 when clock > 1.73f:
                PlacePlayer(new Vector3(0, YardCheckpoint.Y, 33.48f), resetLook: false);
                AimGrenadeScene(new Vector3(0, 0.19f, 29.76f), 1);
                ThrowGrenade();
                if (grenadeCount != GrenadeCapacity - 1 || grenades.Count != 1)
                {
                    GrenadeSmokeFailure("A grenade throw did not spawn a body and spend one grenade.");
                    return;
                }
                PlacePlayer(new Vector3(0, YardCheckpoint.Y, 38.0f), resetLook: false);
                grenadeSmokeStage++;
                break;
            case 3 when clock > 3.16f:
                if (grenades.Count != 1 || grenades[0].Fuse < 1.02f || View(grenades[0].Body.Position).Z > 32)
                {
                    GrenadeSmokeFailure("Bullet time did not slow the fuse or the grenade did not move.");
                    return;
                }
                slow = false;
                grenadeSmokeStage++;
                break;
            case 4:
                if (grenades.Count != 0) grenadeSmokeLastPosition = View(grenades[0].Body.Position);
                if (clock < 5.25f) break;
                if (grenades.Count != 0 || grenadeSmokeHeavy is not { Removed: true } ||
                    grenadeSmokeCover is not { Removed: false } covered ||
                    grenadeSmokeLastPosition.DistanceTo(View(covered.Body.Position)) >= BlastRadius)
                {
                    GrenadeSmokeFailure("Detonation did not fracture the exposed heavy target or respect fixed cover.");
                    return;
                }
                if (grenadeSmokeSentry?.Remains?.Length != 15)
                {
                    GrenadeSmokeFailure("The exposed sentry did not become a ragdoll in the blast.");
                    return;
                }
                if (!HasSolidCustomsFloor())
                {
                    GrenadeSmokeFailure("The grenade left the customs floor without a continuous collider.");
                    return;
                }
                AimGrenadeScene(new Vector3(0, 1.55f, 28.0f), 1);
                ThrowGrenade();
                ThrowGrenade();
                if (grenades.Count != 1 || grenadeCount != GrenadeCapacity - 2)
                {
                    GrenadeSmokeFailure("Immediate repeat bypassed the cooldown or the first throw failed.");
                    return;
                }
                grenadeSmokeStage++;
                break;
            case 5 when clock - grenadeThrownAt >= 0.24f:
                ThrowGrenade();
                if (grenades.Count != 2 || grenadeCount != GrenadeCapacity - 3)
                {
                    GrenadeSmokeFailure("Rapid throws did not produce two live grenades and spend the correct stock.");
                    return;
                }
                var blast = new Vector3(110, 0, 0);
                FixedBox("Grenade test pavement", blast + Vector3.Down * 0.20f,
                    new Vector3(18, 0.40f, 12), concrete, tally: false);
                FixedBox("Drum blast shield", blast + new Vector3(-0.95f, 0.80f, 0),
                    new Vector3(0.20f, 1.60f, 2.60f), concrete, tally: false);
                grenadeSmokeDrum = AddLooseProp("Exposed test drum", blast + new Vector3(1.72f, 0.42f, 0), steel, 18,
                    [new CylinderShape(0.82f, 0.26f)]);
                LooseProp sheltered = AddLooseProp("Shielded test drum", blast + new Vector3(-1.72f, 0.42f, 0), steel, 18,
                    [new CylinderShape(0.82f, 0.26f)]);
                DetonateGrenade(blast);
                if (grenadeSmokeDrum.Body.Velocity.X < 2 || grenadeSmokeDrum.Body.AngularVelocity.LengthSquared() < 4)
                {
                    GrenadeSmokeFailure("The blast did not push and spin the exposed drum.");
                    return;
                }
                if (sheltered.Body.Velocity.LengthSquared() > 0.001f ||
                    sheltered.Body.AngularVelocity.LengthSquared() > 0.001f)
                {
                    GrenadeSmokeFailure("The blast moved the drum behind the shield.");
                    return;
                }
                grenadeSmokeDrumBlastAt = clock;
                grenadeSmokeStage++;
                break;
            case 6:
                if (grenadeSmokeDrum is not { Body.IsValid: true } drum || new Basis(View(drum.Body.Orientation)).Y.Y > 0.50f)
                {
                    if (clock - grenadeSmokeDrumBlastAt < 0.8f) break;
                    GrenadeSmokeFailure("The exposed drum failed to tip over intact.");
                    return;
                }
                ResetArena();
                if (grenadeCount != GrenadeCapacity || grenades.Count != 0 || world.RigidBodies.Any(body => body.Tag is Grenade))
                {
                    GrenadeSmokeFailure("Arena reset left live grenades or failed to restore the supply.");
                    return;
                }
                grenadeSmokeStage++;
                GD.Print("FAULTLINE grenade smoke passed: rapid throws, shotgun balance, simulated fuse, explosive fracture, fixed cover, ragdoll, drum tumble and reset.");
                GetTree().Quit();
                break;
        }
    }

    private void GrenadeSmokeFailure(string message)
    {
        GD.PushError($"{message} Time={clock:F2}, blasts={grenades.Count}, last grenade position={grenadeSmokeLastPosition}.");
        grenadeSmokeStage = -1;
        GetTree().Quit(1);
    }
}
