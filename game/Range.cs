using Godot;
using Jitter2.Collision;
using Jitter2.Collision.Shapes;
using Jitter2.LinearMath;

namespace FaultlineDemo;

public partial class Faultline
{
    private const int Magazine = 5;
    private const float EyeHeight = 1.62f;
    private const float CapsuleRadius = 0.27f;
    private const float CapsuleHalf = 0.51f;
    private const float CollisionSkin = 0.022f;
    private const float BlastRange = 42;
    private static readonly Vector2[] PelletSpread = BuildPelletSpread();
    private static readonly DynamicTree.SweepCastFilterPre PlayerSolid =
        static proxy => proxy is RigidBodyShape
            { RigidBody.Tag: Scenery or LooseProp or Truck or Piece { Original: true, Removed: false } or GuardPart { Owner.Alive: true } };

    private readonly record struct PelletHit(Hit Impact, Vector3 Direction, int Count, bool Center);

    private RangeWeapon? weapon;
    private Vector3 feet, smoothFeet, walkVelocity;
    private float verticalSpeed, bobPhase, speed, lensKick, lensRoll, hitFlash;
    private bool onGround, jumpRequested;
    private float focus = 1, simulationRate = 1, automaticFocusUntil;
    private bool focusExhausted;
    private int shells, cargoLabelCount;
    private float shotAvailable, pumpAt, casingAt, reloadAt, recoilAt;
    private float pendingShotUntil = float.NegativeInfinity;
    private bool reloading;
    private int scriptedStage;

    private void ResetRange()
    {
        shells = Magazine;
        cargoLabelCount = 0;
        focus = simulationRate = 1;
        automaticFocusUntil = 0;
        focusExhausted = false;
        shotAvailable = 0;
        pendingShotUntil = float.NegativeInfinity;
        recoilAt = float.NegativeInfinity;
        pumpAt = casingAt = reloadAt = float.PositiveInfinity;
        reloading = false;
        scriptedStage = 0;
        hitFlash = lensKick = lensRoll = bobPhase = speed = 0;
        weapon?.Reset();
        PlacePlayer(YardCheckpoint, resetLook: true);
    }

    private void PlacePlayer(Vector3 position, bool resetLook)
    {
        feet = smoothFeet = position;
        walkVelocity = Vector3.Zero;
        verticalSpeed = 0;
        jumpRequested = onGround = false;
        if (resetLook)
        {
            cameraPose = new Transform3D(Basis.Identity, position + Vector3.Up * EyeHeight)
                .LookingAt(new Vector3(0, 1.77f, 9.08f), Vector3.Up);
            ReadCameraAngles();
        }
    }

    private void UpdateTime(float delta)
    {
        bool requested = slow || GameplayInputAvailable && (Input.IsActionPressed(GameControls.MouseFocus) ||
            driving == null && Input.IsActionPressed(GameControls.PadFocus));
        if (!requested) focusExhausted = false;
        if (requested && !focusExhausted)
        {
            focus = Mathf.Max(0, focus - delta / 4.6f);
            if (focus <= 0) focusExhausted = true;
        }
        else
        {
            focus = Mathf.Min(1, focus + delta / 5.3f);
        }

        bool automaticFocus = !cinematic && clock < automaticFocusUntil;
        float rate = requested && !focusExhausted ? 0.18f : automaticFocus ? 0.30f : 1;
        simulationRate = Mathf.Lerp(simulationRate, rate, 1 - Mathf.Exp(-delta * (automaticFocus ? 15 : 7.5f)));
    }

    private void TriggerAutomaticFocus(float duration) =>
        automaticFocusUntil = Mathf.Max(automaticFocusUntil, clock + duration);

    private void MovePlayer(float delta)
    {
        if (cinematic || driving != null) return;
        bool active = GameplayInputAvailable;
        Vector2 input = active ? GameControls.Movement() : Vector2.Zero;
        var heading = new Basis(Vector3.Up, yaw);
        Vector3 move = heading.X * input.X + heading.Z * input.Y;
        bool sprint = active && Input.IsActionPressed(GameControls.Sprint);
        Vector3 targetVelocity = move * (sprint ? 8.5f : 5.05f);
        walkVelocity = walkVelocity.MoveToward(targetVelocity, delta * (onGround ? 29 : 11));
        float beforeJump = verticalSpeed;
        if (jumpRequested && onGround)
        {
            verticalSpeed = 5.8f;
            onGround = false;
        }
        jumpRequested = false;
        verticalSpeed = Mathf.Max(-28, verticalSpeed - 18.5f * delta);

        Vector3 previous = feet;
        SlidePlayer(walkVelocity * delta, active ? delta : 0);
        bool touchedFloor = SlidePlayer(Vector3.Up * (verticalSpeed * delta));
        if (verticalSpeed <= 0 && !touchedFloor && FindSurface(Vector3.Down, 0.095f, out float floor, out Vector3 normal, out _, out _)
            && normal.Y >= 0.62f)
        {
            feet += Vector3.Down * Mathf.Max(floor - CollisionSkin, 0);
            touchedFloor = true;
        }
        if (touchedFloor)
        {
            if (!onGround && beforeJump < -3.2f) audio?.Step(feet, landed: true, simulationRate);
            verticalSpeed = 0;
        }
        onGround = touchedFloor;
        Vector3 offset = feet - previous;
        speed = new Vector2(offset.X, offset.Z).Length() / delta;
        if (onGround && speed > 0.3f)
        {
            float previousPhase = bobPhase;
            bobPhase += speed * delta * 2.5f;
            if ((int)(previousPhase / Mathf.Pi) != (int)(bobPhase / Mathf.Pi))
                audio?.Step(feet, landed: false, simulationRate);
        }

        if (feet.Y < -8.5f) ReturnToGate();
    }

    private bool SlidePlayer(Vector3 displacement, float pushDelta = 0)
    {
        bool grounded = false;
        for (int pass = 0; pass < 3 && displacement.LengthSquared() > 0.000001f; pass++)
        {
            float length = displacement.Length();
            Vector3 direction = displacement / length;
            if (!FindSurface(direction, length + CollisionSkin, out float distance, out Vector3 normal,
                    out LooseProp? prop, out Vector3 contact))
            {
                feet += displacement;
                break;
            }

            float travel = Mathf.Clamp(distance - CollisionSkin, 0, length);
            feet += direction * travel;
            if (direction.Y < -0.15f && normal.Y >= 0.62f) grounded = true;
            if (direction.Y > 0.15f && normal.Y < -0.62f) verticalSpeed = 0;
            if (travel >= length) break;
            if (pushDelta > 0 && prop != null && Mathf.Abs(normal.Y) < 0.65f)
            {
                Vector3 push = -(normal with { Y = 0 }).Normalized();
                float closing = (walkVelocity - View(prop.Body.Velocity)).Dot(push);
                float force = Mathf.Clamp(3.2f * closing * (float)prop.Body.Mass, 0, 315);
                prop.Body.ApplyImpulse(Physics(push * force * pushDelta), Physics(contact));
            }
            displacement = (direction * (length - travel)).Slide(normal);
        }
        return grounded;
    }

    private bool FindSurface(Vector3 axis, float distance, out float lambda, out Vector3 normal,
        out LooseProp? prop, out Vector3 contact)
    {
        JVector direction = Physics(axis);
        bool hit = world.DynamicTree.SweepCastCapsule(CapsuleRadius, CapsuleHalf, JQuaternion.Identity,
            Physics(feet + Vector3.Up * (CapsuleRadius + CapsuleHalf)), direction, distance, PlayerSolid,
            result => JVector.Dot(result.Normal, direction) > 0.045f, out var proxy, out _, out JVector point,
            out JVector inward, out lambda);
        normal = -View(inward);
        prop = (proxy as RigidBodyShape)?.RigidBody.Tag as LooseProp;
        contact = View(point);
        return hit;
    }

    private void ReturnToGate()
    {
        StopDriving();
        PlacePlayer(YardCheckpoint, resetLook: true);
        status = "Recovered at Gate 04";
        PostNotice(status);
    }

    private void PresentPlayer(float delta)
    {
        smoothFeet = smoothFeet.Lerp(feet, 1 - Mathf.Exp(-delta * 28));
        lensKick *= Mathf.Exp(-delta * 12);
        lensRoll *= Mathf.Exp(-delta * 15);
        hitFlash = Mathf.MoveToward(hitFlash, 0, delta * 4.4f);
        float stride = onGround ? Mathf.Clamp(speed / 7, 0, 1) : 0;
        float rise = Mathf.Sin(bobPhase * 2) * 0.028f * stride;
        cameraPose.Origin = smoothFeet + Vector3.Up * (EyeHeight + rise);
        cameraPose.Basis = RecoilingAim();
        weapon?.Present(clock, clock - recoilAt, reloadAt - clock, reloading, bobPhase, stride,
            1 - simulationRate, (clock - grenadeThrownAt) / GrenadeThrowRecovery);
    }

    private Basis RecoilingAim() => Basis.FromEuler(new Vector3(pitch + lensKick, yaw, lensRoll));

    private void UpdateWeapon()
    {
        if (clock >= pumpAt)
        {
            pumpAt = float.PositiveInfinity;
            weapon?.Cycle(clock);
            audio?.Pump();
            casingAt = clock + 0.30f;
        }
        if (clock >= casingAt)
        {
            casingAt = float.PositiveInfinity;
            audio?.Casing(feet + cameraPose.Basis.X * 0.77f - cameraPose.Basis.Z * 0.46f, simulationRate);
        }
        if (reloading && clock >= reloadAt)
        {
            shells++;
            audio?.Insert();
            if (shells >= Magazine)
            {
                StopReload();
                status = "Magazine full";
            }
            else reloadAt = clock + 0.53f;
        }

        if (!GameplayInputAvailable || cinematic || driving != null)
            pendingShotUntil = float.NegativeInfinity;
        else if (clock <= pendingShotUntil && clock >= shotAvailable && clock - grenadeThrownAt >= GrenadeThrowRecovery)
        {
            pendingShotUntil = float.NegativeInfinity;
            Shoot();
        }
    }

    private void RequestShot()
    {
        if (cinematic || driving != null) return;
        float ready = Mathf.Max(shotAvailable, grenadeThrownAt + GrenadeThrowRecovery);
        if (ready <= clock)
        {
            pendingShotUntil = float.NegativeInfinity;
            Shoot();
        }
        else if (ready - clock <= 0.14f) pendingShotUntil = clock + 0.14f;
    }

    private void BeginReload()
    {
        if (reloading || shells >= Magazine || cinematic || driving != null) return;
        reloading = true;
        reloadAt = Mathf.Max(shotAvailable, clock) + 0.39f;
        status = "Loading shells";
    }

    private void StopReload()
    {
        reloading = false;
        reloadAt = float.PositiveInfinity;
    }

    private void Shoot()
    {
        if (cinematic || driving != null || clock < shotAvailable || clock - grenadeThrownAt < GrenadeThrowRecovery) return;
        if (shells == 0)
        {
            if (!reloading) audio?.Empty();
            BeginReload();
            return;
        }

        StopReload();
        shells--;
        recoilAt = clock;
        shotAvailable = clock + 0.62f;
        pumpAt = clock + 0.24f;
        lensKick = Mathf.Min(lensKick + 0.136f, 0.16f);
        lensRoll = shells % 2 == 0 ? -0.027f : 0.027f;
        shake = Mathf.Max(shake, 0.40f);
        audio?.Shot(simulationRate);
        Vector3 origin = cameraPose.Origin;
        Basis aim = cameraPose.Basis;
        Vector3 direction = -aim.Z;
        Hit? primary = Ray(origin, direction, BlastRange, includeCloth: true);
        Vector3 muzzle = origin + aim.X * 0.31f - aim.Y * 0.25f +
            direction * (primary is Hit obstacle ? Mathf.Clamp(origin.DistanceTo(obstacle.Point) - 0.18f, 0.18f, 1.40f) : 1.40f);
        effects?.Muzzle(muzzle, direction);
        var contacts = new Dictionary<object, PelletHit>(ReferenceEqualityComparer.Instance);
        Collect(primary, direction, center: true);
        float spread = Mathf.Lerp(0.036f, 0.061f, simulationRate);
        foreach (Vector2 pellet in PelletSpread)
        {
            Vector3 ray = (direction + (aim.X * pellet.X + aim.Y * pellet.Y) * spread).Normalized();
            Collect(Ray(origin, ray, BlastRange, includeCloth: true), ray, center: false);
        }

        status = "Clear lane";
        PelletHit? main = null;
        (bool interactive, bool center, int count) priority = default;
        foreach (PelletHit hit in contacts.Values)
        {
            var rank = (hit.Impact.Fixed == null, hit.Center, hit.Count);
            if (hit.Impact.Cloth == null && (main == null || rank.CompareTo(priority) > 0))
            {
                main = hit;
                priority = rank;
            }
        }
        foreach (PelletHit hit in contacts.Values)
        {
            // Compound shapes and adjacent chain links share one impact for each shell.
            bool direct = hit == main;
            float share = direct ? 1 : Mathf.Min(0.90f, 0.32f + hit.Count * 0.085f);
            ApplyPelletHit(hit, origin, share, direct || main == null);
        }

        void Collect(Hit? trace, Vector3 ray, bool center)
        {
            if (trace is Hit { Cloth: { } cloth } fabric)
            {
                Record(cloth.SoftBody, fabric, ray, center);
                trace = Ray(origin, ray, BlastRange);
            }
            if (trace is not Hit impact) return;
            object subject = impact switch
            {
                { Chain: { } chain } => chain.Chain,
                { Sentry: { } sentry } => sentry.Owner,
                { Target: { } piece } => piece,
                { Prop: { } prop } => prop,
                { Vehicle: { } truck } => truck,
                _ => impact.Fixed!
            };
            Record(subject, impact, ray, center);
        }

        void Record(object subject, Hit impact, Vector3 ray, bool center)
        {
            contacts[subject] = contacts.TryGetValue(subject, out PelletHit first)
                ? first with { Count = first.Count + 1 } : new PelletHit(impact, ray, 1, center);
        }
    }

    private void ApplyPelletHit(PelletHit hit, Vector3 origin, float share, bool primary)
    {
        Hit strike = hit.Impact;
        Vector3 direction = hit.Direction;
        float pressure = 1 - Mathf.SmoothStep(0, 1, (origin.DistanceTo(strike.Point) - 2.4f) / 28);
        if (strike.Cloth is { } cloth)
        {
            float force = hit.Center ? 1 : share;
            HitCloth(cloth, strike.Point, direction, pressure, force);
            effects?.ShotImpact(strike.Point, strike.Normal, timber.Dust, pressure * force * 0.35f, "Curtain");
            if (primary) status = strike.Label;
            return;
        }
        if (strike.Chain is { } link)
        {
            HitChain(link, strike.Point, direction, pressure, Mathf.Max(share, 0.65f));
            effects?.ShotImpact(strike.Point, strike.Normal, steel.Dust, pressure * 0.65f, steel.Name);
            audio?.ChainRattle(strike.Point, 7, simulationRate);
            link.Chain.NextRattle = clock + 0.10f;
            if (primary) status = link.Chain.Name;
            return;
        }
        if (strike.Sentry is GuardPart actor)
        {
            bool wasAlive = actor.Owner.Alive;
            float launch = Mathf.Lerp(2.75f, 6.7f, pressure);
            Vector3 push = direction * launch + Vector3.Up * Mathf.Lerp(0.35f, 1.38f, pressure);
            HitSentry(actor, strike.Point, push * share, Mathf.Max(0.12f, pressure * share),
                Mathf.Lerp(15, 36, pressure) * share);
            TriggerAutomaticFocus(0.42f);
            hitFlash = 1;
            if (primary && !runComplete) status = wasAlive && !actor.Owner.IsBoss
                ? $"{actor.Owner.Label} down" : strike.Label;
            return;
        }
        Stock material = strike.Target?.Stock ?? strike.Fixed?.Stock ?? strike.Prop?.Stock ?? steel;
        if (strike.Target is not Piece target)
        {
            if ((strike.Prop?.Visual ?? strike.Fixed?.Visual) is { } surface)
                effects?.Scar(surface, strike.Point, strike.Normal, material.Dust, pressure);
            bool smallImpact = strike.Prop is { Propane: not null } or { Body.Mass: < 1.1f };
            float impactPressure = pressure * share * (smallImpact ? 0.42f : 1);
            effects?.ShotImpact(strike.Point, strike.Normal, material.Dust, impactPressure, material.Name);
            if (primary) audio?.SurfaceImpact(strike.Point, material.Name, simulationRate);
            if (strike.Prop is { } prop)
            {
                float strength = Mathf.Min(Mathf.Lerp(3.5f, 25, pressure), (float)prop.Body.Mass * 13);
                Vector3 impulse = (direction + Vector3.Up * 0.14f) * (strength * share);
                prop.Body.ApplyImpulse(Physics(impulse), Physics(strike.Point));
                IgnitePropane(prop);
            }
            if (primary) status = strike.Vehicle?.Name ?? strike.Prop?.Propane?.Label ?? strike.Prop?.Name ?? strike.Fixed!.Name;
            if (strike.Prop != null) hitFlash = Mathf.Max(hitFlash, 0.52f);
            return;
        }

        float energy = Mathf.Lerp(10.5f, 33, pressure);
        float kick = Mathf.Lerp(6.4f, 24.0f, pressure);
        if (primary) status = target.Name;
        Vector3 pushPiece = (direction * kick + Vector3.Up * (2.4f * pressure)) * share;
        bool canFracture = ImpactFromShot(target, strike.Point, pushPiece, energy * share);
        if (canFracture) hitFlash = 1;
        effects?.ShotImpact(strike.Point, strike.Normal, material.Dust,
            pressure * share * (canFracture ? 1 : 0.24f), material.Name);
        if (!canFracture)
        {
            if (material != glass)
                effects?.Scar(target.Visual, strike.Point, strike.Normal, material.Dust, pressure);
            if (primary) audio?.SurfaceImpact(strike.Point, material.Name, simulationRate);
            if (primary && target.Anchored && ShotHeft(target) > 0.75f) heavyShotAt = clock;
        }
    }

    private static float ShotHeft(Piece piece) => Mathf.SmoothStep(0, 1,
        (piece.Volume * piece.Stock.Density - 1.05f) / 2.25f);

    private bool ImpactFromShot(Piece piece, Vector3 point, Vector3 kick, float energy)
    {
        float heft = ShotHeft(piece);
        // Glass can shatter across a broad pane; heft still limits its launch speed.
        if (piece.Stock != glass) energy *= Mathf.Lerp(1, 0.10f, heft);
        bool mayFracture = CanFracture(piece, energy);
        kick *= Mathf.Lerp(1, 0.12f, heft);
        if (mayFracture && !piece.Queued) Enqueue(piece, point, kick, energy);
        else NudgePiece(piece, point, kick);
        return mayFracture;
    }

    private static Vector2[] BuildPelletSpread()
    {
        const int perRing = 8;
        ReadOnlySpan<float> radii = [0.18f, 0.42f, 0.93f];
        var pattern = new Vector2[radii.Length * perRing];
        for (int ring = 0; ring < radii.Length; ring++)
        for (int pellet = 0; pellet < perRing; pellet++)
        {
            float angle = (pellet + 0.5f * (ring % 2)) * (Mathf.Tau / perRing);
            pattern[ring * perRing + pellet] = Vector2.FromAngle(angle) * radii[ring];
        }
        return pattern;
    }

    private void RunRangeShowcase()
    {
        if (scriptedStage == 0 && clock >= 1.75f)
        {
            cinematic = false;
            PlacePlayer(new Vector3(1.56f, YardCheckpoint.Y, 14.95f), resetLook: true);
            scriptedStage++;
        }
        if (scriptedStage == 1 && clock >= 2.15f)
        {
            slow = true;
            scriptedStage++;
        }
        if (scriptedStage == 2 && clock >= 2.65f)
        {
            Shoot();
            scriptedStage++;
        }
        if (scriptedStage == 3 && clock >= 3.50f)
        {
            LookAtTarget(CrateCargo, 0.21f);
            if (clock >= 3.98f)
            {
                Shoot();
                scriptedStage++;
            }
        }
        if (scriptedStage == 4 && clock >= 4.72f)
        {
            LookAtTarget(InspectionCargo, 0.18f);
            if (clock >= 5.25f)
            {
                Shoot();
                scriptedStage++;
            }
        }
        if (scriptedStage == 5 && clock >= 6.05f)
        {
            slow = false;
            BeginReload();
            scriptedStage++;
        }
        if (scriptedStage == 6 && clock >= 7.20f)
        {
            cinematic = true;
            StartCollapse();
            scriptedStage++;
        }
    }

    private void LookAtTarget(string title, float weight)
    {
        Piece? piece = pieces.FirstOrDefault(piece => piece.RangeTarget && piece.Name == title);
        if (piece == null) return;
        cameraPose = cameraPose.InterpolateWith(cameraPose.LookingAt(View(piece.Body.Position), Vector3.Up), weight);
        ReadCameraAngles();
    }
}
