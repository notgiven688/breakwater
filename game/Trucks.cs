using Godot;
using Jitter2.Collision;
using Jitter2.Collision.Shapes;
using Jitter2.Dynamics;
using Jitter2.LinearMath;

namespace FaultlineDemo;

public partial class Faultline
{
    private const float TruckCenterHeight = 1.0f;
    private const float TruckTireRadius = 0.43f;
    private const float TruckSuspension = 0.31f;
    private const float TruckFrontAxle = -1.31f;
    private const float TruckRearAxle = 1.37f;
    private const float TruckWheelbase = TruckRearAxle - TruckFrontAxle;
    private const float TruckCorneringAcceleration = 6.0f;
    private static readonly Vector3 TruckCab = new(0, 0.6f, -0.83f);

    private readonly record struct DrivingInput(float Throttle, float Steering, bool Brake);

    private sealed class TruckWheel(Vector3 mount, bool front)
    {
        public readonly Vector3 Mount = mount;
        public readonly bool Front = front;
        public float Drop = TruckSuspension;
        public float Spin;
        public Node3D? Visual;
    }

    private sealed class Truck(int number, RigidBody body, RigidBody curtainInteractor, Node3D visual, Transform3D spawn)
    {
        public readonly int Number = number;
        public readonly string Name = $"Yard Tractor {number:00}";
        public readonly RigidBody Body = body;
        public readonly RigidBody CurtainInteractor = curtainInteractor;
        public readonly Node3D Visual = visual;
        public readonly Transform3D Spawn = spawn;
        public readonly TruckWheel[] Wheels =
        [
            new(new Vector3(-0.84f, -0.32f, TruckFrontAxle), true),
            new(new Vector3(0.84f, -0.32f, TruckFrontAxle), true),
            new(new Vector3(-0.84f, -0.32f, TruckRearAxle), false),
            new(new Vector3(0.84f, -0.32f, TruckRearAxle), false)
        ];
        public Node3D? ActiveLights;
        public AudioStreamPlayer3D? Engine;
        public float Steer, ForwardSpeed, Throttle, ImpactAt;
        public Vector3 ApproachVelocity;
        public Transform3D Frame => new(new Basis(View(Body.Orientation)), View(Body.Position));
        public bool IsGround(IDynamicTreeProxy proxy) => proxy is RigidBodyShape shape &&
            shape.RigidBody != Body && shape.RigidBody.Tag is Scenery or Piece or Truck;
        public bool IsCameraObstruction(IDynamicTreeProxy proxy) => proxy is RigidBodyShape shape &&
            shape.RigidBody != Body && PlayerSolid(proxy);
    }

    private readonly List<Truck> trucks = [];
    private readonly List<(GuardPart Guard, Vector3 Point, Vector3 Push, float Speed)> truckGuardHits = [];
    private Truck? driving;
    private float truckLook, truckLookHeight;
    private bool truckShowcase;
    private DrivingInput scriptedDrive;

    private void ResetTrucks()
    {
        StopDriving();
        trucks.Clear();
        truckGuardHits.Clear();
        scriptedDrive = default;
        truckReelStage = 0;
    }

    private void BuildTruck(int number, Vector3 position, float yawAngle, Material paint)
    {
        var pose = new Transform3D(new Basis(Vector3.Up, yawAngle), position + Vector3.Up * TruckCenterHeight);
        var body = world.CreateRigidBody();
        body.Position = Physics(pose.Origin);
        body.Orientation = Physics(pose.Basis.GetRotationQuaternion());
        body.EnableCcd = true;
        body.Damping = (0.0035f, 0.028f);
        body.Friction = 0.52f;
        body.Restitution = 0.04f;
        var visual = new Node3D { Transform = pose };
        var truck = new Truck(number, body, BuildTruckCurtainInteractor(body), visual, pose);
        visual.Name = truck.Name;
        dockyard.AddChild(visual);
        body.Tag = truck;
        trucks.Add(truck);
        BuildTruckBody(truck, paint);
        body.SetMassInertia(1750);
        body.BeginCollide += arbiter => TruckContact(truck, arbiter);
    }

    private void MoveTrucks(float dt)
    {
        bool scripted = smoke || (truckShowcase && truckReelStage < 3);
        bool inputActive = !cinematic && !scripted && GameplayInputAvailable;
        DrivingInput input = inputActive ? new DrivingInput(
            Input.GetAxis(GameControls.Reverse, GameControls.Accelerate),
            Input.GetAxis(GameControls.MoveRight, GameControls.MoveLeft),
            Input.IsActionPressed(GameControls.JumpBrake)) : default;
        if (scripted) input = scriptedDrive;

        foreach (Truck truck in trucks)
        {
            bool occupied = truck == driving;
            RigidBody body = truck.Body;
            RigidBody interactor = truck.CurtainInteractor;
            if (interactor.Position != body.Position) interactor.Position = body.Position;
            if (interactor.Orientation != body.Orientation) interactor.Orientation = body.Orientation;
            interactor.Velocity = body.Velocity;
            interactor.AngularVelocity = body.AngularVelocity;
            truck.ApproachVelocity = View(body.Velocity);
            if (!body.IsActive)
            {
                if (!occupied) continue;
                if (input.Throttle != 0 && !input.Brake) body.SetActivationState(true);
            }
            Transform3D frame = truck.Frame;
            Vector3 up = frame.Basis.Y;
            Vector3 forward = -frame.Basis.Z;
            Vector3 velocity = truck.ApproachVelocity;
            Vector3 spin = View(body.AngularVelocity);
            truck.ForwardSpeed = velocity.Dot(forward);
            truck.Throttle = occupied ? input.Throttle : 0;
            // At a fixed steering angle, lateral acceleration rises with speed squared.
            float speedSquared = velocity.X * velocity.X + velocity.Z * velocity.Z;
            float steeringLimit = Mathf.Min(0.64f, Mathf.Atan2(TruckWheelbase * TruckCorneringAcceleration, speedSquared));
            truck.Steer = Mathf.MoveToward(truck.Steer, occupied ? input.Steering * steeringLimit : 0, dt * 2.9f);
            truck.Steer = Mathf.Clamp(truck.Steer, -steeringLimit, steeringLimit);
            bool brake = !occupied || !(inputActive || scripted) || input.Brake || truck.Throttle * truck.ForwardSpeed < -0.55f;
            if (up.Y < 0.28f) continue;

            foreach (TruckWheel wheel in truck.Wheels)
            {
                Vector3 origin = frame * wheel.Mount;
                const float probe = TruckTireRadius + TruckSuspension + 0.075f;
                if (!world.DynamicTree.RayCast(Physics(origin), Physics(-up), probe, truck.IsGround, null,
                        out var proxy, out JVector hitNormal, out float distance) || View(hitNormal).Dot(up) < 0.55f)
                {
                    wheel.Drop = Mathf.MoveToward(wheel.Drop, TruckSuspension + 0.06f, dt * 3);
                    continue;
                }

                Vector3 normal = View(hitNormal);
                Vector3 contact = origin - distance * up;
                RigidBody ground = ((RigidBodyShape)proxy!).RigidBody;
                Vector3 contactVelocity = velocity + spin.Cross(contact - frame.Origin) - View(ground.Velocity) -
                    View(ground.AngularVelocity).Cross(contact - View(ground.Position));
                wheel.Drop = Mathf.Clamp(distance - TruckTireRadius, 0.04f, TruckSuspension + 0.06f);
                float load = Mathf.Clamp((TruckTireRadius + TruckSuspension - distance) * 62500 -
                    contactVelocity.Dot(up) * 5300, 0, 19500);
                if (load == 0) continue;

                Vector3 tireForward = (wheel.Front ? forward.Rotated(up, truck.Steer) : forward).Slide(normal).Normalized();
                Vector3 tireRight = tireForward.Cross(normal);
                float rolling = contactVelocity.Dot(tireForward);
                float lateral = -contactVelocity.Dot(tireRight) * 4800;
                float limit = truck.Throttle < 0 ? 6.4f : 15.8f;
                float engine = brake ? 0 : (wheel.Front ? 1850 : 5700) * truck.Throttle *
                    (1 - Mathf.SmoothStep(limit * 0.72f, limit, Mathf.Abs(rolling)));
                float traction = engine - rolling * (brake ? 8700 : 90);
                Vector2 grip = new Vector2(traction, lateral).LimitLength(load * 1.23f);
                Vector3 force = up * load + tireForward * grip.X + tireRight * grip.Y;
                body.AddForce(Physics(force), Physics(contact), wakeup: false);
                if (ground.MotionType == MotionType.Dynamic)
                    ground.AddForce(Physics(-force.LimitLength((float)ground.Mass * 95)), Physics(contact));
                wheel.Spin = Mathf.PosMod(wheel.Spin - rolling * dt / TruckTireRadius, Mathf.Tau);
            }
        }

    }

    private void TruckContact(Truck truck, Arbiter arbiter)
    {
        RigidBody first = arbiter.Body1, second = arbiter.Body2;
        RigidBody other = first == truck.Body ? second : first;
        ref readonly ContactData manifold = ref arbiter.Handle.Data;
        Vector3 direction = View(manifold.Normal) * (first == truck.Body ? 1 : -1);
        Vector3 point = (manifold.UsageMask & ContactData.MaskContact0) != 0
            ? View(first.Position + manifold.Contact0.RelativePosition1)
            : View(first.Position + second.Position) * 0.5f;
        // CCD can resolve the impact before dispatching BeginCollide.
        Vector3 otherVelocity = other.Tag switch
        {
            Truck vehicle => vehicle.ApproachVelocity,
            GuardPart { Owner.Alive: true } sentry => sentry.Owner.Velocity,
            _ => View(other.Velocity)
        };
        Vector3 velocity = truck.ApproachVelocity - otherVelocity;
        float closing = velocity.Dot(direction);
        if (closing < 2.6f || Mathf.Abs(direction.Y) > 0.72f) return;

        if (other.Tag is Piece { Original: true, Removed: false } piece && clock >= piece.ArmedAt && closing >= 4.4f)
            Enqueue(piece, point, velocity.LimitLength(12) * 0.88f + Vector3.Up * 0.7f, closing * 2.25f);
        else if (other.Tag is GuardPart { Owner.Alive: true } guard && closing > 3.2f)
            truckGuardHits.Add((guard, point, velocity.LimitLength(8) + Vector3.Up * 1.15f, closing));

        if (clock < truck.ImpactAt) return;
        truck.ImpactAt = clock + 0.23f;
        audio?.TruckImpact(point, closing, simulationRate);
        if (truck == driving) shake = Mathf.Max(shake, Mathf.Clamp(closing * 0.054f, 0.18f, 0.85f));
    }

    private void FinishTruckStep()
    {
        foreach (var hit in truckGuardHits)
        {
            Guard guard = hit.Guard.Owner;
            if (!guard.Alive || clock < guard.TruckHitAvailable) continue;
            if (guard.IsBoss) guard.TruckHitAvailable = clock + 0.45f;
            HitSentry(hit.Guard, hit.Point, hit.Push, 0.63f, Mathf.Min(hit.Speed * 4, 54));
        }
        truckGuardHits.Clear();

        foreach (Truck truck in trucks)
        {
            if (truck.Body.Position.Y > -8.5f) continue;
            if (truck == driving) ReturnToGate();
            truck.Body.Position = Physics(truck.Spawn.Origin);
            truck.Body.Orientation = Physics(truck.Spawn.Basis.GetRotationQuaternion());
            truck.Body.Velocity = truck.Body.AngularVelocity = JVector.Zero;
            truck.Body.SetActivationState(true);
        }
        if (driving != null)
            feet = driving.Frame * (TruckCab - Vector3.Up * 0.58f);
    }

    private Truck? NearbyTruck()
    {
        if (driving != null) return null;
        Vector3 eyes = feet + Vector3.Up * EyeHeight;
        foreach (Truck truck in trucks)
        {
            Transform3D frame = truck.Frame;
            if (View(truck.Body.Velocity).LengthSquared() > 2.25f || frame.Basis.Y.Y < 0.65f ||
                frame.Origin.DistanceSquaredTo(feet) > 14) continue;
            Vector3 local = frame.AffineInverse() * feet;
            Vector3 door = frame * (TruckCab + Vector3.Right * (local.X < 0 ? -0.96f : 0.96f));
            Vector3 ray = door - eyes;
            if (ray.LengthSquared() > 2.25f * 2.25f) continue;
            if (Ray(eyes, ray.Normalized(), ray.Length() + 0.22f) is Hit hit && hit.Vehicle != truck) continue;
            return truck;
        }
        return null;
    }

    private void ToggleTruck()
    {
        if (cinematic) return;
        if (driving is Truck truck)
        {
            if (View(truck.Body.Velocity).LengthSquared() > 2.25f)
            {
                status = "Brake to get out";
                return;
            }
            if (!FindTruckExit(truck, out Vector3 exit))
            {
                status = "Find a clear place to get out";
                return;
            }
            Vector3 forward = -truck.Frame.Basis.Z;
            StopDriving();
            PlacePlayer(exit, resetLook: false);
            yaw = Mathf.Atan2(-forward.X, -forward.Z);
            pitch = 0;
            PresentPlayer(0);
            status = "";
            return;
        }

        Truck? nearby = NearbyTruck();
        if (nearby == null) return;
        driving = nearby;
        nearby.Body.SetActivationState(true);
        nearby.ActiveLights?.Show();
        nearby.Engine?.Play();
        StopReload();
        jumpRequested = false;
        lensKick = lensRoll = 0;
        truckLook = truckLookHeight = 0;
        status = "";
        PresentTruckCamera(0);
    }

    private void StopDriving()
    {
        driving?.ActiveLights?.Hide();
        driving?.Engine?.Stop();
        driving = null;
    }

    private bool FindTruckExit(Truck truck, out Vector3 exit)
    {
        Transform3D frame = truck.Frame;
        Vector3 side = frame.Basis.X.Slide(Vector3.Up).Normalized();
        Vector3 back = frame.Basis.Z.Slide(Vector3.Up).Normalized();
        float ground = frame.Origin.Y - TruckCenterHeight;
        Vector3 basePoint = frame.Origin with { Y = ground };
        float capsule = CapsuleRadius + CapsuleHalf;
        foreach (Vector3 offset in new[] { -side * 1.72f - back * 0.75f, side * 1.72f - back * 0.75f, back * 2.63f })
        {
            Vector3 start = basePoint + Vector3.Up * (capsule + 0.46f);
            JVector axis = Physics(offset.Normalized());
            if (world.DynamicTree.SweepCastCapsule(CapsuleRadius, CapsuleHalf, JQuaternion.Identity, Physics(start),
                axis, offset.Length(), truck.IsCameraObstruction, hit => JVector.Dot(hit.Normal, axis) > 0.045f,
                out _, out _, out _, out _, out _)) continue;
            if (!world.DynamicTree.SweepCastCapsule(CapsuleRadius, CapsuleHalf, JQuaternion.Identity, Physics(start + offset),
                -JVector.UnitY, 1.06f, PlayerSolid, hit => hit.Normal.Y < -0.62f,
                out _, out _, out _, out _, out float distance)) continue;
            exit = basePoint + offset + Vector3.Up * (0.46f - distance + CollisionSkin);
            return true;
        }
        exit = default;
        return false;
    }

    private void PresentTruckCamera(float dt)
    {
        Truck truck = driving!;
        Transform3D frame = truck.Frame;
        Vector3 back = frame.Basis.Z.Slide(Vector3.Up).Normalized();
        Vector3 orbit = back.Rotated(Vector3.Up, truckLook);
        Vector3 pivot = frame.Origin + Vector3.Up * 1.44f;
        Vector3 boom = orbit * 6.35f + Vector3.Up * (2.15f + truckLookHeight);
        float blend = dt == 0 ? 1 : 1 - Mathf.Exp(-dt * 13);
        Vector3 eye = cameraPose.Origin.Lerp(pivot + boom, blend);
        Vector3 ray = eye - pivot;
        if (world.DynamicTree.RayCast(Physics(pivot), Physics(ray.Normalized()), ray.Length(),
            truck.IsCameraObstruction, null, out _, out _, out float distance))
            eye = pivot + ray.Normalized() * Mathf.Max(0.20f, distance - 0.23f);
        Vector3 lookAt = pivot - orbit * 2.40f - Vector3.Up * 0.34f;
        cameraPose = new Transform3D(Basis.Identity, eye).LookingAt(lookAt, Vector3.Up);
    }
}
