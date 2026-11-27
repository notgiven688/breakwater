using Godot;
using Jitter2;
using Jitter2.Collision;
using Jitter2.Collision.Shapes;
using Jitter2.Dynamics;
using Jitter2.LinearMath;
using Jitter2.SoftBodies;
using PhysicsThreads = Jitter2.Parallelization.ThreadPool;

namespace FaultlineDemo;

public partial class Faultline : Node3D
{
    private const int DebrisLimit = 720;
    private const int FracturesPerTick = 3;
    private const int Generations = 3;
    private const float MaxRayDistance = 180;

    private static readonly Color Amber = new("#ffb65c");

    private sealed record Stock(string Name, Material Skin, Material Cut, Color Dust,
        float Density, float Toughness, int CellCount);

    private sealed class Piece
    {
        public required RigidBody Body;
        public required Hull Shape;
        public required Stock Stock;
        public required MeshInstance3D Visual;
        public Node3D? BuiltInLighting;
        public required string Name;
        public required float Volume;
        public readonly List<Piece> Dependents = [];
        public int Supports, MinimumSupports, Index, Generation;
        public bool Anchored, Original, Removed, Queued, WasActive, RangeTarget;
        public float ArmedAt;
        public LinkedListNode<Piece>? DebrisEntry;
    }

    private readonly record struct Impact(Piece Target, Vector3 Point, Vector3 Kick, float Energy);
    private readonly record struct Hit(Piece? Target, Scenery? Fixed, Vector3 Point, Vector3 Normal,
        GuardPart? Sentry = null, Truck? Vehicle = null, LooseProp? Prop = null, SoftBodyShape? Cloth = null,
        ChainLink? Chain = null)
    {
        public string Label => this switch
        {
            { Sentry.Owner: { Alive: true } guard } => guard.Label,
            { Sentry.Owner.IsBoss: true } => "Colossus wreckage",
            { Sentry.Owner: { } guard } => $"{guard.Label} · Ragdoll",
            { Target: { } part } => $"{part.Name} · {part.Stock.Name}",
            { Vehicle: { } truck } => truck.Name,
            { Prop.Propane: { } bottle } => bottle.Label,
            { Prop: { } prop } => $"{prop.Name} · Movable",
            { Cloth.SoftBody: CargoNet } => "Cargo net",
            { Cloth: not null } => "Service curtain",
            { Chain: { } link } => link.Chain.Name,
            _ => $"{Fixed!.Name} · Fixed"
        };
    }

    private readonly List<Piece> pieces = [];
    private readonly LinkedList<Piece> debris = [];
    private readonly Queue<Piece> unsupported = [];
    private readonly PriorityQueue<Impact, float> impacts = new();
    private readonly RandomNumberGenerator fractureRandom = new();
    private World world = null!;
    private Node3D construction = null!;
    private Camera3D camera = null!;
    private DepotMotionBlur? motionBlur;
    private float motionBlurStrength = DepotMotionBlur.DefaultStrength;
    private StatusDisplay? hud;
    private PhysicsTimingGraph? timingGraph;
    private ArenaEffects? effects;
    private DepotAudio? audio;
    private ShaderMaterial? focusTint;
    private Stock concrete = null!, steel = null!, glass = null!;
    private Piece? collapseRoot, smokeTarget;
    private Scenery customsFloor = null!;
    private float clock, shake, presentationTime;
    private double runElapsed;
    private bool runComplete;
    private int originalTotal, intact, liveDebris, fractures, originalFractures, totalShards, released, deepestGeneration;
    private bool cinematic, slow, collapseSpent, wipeSpent, smoke, showcase, rangeShowcase, captureStarted, quitting;
    private string? capturePath;
    private double captureTime = 0.8;
    private int smokePhase;
    private bool smokeJumped;
    private bool showPhysicsTimings, startOnTreeTimings;
    private Vector3 smokeSentryPelvis;
    private float showcaseAt;
    private string status = "All sectors intact";
    private string? gameplayNotice;
    private float noticeUntil;
    private Transform3D cameraPose;
    private float yaw, pitch, orbit;

    public override void _Ready()
    {
        foreach (string argument in OS.GetCmdlineUserArgs())
        {
            if (argument == "--smoke-test") smoke = true;
            else if (argument == "--truck-smoke-test") smoke = truckSmoke = true;
            else if (argument == "--grenade-smoke-test") smoke = grenadeSmoke = true;
            else if (argument == "--boss-smoke-test") smoke = bossSmoke = true;
            else if (argument == "--showcase") showcase = true;
            else if (argument == "--range-showcase") rangeShowcase = true;
            else if (argument == "--yard-showcase") yardShowcase = true;
            else if (argument == "--mannequin-showcase") mannequinShowcase = true;
            else if (argument == "--truck-showcase") truckShowcase = true;
            else if (argument == "--grenade-showcase") grenadeShowcase = true;
            else if (argument == "--curtain-showcase") curtainShowcase = true;
            else if (argument == "--curtain-smoke-test") smoke = curtainSmoke = true;
            else if (argument == "--menu-showcase") menuShowcase = true;
            else if (argument == "--settings-showcase") settingsShowcase = true;
            else if (argument == "--physics-timings") showPhysicsTimings = true;
            else if (argument == "--physics-timings=tree") showPhysicsTimings = startOnTreeTimings = true;
            else if (argument.StartsWith("--capture=", StringComparison.Ordinal)) capturePath = argument[10..];
            else if (argument.StartsWith("--capture-time=", StringComparison.Ordinal) &&
                double.TryParse(argument[15..], System.Globalization.CultureInfo.InvariantCulture, out double time))
                captureTime = Math.Max(0, time);
        }
        PhysicsThreads.Instance.ChangeThreadCount(Math.Clamp(System.Environment.ProcessorCount / 2, 1, 8));
        world = new World { SubstepCount = 2, SolverIterations = (8, 3) };
        world.BroadPhaseFilter = new DepotCollisionFilter(world, sentryFilter);
        world.DynamicTree.Filter = DepotPairFilter;
        CreatePresentation();
        ResetArena();
        SetUpWelcome();
        if (welcome is not { Visible: true }) audio?.StartMusic();
        GetTree().AutoAcceptQuit = false;

        // Set the native title after Godot's startup window updates add the editor build suffix.
        Callable.From(() => DisplayServer.WindowSetTitle(GetWindow().Title)).CallDeferred();
    }

    public override void _ExitTree()
    {
        motionBlur?.Release();
        ReleaseSentryTextures();
        if (world == null) return;
        ClearCurtain();
        ClearCargoNet();
        world.Dispose();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest && IsInsideTree()) Shutdown();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        presentationTime += dt;
        RenderingServer.GlobalShaderParameterSet("presentation_time", presentationTime);
        if (welcome is { Visible: true })
        {
            UpdateWelcome(dt);
            return;
        }
        if (CurtainCloseup)
        {
            cameraPose = CurtainDetailCamera();
        }
        else if (cinematic)
        {
            if (yardSurvey)
            {
                cameraPose = SurveyCamera(dt);
            }
            else if (rangeShowcase && scriptedStage == 0)
            {
                Vector3 eye = new(-2.58f + clock * 0.68f, 1.77f + clock * 0.12f, -11.13f - clock * 0.88f);
                cameraPose = new Transform3D(Basis.Identity, eye).LookingAt(new Vector3(2.55f, 3.36f, -40), Vector3.Up);
            }
            else
            {
                orbit += dt * 0.18f;
                Vector3 eye = new(CameraHome.X + Mathf.Sin(orbit) * 4.7f, CameraHome.Y + Mathf.Sin(orbit * 0.7f) * 0.72f,
                    CameraHome.Z - (1 - Mathf.Cos(orbit)) * 3.6f);
                cameraPose = new Transform3D(Basis.Identity, eye).LookingAt(DepotCenter, Vector3.Up);
            }
        }
        else if (driving != null) PresentTruckCamera(dt);
        else PresentPlayer(dt);
        weapon?.SetVisible(!cinematic && !CurtainCloseup && driving == null);
        float fov = cinematic || CurtainCloseup ? 61 : Mathf.Lerp(67, 74, simulationRate);
        if (driving != null) fov = Mathf.Lerp(67, 77, Mathf.Clamp(Mathf.Abs(driving.ForwardSpeed) / 16, 0, 1));
        camera.Fov = Mathf.Lerp(camera.Fov, fov,
            1 - Mathf.Exp(-dt * 9));
        shake = Mathf.MoveToward(shake, 0, dt * 1.45f);
        camera.Transform = cameraPose;
        if (shake > 0)
        {
            float kick = shake * Mathf.Clamp(36 / camera.Position.Length(), 0.26f, 1);
            camera.Position += new Vector3(Mathf.Sin(clock * 97), Mathf.Sin(clock * 71), 0) *
                ((cinematic ? 0.26f : 0.066f) * kick);
        }
        motionBlur?.Update(camera, dt, simulationRate, motionBlurStrength);

        MotionTrails? motion = effects?.Motion;
        motion?.BeginFrame(dt, camera, simulationRate);
        foreach (Piece piece in pieces)
        {
            if (piece.Anchored) continue;
            bool active = piece.Body.IsActive;
            if (active || piece.WasActive) Sync(piece);
            if (active) motion?.Track(piece.Body, piece.Original ? 12f : 8.3f);
            piece.WasActive = active;
        }
        PresentSentries();
        PresentTrucks(dt);
        PresentGrenades();
        PresentChains();
        PresentCurtain();
        PresentCargoNet();
        PresentLooseProps();
        motion?.DrawTrails();
        weather?.Animate(dt, simulationRate);
        effects?.Animate(dt * Mathf.Max(0.28f, simulationRate), camera.Position, weather?.Wind ?? Vector3.Zero);
        RefreshReflections();
        audio?.Advance(dt, camera.Position, simulationRate, guards.Exists(static guard => guard.Alive && guard.Chasing));
        focusTint?.SetShaderParameter("amount", cinematic ? 0.0f : 1 - simulationRate);
        if (hud != null)
        {
            hud.Visible = !CurtainCloseup;
            var hit = cinematic || driving != null ? null : Aim();
            string? nearbyTruck = cinematic ? null : NearbyTruck()?.Name;
            string? target = hit is { Vehicle: { } truck } && truck.Name == nearbyTruck ? null : hit?.Label;
            hud.Update(intact, originalTotal, liveDebris, fractures, status, target, cinematic,
                capturePath == null && !bossWhiteout.Visible && !GameplayInputAvailable,
                shells, Magazine, focus, simulationRate, reloading, hitFlash,
                rangeShowcase && scriptedStage == 0, cinematic && yardSurvey, HudLocation(),
                standingGuards, guards.Count - (bossGuard == null ? 0 : 1), driving?.Name, driving?.ForwardSpeed ?? 0, nearbyTruck,
                grenadeCount, clock - heavyShotAt < 1.35f, padPrompts,
                clock < noticeUntil ? gameplayNotice : null, runElapsed, runComplete);
            hud.UpdateBoss(bossGuard is { } boss ? boss.Health / BossMaxHealth : null, dt);
        }

        if (!captureStarted && capturePath != null && clock >= captureTime)
        {
            captureStarted = true;
            SaveCapture();
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (welcome is { Visible: true }) return;
        float dt = (float)delta;
        clock += dt;
        if (!runComplete) runElapsed += delta;
        UpdateGamepadLook(dt);
        UpdateTime(dt);
        if (grenadeCount > 0 && GameplayInputAvailable && Input.IsActionPressed(GameControls.Grenade)) ThrowGrenade();
        UpdateWeapon();
        if (showcase) RunShowcase();
        if (rangeShowcase) RunRangeShowcase();
        if (yardShowcase) RunYardShowcase();
        if (mannequinShowcase) RunMannequinShowcase();
        if (truckShowcase) RunTruckShowcase();
        if (grenadeShowcase) RunGrenadeShowcase();
        if (curtainShowcase) RunCurtainShowcase(dt);
        if (truckSmoke) RunTruckSmoke();
        else if (grenadeSmoke) RunGrenadeSmoke();
        else if (curtainSmoke) RunCurtainSmoke(dt);
        else if (bossSmoke) RunBossSmoke();
        else if (smoke) RunSmoke();
        for (int index = 0; index < FracturesPerTick && impacts.TryPeek(out _, out float due) && due <= clock; index++)
        {
            Impact impact = impacts.Dequeue();
            impact.Target.Queued = false;
            if (!impact.Target.Removed) Break(impact);
        }
        for (int index = 0; index < 9 && unsupported.Count > 0; index++)
        {
            Piece piece = unsupported.Dequeue();
            if (!piece.Removed && piece.Anchored) Release(piece);
        }

        float simulationStep = dt * simulationRate;
        MoveSentries(simulationStep);
        MoveTrucks(simulationStep);
        MoveClothInteractor();
        UpdateLoosePropDamping();
        AdvancePropane(simulationStep);
        foreach (Grenade grenade in grenades) grenade.ApproachVelocity = View(grenade.Body.Velocity);
        world.Step(simulationStep, true);
        if (timingGraph is { Visible: true }) timingGraph.Record(world.DebugTimings, world.DynamicTree.DebugTimings);
        FinishTruckStep();
        AdvanceGrenades(simulationStep);
        RattleChains();
        audio?.EndPhysicsFrame(dt, simulationRate);
        MovePlayer(dt * Mathf.Lerp(0.74f, 1.0f, simulationRate));
        TrySpawnBoss();
        CullSentries();
        CullLooseProps();

        for (int index = pieces.Count - 1; index >= 0; index--)
        {
            Piece piece = pieces[index];
            if (piece.Anchored) continue;
            if (piece.Body.Position.Y < -32) Remove(piece);
        }
    }

    private void SetPhysicsTimings(bool visible)
    {
        showPhysicsTimings = visible;
        if (timingGraph == null) return;
        timingGraph.Visible = visible && welcome is not { Visible: true };
        if (!visible) timingGraph.ResetHistory();
    }

    private void PostNotice(string text, float duration = 2.1f)
    {
        gameplayNotice = text;
        noticeUntil = clock + duration;
    }

    private Hit? Aim() => Ray(cameraPose.Origin, -cameraPose.Basis.Z, MaxRayDistance, includeCloth: true);

    private Hit? Ray(Vector3 start, Vector3 ray, float range, bool includeCloth = false)
    {
        if (!world.DynamicTree.RayCast(Physics(start), Physics(ray), range,
            includeCloth ? static proxy => proxy is SoftBodyShape || RigidTarget(proxy) : RigidTarget, null,
            out var proxy, out JVector normal, out float distance)) return null;
        Vector3 surfaceNormal = View(normal);
        Vector3 point = start + ray * distance;
        if (surfaceNormal.IsZeroApprox()) surfaceNormal = -ray;
        if (proxy is SoftBodyShape cloth) return new Hit(null, null, point, surfaceNormal, Cloth: cloth);
        if (proxy is not RigidBodyShape shape) return null;
        return shape.RigidBody.Tag switch
        {
            Piece { Removed: false } piece => new Hit(piece, null, point, surfaceNormal),
            Scenery scenery => new Hit(null, scenery, point, surfaceNormal),
            LooseProp prop => new Hit(null, null, point, surfaceNormal, Prop: prop),
            GuardPart actor => new Hit(null, null, point, surfaceNormal, actor),
            Truck truck => new Hit(null, null, point, surfaceNormal, Vehicle: truck),
            ChainLink link => new Hit(null, null, point, surfaceNormal, Chain: link),
            _ => null
        };

        static bool RigidTarget(IDynamicTreeProxy proxy) =>
            proxy is RigidBodyShape { RigidBody.Tag: not (Grenade or ClothInteractor) };
    }

    private void Wave(Vector3 center, float radius, float energyAmount, float cameraShake = 0.78f)
    {
        var targets = pieces.Where(piece => !piece.Removed && clock >= piece.ArmedAt)
            .Select(piece => (Target: piece, Distance: View(piece.Body.Position).DistanceTo(center)))
            .Where(entry => entry.Distance < radius)
            .OrderBy(entry => entry.Distance).Take(34).ToArray();
        foreach (var entry in targets)
        {
            Vector3 vector = View(entry.Target.Body.Position) - center;
            float strength = 1 - entry.Distance / radius;
            Vector3 kick = (vector.Normalized() + Vector3.Up * 0.38f) * (5 + strength * 12);
            Enqueue(entry.Target, center, kick, energyAmount * (0.28f + strength * 0.72f), entry.Distance * 0.017f);
        }
        foreach (LooseProp prop in looseProps)
        {
            Vector3 offset = View(prop.Body.Position) - center;
            float distance = offset.Length();
            if (distance >= radius) continue;
            Vector3 push = (offset.Normalized() + Vector3.Up * 0.38f) * (7.5f * (1 - distance / radius));
            prop.Body.ApplyImpulse(Physics(push * Mathf.Min((float)prop.Body.Mass, 10)));
        }
        effects?.Burst(center, Vector3.Up, Amber, radius * 0.36f, true);
        shake = Mathf.Max(shake, cameraShake);
    }

    private void StartCollapse()
    {
        if (collapseSpent) return;
        collapseSpent = true;
        status = "Overhead cargo release";
        if (collapseRoot is { Removed: false })
        {
            Vector3 joint = View(collapseRoot.Body.Position) + new Vector3(0.6f, -0.18f, 0.2f);
            Enqueue(collapseRoot, joint, Vector3.Down * 5.5f, 24);
            effects?.Fracture(joint, Vector3.Down * 5.5f, new Color("#938577"), 2.6f, true, "Steel");
            effects?.Sparks(joint);
        }
        for (int index = 0; index < hoistParts.Count; index++)
        {
            Piece piece = hoistParts[index];
            Enqueue(piece, View(piece.Body.Position), Vector3.Down * 6 + Vector3.Forward * 2, 18,
                0.38f + 0.17f * index);
        }
        Wave(new Vector3(-6.8f, 1.35f, 2.7f), 5.2f, 19);
        audio?.Cascade(new Vector3(-1.4f, 3.6f, 2.8f));
    }

    private void StartWipe()
    {
        if (wipeSpent) return;
        wipeSpent = collapseSpent = true;
        status = "Total demolition initiated";
        foreach (Piece piece in pieces)
        {
            if (!piece.Original) continue;
            Vector3 point = View(piece.Body.Position);
            Vector3 outwards = new Vector3(point.X, 0, point.Z).Normalized();
            Enqueue(piece, point, outwards * 11 + Vector3.Up * 5, 24, point.Length() * 0.023f);
        }
        effects?.Burst(new Vector3(0, 0.45f, 0), Vector3.Up, Amber, 8.5f, true);
        audio?.Cascade(new Vector3(0, 2, 0));
        shake = 1.0f;
    }

    private void Enqueue(Piece target, Vector3 point, Vector3 kick, float energyAmount, float delay = 0)
    {
        if (target.Removed || target.Queued) return;
        target.Queued = true;
        impacts.Enqueue(new Impact(target, point, kick, energyAmount), clock + delay);
    }

    private void Break(Impact hit)
    {
        Piece parent = hit.Target;
        if (!CanFracture(parent, hit.Energy))
        {
            NudgePiece(parent, hit.Point, hit.Kick);
            return;
        }

        Vector3 position = View(parent.Body.Position);
        Basis basis = new(View(parent.Body.Orientation));
        Vector3 localImpact = basis.Transposed() * (hit.Point - position);
        Vector3 velocity = View(parent.Body.Velocity);
        Vector3 spin = View(parent.Body.AngularVelocity);
        int count = parent.Generation == 0 ? parent.Stock.CellCount : parent.Volume > 0.26f ? 5 : 4;
        List<Hull.Cell> cells = parent.Shape.Fracture(localImpact, count, fractureRandom);
        var pending = new List<(Hull.Cell Cell, PointCloudShape Shape)>();
        foreach (Hull.Cell cell in cells)
        {
            try
            {
                PointCloudShape shape = ShapeFor(cell.Shape);
                shape.CalculateMassInertia(out JSymmetricMatrix inertia, out _, out _);
                if (JSymmetricMatrix.Inverse(inertia, out _))
                    pending.Add((cell, shape));
            }
            catch (InvalidOperationException)
            {
                continue;
            }
        }
        if (pending.Count < 2)
        {
            NudgePiece(parent, hit.Point, hit.Kick);
            return;
        }

        Remove(parent);
        fractures++;
        if (parent.Original) originalFractures++;
        if (!runComplete) status = $"{parent.Name} fractured";
        float effectScale = Mathf.Clamp(Mathf.Pow(parent.Volume, 1.0f / 3.0f), 0.3f, 4);
        effects?.Fracture(position + (hit.Point - position).LimitLength(effectScale), hit.Kick,
            parent.Stock.Dust, effectScale, parent.Original, parent.Stock.Name);
        if (parent.Generation == 0)
        {
            audio?.Fracture(position, parent.Stock.Name, effectScale, simulationRate);
            if (parent.Name is "Strip light" or "Caged dock light" or "Service cabinet" or "Shutter controls")
                effects?.Sparks(position);
        }
        shake = Mathf.Max(shake, Mathf.Min(0.52f, effectScale * 0.18f));

        foreach (var (cell, shape) in pending)
        {
            MakeDebrisRoom();
            Vector3 offset = basis * cell.Center;
            Piece shard = AddPiece(parent.Name, cell.Shape, shape, parent.Stock,
                position + offset, basis.GetRotationQuaternion(), false, parent.Generation + 1, cell.Volume);
            Vector3 radial = (basis * (cell.Center - localImpact)).Normalized();
            Vector3 kick = hit.Kick * (0.33f + fractureRandom.Randf() * 0.31f) +
                radial * Mathf.Min(5.3f, hit.Energy * 0.21f);
            shard.Body.Velocity = Physics((velocity + spin.Cross(offset) + kick).LimitLength(42));
            shard.Body.AngularVelocity = Physics((spin + RandomDirection(fractureRandom) *
                fractureRandom.RandfRange(1.1f, 5.5f)).LimitLength(21));
        }
    }

    private static bool CanFracture(Piece piece, float energy) =>
        piece.Generation < Generations && (piece.Original || piece.Volume >= 0.016f) && energy >= piece.Stock.Toughness;

    private static void NudgePiece(Piece piece, Vector3 point, Vector3 kick)
    {
        if (piece.Anchored) return;
        Vector3 center = View(piece.Body.Position);
        // Queued impacts can outlive the contact point on a moving object.
        Vector3 contact = center + (point - center).LimitLength(0.32f);
        piece.Body.ApplyImpulse(Physics(kick * (float)piece.Body.Mass * 0.55f), Physics(contact));
    }

    private Piece AddPiece(string title, Hull hull, RigidBodyShape shape, Stock stock, Vector3 position,
        Quaternion rotation, bool anchor, int generation, float volume)
    {
        RigidBody body = CreateBody(shape, stock, volume, Physics(position), Physics(rotation), anchor);
        var visual = new MeshInstance3D { Mesh = hull.Mesh(stock.Skin, stock.Cut) };
        construction.AddChild(visual);
        Piece piece = new()
        {
            Name = title, Shape = hull, Stock = stock, Body = body, Visual = visual,
            Anchored = anchor, Original = generation == 0, Generation = generation,
            Volume = volume, Index = pieces.Count, ArmedAt = clock + (generation > 0 ? 0.14f : 0)
        };
        body.Tag = piece;
        body.BeginCollide += Collision;
        pieces.Add(piece);
        Sync(piece);
        if (piece.Original) intact++;
        else
        {
            piece.DebrisEntry = debris.AddLast(piece);
            liveDebris++;
            totalShards++;
            deepestGeneration = Math.Max(deepestGeneration, generation);
        }
        return piece;
    }

    private RigidBody CreateBody(RigidBodyShape shape, Stock stock, float volume,
        JVector position, JQuaternion rotation, bool anchor)
    {
        RigidBody body = world.CreateRigidBody();
        body.Position = position;
        body.Orientation = rotation;
        body.Friction = 0.62f;
        body.Restitution = 0.08f;
        body.AddShape(shape, MassInertiaUpdateMode.Preserve);
        body.SetMassInertia(Mathf.Max(volume * stock.Density, 0.08f));
        if (anchor) body.MotionType = MotionType.Static;
        return body;
    }

    private void Collision(Arbiter arbiter)
    {
        RigidBody body1 = arbiter.Body1, body2 = arbiter.Body2;
        var first = body1.Tag as Piece;
        var second = body2.Tag as Piece;
        if ((first == null || second == null) && audio is not { CanNominateContact: true }) return;
        Vector3 left = View(body1.Position), right = View(body2.Position);
        Vector3 velocity = View(body1.Velocity - body2.Velocity);
        float speed = velocity.Length();
        Vector3 point = left.Lerp(right, 0.5f);
        if (audio is { CanNominateContact: true } && speed > 1.7f)
        {
            Piece? mover = first is { Anchored: false } ? first : null;
            if (second is { Anchored: false } && (mover == null || second.Volume < mover.Volume)) mover = second;
            if (mover is { Volume: >= 0.035f })
            {
                ref readonly ContactData manifold = ref arbiter.Handle.Data;
                Vector3 contact = (manifold.UsageMask & ContactData.MaskContact0) != 0
                    ? left + View(manifold.Contact0.RelativePosition1) : point;
                Vector3 contactVelocity = velocity + View(body1.AngularVelocity).Cross(contact - left) -
                    View(body2.AngularVelocity).Cross(contact - right);
                float strength = contactVelocity.Dot(View(manifold.Normal)) * Mathf.Sqrt(mover.Volume);
                audio.NominateContact(contact, mover.Stock.Name, strength);
            }
        }
        if (speed < 7.5f || first == null || second == null) return;
        Vector3 direction = (left - right).Normalized();
        Strike(first, second, direction);
        Strike(second, first, -direction);

        void Strike(Piece target, Piece collider, Vector3 axis)
        {
            if (target.Generation >= Generations || target.Volume < 0.07f || clock < target.ArmedAt ||
                collider.Volume < (target.Anchored ? 0.34f : 0.09f)) return;
            float power = speed * Mathf.Clamp(collider.Volume / target.Volume, 0.16f, 1.6f);
            if (power < target.Stock.Toughness + target.Generation * 2.7f) return;
            Enqueue(target, point, axis * Mathf.Min(speed * 0.64f, 11), power);
        }
    }

    private void Remove(Piece piece)
    {
        if (piece.Removed) return;
        piece.Removed = true;
        ReflectionGeometryChanged(piece);
        if (piece.Anchored) LoseSupports(piece);
        if (piece.Original) intact--;
        else
        {
            debris.Remove(piece.DebrisEntry!);
            piece.DebrisEntry = null;
            liveDebris--;
        }
        Piece last = pieces[^1];
        pieces[piece.Index] = last;
        last.Index = piece.Index;
        pieces.RemoveAt(pieces.Count - 1);
        piece.Body.BeginCollide -= Collision;
        world.Remove(piece.Body);
        piece.Visual.Hide();
        piece.Visual.QueueFree();
    }

    private void Release(Piece piece)
    {
        if (!piece.Anchored) return;

        piece.Anchored = false;
        ReflectionGeometryChanged(piece);
        if (piece.BuiltInLighting is { } lighting)
        {
            lighting.Hide();
            lighting.QueueFree();
            piece.BuiltInLighting = null;
        }
        piece.ArmedAt = clock + 0.18f;
        // A released beam carries its attached chain until the beam itself fractures.
        piece.Body.MotionType = MotionType.Dynamic;
        piece.Body.AngularVelocity = Physics(RandomDirection(fractureRandom) * 0.45f);
        piece.Body.Velocity = Physics(RandomDirection(fractureRandom) * 0.68f + Vector3.Down * 0.5f);
        released++;
        LoseSupports(piece);
    }

    private void LoseSupports(Piece piece)
    {
        foreach (Piece dependent in piece.Dependents)
        {
            if (dependent.Removed || !dependent.Anchored) continue;
            if (--dependent.Supports == dependent.MinimumSupports - 1) unsupported.Enqueue(dependent);
        }
        piece.Dependents.Clear();
    }

    private void MakeDebrisRoom()
    {
        if (liveDebris >= DebrisLimit) Remove(debris.First!.Value);
    }

    private static void Attach(Piece piece, int minimum, params Piece[] supports)
    {
        piece.Supports = supports.Length;
        piece.MinimumSupports = minimum;
        foreach (Piece support in supports) support.Dependents.Add(piece);
    }

    private void RunShowcase()
    {
        if (clock < showcaseAt) return;
        showcaseAt = float.PositiveInfinity;
        StartCollapse();
    }

    private async void SaveCapture()
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using Image frame = GetViewport().GetTexture().GetImage();
        Error result = frame.SavePng(capturePath!);
        GD.Print($"FAULTLINE capture: {result}");
        Shutdown(result == Error.Ok ? 0 : 1);
    }

    private async void Shutdown(int code = 0)
    {
        if (quitting) return;
        quitting = true;
        CancelBossReset();
        SetPhysicsProcess(false);
        SetProcess(false);
        SetProcessUnhandledInput(false);
        Input.MouseMode = Input.MouseModeEnum.Visible;
        if (!GetTree().Paused && audio is { HasEvents: true })
            await ToSignal(GetTree().CreateTimer(1.18), SceneTreeTimer.SignalName.Timeout);
        effects?.ClearEffects();
        ClearReflectionProbes();
        driving?.Engine?.Stop();
        audio?.Stop();
        await ToSignal(GetTree().CreateTimer(0.12), SceneTreeTimer.SignalName.Timeout);
        GetTree().Quit(code);
    }

    private void RunSmoke()
    {
        if (smokePhase == 0 && clock > 0.12f)
        {
            if (!CheckYardPassage())
            {
                SmokeFailure("The dockyard floor, capsule route, or fixed container check failed.");
                return;
            }
            if (!onGround || Mathf.Abs(feet.Y - YardCheckpoint.Y) > 0.08f || Aim() is not Hit rangeHit ||
                rangeHit.Target != smokeTarget)
            {
                SmokeFailure($"Range spawn missed its deck or first target (grounded={onGround}, feet={feet}).");
                return;
            }
            Vector3 savedFeet = feet;
            SlidePlayer(Vector3.Forward * 25);
            if (feet.Z < 9.60f || feet.Z > 10.06f)
            {
                SmokeFailure($"The player did not reach the customs counter from the gate (feet={feet}).");
                return;
            }
            feet = savedFeet;
            Shoot();
            if (shells != Magazine - 1 || smokeTarget is not { Queued: true })
            {
                SmokeFailure("Shotgun failed to fire or queue the glass target.");
                return;
            }
            BeginReload();
            slow = true;
            jumpRequested = true;
            Vector3 center = new(-11.4f, 0, 11.4f);
            Transform3D savedPose = cameraPose;
            cameraPose = new Transform3D(Basis.Identity, center + Vector3.Up * 2).LookingAt(center, Vector3.Forward);
            if (Aim() is not Hit floorHit || floorHit.Fixed != customsFloor)
            {
                SmokeFailure("Floor ray missed the fixed customs floor.");
                return;
            }
            Wave(floorHit.Point, 6.6f, 18);
            cameraPose = savedPose;
            StartCollapse();
            smokePhase++;
        }
        if (smokePhase == 1 && feet.Y > 0.32f && !onGround) smokeJumped = true;
        if (smokePhase == 1 && clock > 1.28f && slow)
        {
            if (simulationRate > 0.22f || focus >= 0.9f || !smokeTarget!.Removed ||
                shells != Magazine || !smokeJumped)
            {
                SmokeFailure("Jump, bullet time, target progression or shell reload check failed.");
                return;
            }
            slow = false;
            if (!CheckSentryShot())
            {
                SmokeFailure("The moving sentry did not become a 15-body ragdoll when shot.");
                return;
            }
        }
        if (smokePhase == 1 && !slow && clock > 1.28f)
        {
            Piece? shard = pieces.FirstOrDefault(piece => piece.Generation == 1 && piece.Volume > 0.17f &&
                !piece.Removed && !piece.Queued && clock >= piece.ArmedAt);
            if (shard != null)
            {
                Enqueue(shard, View(shard.Body.Position), Vector3.Up * 3, 24);
                smokePhase++;
            }
        }
        if (smokePhase == 2 && clock > 2.2f)
        {
            Transform3D savedPose = cameraPose;
            cameraPose = new Transform3D(Basis.Identity, new Vector3(25.1f, 1.65f, 11.90f))
                .LookingAt(new Vector3(27.57f, 1.65f, 11.90f), Vector3.Up);
            if (Aim()?.Target is not { Name: "Service stanchion", Anchored: true } post)
            {
                SmokeFailure("The maintenance shed's front stanchion could not be targeted.");
                return;
            }
            Shoot();
            cameraPose = savedPose;
            if (!post.Queued)
            {
                SmokeFailure("A close shotgun hit did not queue the maintenance stanchion for fracture.");
                return;
            }
            smokePhase++;
        }
        if (smokePhase <= 3 && clock > 4.8f)
        {
            bool finite = pieces.All(piece => View(piece.Body.Position).IsFinite() && View(piece.Body.Velocity).IsFinite());
            if (!HasSolidCustomsFloor() || fractures < 20 || totalShards < 120 || liveDebris > DebrisLimit ||
                liveDebris != debris.Count ||
                released < 10 || deepestGeneration < 2 || !finite)
            {
                SmokeFailure("Fracture, support release, recursion or debris-budget check failed.");
                return;
            }
            if (smokeGuard?.Remains is not { } bodies ||
                View(bodies[0].Position).DistanceTo(smokeSentryPelvis) < 0.2f ||
                !bodies.All(body => View(body.Position).IsFinite() && View(body.Velocity).IsFinite()))
            {
                SmokeFailure("The sentry ragdoll did not settle into finite motion after impact.");
                return;
            }
            if (Ray(new Vector3(29.1f, 6.1f, 9), Vector3.Down, 1.1f) != null ||
                Ray(new Vector3(29.1f, 6.1f, -4.1f), Vector3.Down, 1.1f)?.Target is not
                    { Name: "Maintenance roof panel", Anchored: true } ||
                Ray(new Vector3(29.5f, 1, -5.25f), Vector3.Down, 1.1f)?.Fixed is not { Name: "Dock paving" })
            {
                SmokeFailure("Maintenance shed damage did not leave a local roof opening with intact paving.");
                return;
            }
            GD.Print("FAULTLINE maintenance: a shotgun hit dropped the supported roof bay and left the far bay and paving intact.");
            GD.Print($"FAULTLINE sentry: a moving target became a {bodies.Length}-body Jitter2 ragdoll.");
            GD.Print($"FAULTLINE smoke: originals={originalTotal}, fractures={fractures}, shards={totalShards}, " +
                $"debris={liveDebris}, released={released}, generation={deepestGeneration}");
            ResetArena();
            if (intact != originalTotal || liveDebris != 0 || fractures != 0 || collapseSpent ||
                guards.Count != 6 || standingGuards != guards.Count || guards.Any(guard => !guard.Alive || guard.Remains != null))
            {
                SmokeFailure("Reset did not restore the arena.");
                return;
            }
            smokePhase = 4;
            StartWipe();
        }
        if (smokePhase == 4 && clock > 4.0f)
        {
            if (intact != 0 || originalFractures != originalTotal || liveDebris != debris.Count || liveDebris > DebrisLimit)
            {
                SmokeFailure($"Whole-yard demolition left {intact} originals; fractured {originalFractures}/{originalTotal}.");
                return;
            }
            if (!YardContainerStanding() || !HasSolidCustomsFloor())
            {
                SmokeFailure("The customs floor, dockyard container, or paving changed during demolition.");
                return;
            }
            if (looseProps.Count == 0 || looseProps.Count != expectedLooseProps ||
                looseProps.Any(prop => !prop.Body.IsValid || prop.Body.MotionType != MotionType.Dynamic))
            {
                SmokeFailure("Loose props did not survive full demolition as dynamic bodies.");
                return;
            }
            smokePhase = 5;
            GD.Print($"FAULTLINE full demolition: fractured every original piece ({originalFractures}/{originalTotal}).");
            GD.Print($"FAULTLINE dockyard: {fixedProps} fixed props, with intact customs floor, paving and container after demolition.");
            GD.Print($"FAULTLINE loose props: {looseProps.Count} intact movable props after demolition.");
            GD.Print("FAULTLINE smoke passed.");
            GetTree().Quit();
        }
    }

    private bool HasSolidCustomsFloor()
    {
        if (customsFloor.Body.MotionType != MotionType.Static) return false;
        float[] columns = [-16.9f, -1.9f, 0, 1.9f, 16.9f];
        float[] rows = [-20.7f, -1.9f, 0, 1.9f, 20.7f];
        foreach (float x in columns)
        foreach (float z in rows)
        {
            if (!world.DynamicTree.RayCast(new JVector(x, 1, z), -JVector.UnitY, 1.02f,
                    proxy => proxy is RigidBodyShape shape && shape.RigidBody == customsFloor.Body,
                    null, out _, out _, out float distance) || Mathf.Abs(distance - 1) > 0.008f)
                return false;
        }
        return true;
    }

    private bool CheckSentryShot()
    {
        if (smokeGuard is not { Alive: true } guard || guard.Feet.DistanceTo(guard.Route[0]) < 0.15f) return false;
        Vector3 position = guard.Feet + Vector3.Up * 1.26f;
        Transform3D savedPose = cameraPose;
        cameraPose = new Transform3D(Basis.Identity, position + new Vector3(0.10f, 0.025f, 2.1f))
            .LookingAt(position, Vector3.Up);
        Scenery cover = FixedBox("Sentry cover test", position.Lerp(cameraPose.Origin, 0.5f),
            new Vector3(0.8f, 0.66f, 0.22f), steel, tally: false);
        bool blocked = Aim()?.Fixed == cover;
        world.Remove(cover.Body);
        cover.Visual.QueueFree();
        bool aimed = Aim()?.Sentry?.Owner == guard;
        if (blocked && aimed) Shoot();
        cameraPose = savedPose;
        smokeSentryPelvis = guard.Pose[0].Origin;
        return blocked && aimed && !guard.Alive && standingGuards == guards.Count - 1 &&
            guard.Remains is { Length: 15 } bodies &&
            View(bodies[0].Position).DistanceTo(smokeSentryPelvis) < 0.01f &&
            bodies.All(body => body.MotionType == MotionType.Dynamic);
    }

    private void SmokeFailure(string message)
    {
        GD.PushError($"{message} originals={originalTotal}, fractures={fractures}, shards={totalShards}, " +
            $"released={released}, generation={deepestGeneration}");
        smokePhase = 5;
        GetTree().Quit(1);
    }

    private static void Sync(Piece piece) => piece.Visual.Transform =
        new(new Basis(View(piece.Body.Orientation)), View(piece.Body.Position));

    private static PointCloudShape ShapeFor(Hull hull) =>
        new(hull.Vertices().Select(Physics).ToArray().AsSpan());

    internal static Vector3 RandomDirection(RandomNumberGenerator random)
    {
        float height = random.RandfRange(-1, 1);
        float angle = random.Randf() * Mathf.Tau;
        float radius = Mathf.Sqrt(1 - height * height);
        return new Vector3(radius * Mathf.Cos(angle), height, radius * Mathf.Sin(angle));
    }

    internal static Vector3 View(JVector vector) => new(vector.X, vector.Y, vector.Z);
    private static Quaternion View(JQuaternion rotation) => new(rotation.X, rotation.Y, rotation.Z, rotation.W);
    private static JVector Physics(Vector3 vector) => new(vector.X, vector.Y, vector.Z);
    private static JQuaternion Physics(Quaternion rotation) => new(rotation.X, rotation.Y, rotation.Z, rotation.W);

    private void ReadCameraAngles()
    {
        Vector3 euler = cameraPose.Basis.GetEuler();
        pitch = euler.X;
        yaw = euler.Y;
    }
}
