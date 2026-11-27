using Godot;
using Jitter2.Collision.Shapes;
using Jitter2.LinearMath;

namespace FaultlineDemo;

public partial class Faultline
{
    private static readonly Vector2[] TruckReelRoute = [new(-3.25f, 34.15f), new(0.82f, 31.55f), new(1.18f, 23.4f)];
    private static readonly Vector3 TruckSmokeDrumSpawn = new(0, 0.4f, 31.6f);
    private bool truckSmoke;
    private int truckReelStage, truckReelWaypoint, truckSmokeStage;
    private Transform3D truckSmokeTurn;
    private float truckFastTurnAt;
    private Piece? truckSmokeCargo;
    private LooseProp? truckSmokeDrum;

    private void SetTruckShowcaseStart()
    {
        truckReelWaypoint = 0;
        Transform3D frame = trucks[0].Frame;
        Vector3 start = frame * new Vector3(2.65f, -TruckCenterHeight + YardCheckpoint.Y, -1.83f);
        PlacePlayer(start, resetLook: false);
        cameraPose = new Transform3D(Basis.Identity, start + Vector3.Up * EyeHeight)
            .LookingAt(frame * (TruckCab + Vector3.Right * 0.98f), Vector3.Up);
        ReadCameraAngles();
    }

    private void RunTruckShowcase()
    {
        if (truckReelStage == 0)
        {
            if (clock < 0.78f) return;
            ToggleTruck();
            if (driving == null) return;
            truckLook = -0.36f;
            PresentTruckCamera(0);
            truckReelStage++;
        }

        if (truckReelStage == 1 && driving is Truck truck)
        {
            Vector3 position = truck.Frame.Origin;
            Vector2 waypoint = TruckReelRoute[truckReelWaypoint];
            Vector3 heading = new(waypoint.X - position.X, 0, waypoint.Y - position.Z);
            if (heading.LengthSquared() < 1.85f * 1.85f || clock > 7.75f)
            {
                truckReelWaypoint++;
                if (truckReelWaypoint == TruckReelRoute.Length || clock > 7.75f)
                {
                    scriptedDrive = new DrivingInput(0, 0, true);
                    truckReelStage++;
                    return;
                }
                waypoint = TruckReelRoute[truckReelWaypoint];
                heading = new Vector3(waypoint.X - position.X, 0, waypoint.Y - position.Z);
            }
            Vector3 forward = -truck.Frame.Basis.Z;
            float error = Mathf.Atan2(forward.Cross(heading).Y, forward.Dot(heading));
            float desiredSpeed = 5.9f - Mathf.Min(Mathf.Abs(error) * 2.6f, 2.9f);
            float pedal = Mathf.Clamp((desiredSpeed - truck.ForwardSpeed) * 0.57f, 0, 0.83f);
            scriptedDrive = new DrivingInput(pedal, Mathf.Clamp(error * 2.75f, -1, 1), truck.ForwardSpeed > desiredSpeed + 0.7f);
        }
        else if (truckReelStage == 2 && driving is { } parked && View(parked.Body.Velocity).LengthSquared() < 0.36f)
        {
            ToggleTruck();
            if (driving == null) truckReelStage++;
        }
    }

    private void RunTruckSmoke()
    {
        Truck truck = trucks[0];
        switch (truckSmokeStage)
        {
            case 0:
                truck.Body.Position = new JVector(0, TruckCenterHeight, 35.8f);
                truck.Body.Orientation = JQuaternion.Identity;
                FixedBox("Truck test barrier", new Vector3(0, 0.82f, 26.9f), new Vector3(4.3f, 1.64f, 0.24f),
                    concrete, tally: false);
                truckSmokeCargo = Box("Truck test cargo", new Vector3(0, 0.54f, 30.34f),
                    new Vector3(0.85f, 1.08f, 0.66f), timber);
                PlacePlayer(new Vector3(-1.76f, YardCheckpoint.Y, 35.05f), resetLook: false);
                ToggleTruck();
                if (driving != truck)
                {
                    TruckSmokeFailure("Could not enter the yard tractor from its door.");
                    return;
                }
                Shoot();
                if (shells != Magazine)
                {
                    TruckSmokeFailure("The shotgun fired from the driver's seat.");
                    return;
                }
                truckSmokeStage++;
                break;
            case 1 when clock > 0.36f:
                world.ForceSleepIsland(truck.Body.Island);
                scriptedDrive = new DrivingInput(1, 0, false);
                truckSmokeStage++;
                break;
            case 2 when clock > 1.24f:
                if (truck.ForwardSpeed < 3 || truck.Body.Position.Z > 34.4f)
                {
                    TruckSmokeFailure("The tractor did not accelerate through the court.");
                    return;
                }
                ToggleTruck();
                if (driving != truck)
                {
                    TruckSmokeFailure("The player got out of a moving tractor.");
                    return;
                }
                truckSmokeStage++;
                break;
            case 3 when clock > 3.04f:
                if (truckSmokeCargo is not { Removed: true })
                {
                    TruckSmokeFailure("The tractor did not fracture the cargo on impact.");
                    return;
                }
                if (truck.ImpactAt == 0 || truck.Body.Position.Z is < 29.1f or > 29.60f || truck.ForwardSpeed > 1.25f)
                {
                    TruckSmokeFailure("The tractor did not stop against a fixed barrier.");
                    return;
                }
                truckSmokeTurn = truck.Frame;
                scriptedDrive = new DrivingInput(-1, 0.56f, false);
                truckSmokeStage++;
                break;
            case 4 when clock > 4.24f:
                // The cargo impact can turn the truck before it starts reversing.
                Vector3 reverseTravel = truck.Frame.Origin - truckSmokeTurn.Origin;
                float headingChange = truckSmokeTurn.Basis.Z.Cross(truck.Frame.Basis.Z).Y;
                if (truck.ForwardSpeed > -1.8f || reverseTravel.Dot(truckSmokeTurn.Basis.Z) < 1.5f ||
                    Mathf.Abs(headingChange) < 0.08f)
                {
                    TruckSmokeFailure("Reverse or steering did not move the tractor as expected.");
                    return;
                }
                scriptedDrive = new DrivingInput(0, 0, true);
                truckSmokeStage++;
                break;
            case 5 when clock > 5.12f:
                ToggleTruck();
                if (driving != null || !feet.IsFinite() || feet.Y is < -0.015f or > 0.18f ||
                    feet.DistanceSquaredTo(truck.Frame.Origin) < 2)
                {
                    TruckSmokeFailure("The player did not exit safely onto the court.");
                    return;
                }
                ResetArena();
                if (trucks.Count != 2 || driving != null ||
                    trucks.Any(parked => parked.Frame.Origin.DistanceSquaredTo(parked.Spawn.Origin) > 0.01f))
                {
                    TruckSmokeFailure("Reset did not return the trucks to their parking spots.");
                    return;
                }
                Truck second = trucks[1];
                PlacePlayer(second.Frame * new Vector3(-1.81f, -TruckCenterHeight + YardCheckpoint.Y, -0.75f), resetLook: false);
                if (NearbyTruck() != second)
                {
                    TruckSmokeFailure("The second tractor cannot be reached from its parking spot.");
                    return;
                }
                Truck impactTruck = trucks[0];
                impactTruck.Body.Position = new JVector(0, TruckCenterHeight, 35.8f);
                impactTruck.Body.Orientation = JQuaternion.Identity;
                truckSmokeDrum = AddLooseProp("Truck test drum", TruckSmokeDrumSpawn, steel, 15,
                    [new CylinderShape(0.8f, 0.23f)]);
                PlacePlayer(new Vector3(-1.76f, YardCheckpoint.Y, 35.05f), resetLook: false);
                ToggleTruck();
                scriptedDrive = new DrivingInput(1, 0, false);
                truckSmokeStage++;
                break;
            case 6 when clock > 1.9f:
                if (truckSmokeDrum is not { Body.IsValid: true } drum ||
                    View(drum.Body.Position).DistanceSquaredTo(TruckSmokeDrumSpawn) < 0.16f)
                {
                    TruckSmokeFailure("The tractor did not push the intact loose drum.");
                    return;
                }
                FixedBox("Truck test pavement", new Vector3(110, -0.25f, 0),
                    new Vector3(72, 0.50f, 94), concrete, tally: false);
                truck.Body.Position = new JVector(110, TruckCenterHeight, 0);
                truck.Body.Orientation = JQuaternion.Identity;
                truck.Body.Velocity = new JVector(0, 0, -15.3f);
                truck.Body.AngularVelocity = JVector.Zero;
                truck.Body.SetActivationState(true);
                truck.Steer = 0;
                scriptedDrive = new DrivingInput(1, 1, false);
                truckFastTurnAt = clock;
                truckSmokeStage++;
                break;
            case 7:
                if (truck.Frame.Basis.Y.Y < 0.85f)
                {
                    TruckSmokeFailure("The tractor tipped in a high-speed turn on level pavement.");
                    return;
                }
                if (clock < truckFastTurnAt + 2.3f) break;
                if (truck.ForwardSpeed < 10 || Mathf.Abs(truck.Frame.Basis.Z.X) < 0.35f)
                {
                    TruckSmokeFailure("The tractor did not complete the high-speed turn under power.");
                    return;
                }
                truckSmokeStage++;
                GD.Print("FAULTLINE truck smoke passed: entry, acceleration, loose drum impact, cargo fracture, fixed barrier, reverse, steering, brake, exit, reset and rollover prevention.");
                GetTree().Quit();
                break;
        }
    }

    private void TruckSmokeFailure(string message)
    {
        Truck truck = trucks[0];
        GD.PushError($"{message} clock={clock:F2} position={truck.Frame.Origin} speed={truck.ForwardSpeed:F2}");
        truckSmokeStage = -1;
        GetTree().Quit(1);
    }
}
