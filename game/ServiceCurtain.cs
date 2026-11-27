using System.Runtime.InteropServices;
using Godot;
using Jitter2;
using Jitter2.Collision;
using Jitter2.Collision.Shapes;
using Jitter2.Dynamics;
using Jitter2.Dynamics.Constraints;
using Jitter2.LinearMath;
using Jitter2.SoftBodies;

namespace FaultlineDemo;

public partial class Faultline
{
    private const int CurtainColumns = 6;
    private const int CurtainRows = 11;
    private const int CurtainStride = CurtainColumns + 1;
    private const float CurtainWidth = 1.73f;
    private const float CurtainLength = 2.67f;
    private const float CurtainTop = 2.88f;
    private static readonly Vector3 CurtainCenter = new(27.61f, 0, 8.61f);
    private static readonly Vector3 ClothInteractorParking = CurtainCenter + Vector3.Up * 9;

    private sealed record ClothInteractor(bool CurtainOnly = false);
    private sealed class CurtainCloth(World world) : SoftBody(world);

    private sealed class DepotCollisionFilter(World world, SentryFilter sentries) : IBroadPhaseFilter
    {
        private readonly BroadPhaseCollisionFilter softBodies = new(world);

        public bool Filter(IDynamicTreeProxy first, IDynamicTreeProxy second)
        {
            // Give the library's mixed-contact path a consistent soft/rigid ordering.
            if (first is SoftBodyShape soft) return second is RigidBodyShape rigid && softBodies.Filter(soft, rigid);
            if (second is SoftBodyShape other) return first is RigidBodyShape body && softBodies.Filter(other, body);
            return sentries.Filter(first, second);
        }
    }

    private sealed class CurtainPanel(SoftBody body, ArrayMesh? mesh)
    {
        public readonly SoftBody Body = body;
        public readonly ArrayMesh? Mesh = mesh;
        public readonly ShaderMaterial? Material = mesh?.SurfaceGetMaterial(0) as ShaderMaterial;
        public readonly byte[] Upload = new byte[body.Vertices.Count * 3 * sizeof(float)];
        public readonly Vector3[] Normals = new Vector3[body.Vertices.Count];
        public bool WasActive;
    }

    private readonly List<CurtainPanel> curtain = [];
    private RigidBody? clothInteractor;
    private bool curtainShowcase, curtainSmoke;
    private int curtainSmokeStage;
    private float curtainMaxDeflection, curtainSmokeAt, curtainTruckClearedAt;
    private bool CurtainCloseup => curtainShowcase && clock >= 2.83f;

    private static bool DepotPairFilter(IDynamicTreeProxy first, IDynamicTreeProxy second)
    {
        if (first is RigidBodyShape { RigidBody.Tag: ChainLink a } &&
            second is RigidBodyShape { RigidBody.Tag: ChainLink b } && a.Chain == b.Chain &&
            Math.Abs(a.Index - b.Index) == 1) return false;
        if (first is SoftBodyShape) (first, second) = (second, first);
        if (second is SoftBodyShape soft)
        {
            return first is RigidBodyShape rigid && rigid.RigidBody.Tag switch
            {
                Truck => soft.SoftBody is not CurtainCloth,
                ClothInteractor { CurtainOnly: true } => soft.SoftBody is CurtainCloth,
                _ => true
            };
        }
        if (first is RigidBodyShape { RigidBody.Tag: ClothInteractor } ||
            second is RigidBodyShape { RigidBody.Tag: ClothInteractor }) return false;
        return DynamicTreeCollisionFilter.Filter(first, second);
    }

    private void ClearCurtain()
    {
        foreach (CurtainPanel panel in curtain) panel.Body.Destroy();
        curtain.Clear();
        if (clothInteractor is { IsValid: true }) world.Remove(clothInteractor);
        clothInteractor = null;
        curtainMaxDeflection = 0;
    }

    private void BuildServiceCurtain()
    {
        Scenery frame = FixedObject("Service curtain frame", CurtainCenter, steel, Mathf.Pi * 0.5f);
        SolidPart(frame, new Vector3(0, 3.01f, 0), new Vector3(3.61f, 0.18f, 0.29f), steel.Cut);
        YardDetail(frame.Visual, new Vector3(0, 3.01f, -0.16f), new Vector3(3.30f, 0.134f, 0.043f), steel.Skin);
        YardLabel(frame.Visual, "SERVICE ACCESS", new Vector3(0, 3.015f, -0.185f), 0.0064f,
            new Color("#ead2ad"), new Vector3(0, 180, 0));
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * 1.72f;
            SolidPart(frame, new Vector3(x, 1.47f, 0), new Vector3(0.16f, 2.94f, 0.23f));
            YardDetail(frame.Visual, new Vector3(x, 0.37f, -0.125f), new Vector3(0.17f, 0.14f, 0.021f), dockStripe);
            YardDetail(frame.Visual, new Vector3(x, 2.92f, -0.169f), new Vector3(0.10f, 0.048f, 0.023f), warmBeacon);
        }

        var transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi * 0.5f), CurtainCenter);
        Shader? shader = smoke ? null : GD.Load<Shader>("res://service_curtain.gdshader");
        for (int side = -1; side <= 1; side += 2)
        {
            var body = new CurtainCloth(world);
            for (int row = 0; row <= CurtainRows; row++)
            for (int column = 0; column <= CurtainColumns; column++)
            {
                RigidBody vertex = world.CreateRigidBody();
                vertex.SetMassInertia(JSymmetricMatrix.Zero, 14.0f, setAsInverse: true);
                float u = (float)column / CurtainColumns;
                float x = side * 0.79f + (u - 0.5f) * CurtainWidth;
                float y = CurtainTop - row * CurtainLength / CurtainRows;
                float fold = side * 0.05f + Mathf.Cos(u * Mathf.Tau * 2 + side * 0.25f) * 0.065f;
                vertex.Position = Physics(transform * new Vector3(x, y, fold));
                vertex.Damping = (0.033f, 0.05f);
                body.Vertices.Add(vertex);
                if (row != 0) continue;
                var pin = world.CreateConstraint<BallSocket>(vertex, world.NullBody);
                pin.Initialize(vertex.Position);
                body.AddSpring(pin);
            }

            int[] indices = new int[CurtainRows * CurtainColumns * 6];
            int nextIndex = 0;
            for (int row = 0; row <= CurtainRows; row++)
            for (int column = 0; column <= CurtainColumns; column++)
            {
                int vertex = row * CurtainStride + column;
                if (column < CurtainColumns) Link(vertex, vertex + 1, 0.018f);
                if (row < CurtainRows) Link(vertex, vertex + CurtainStride, 0.018f);
                if (row + 1 < CurtainRows) Link(vertex, vertex + 2 * CurtainStride, 0.54f);
                if (column + 1 < CurtainColumns) Link(vertex, vertex + 2, 0.58f);
                if (row == CurtainRows || column == CurtainColumns) continue;

                int below = vertex + CurtainStride;
                Link(vertex, below + 1, 0.070f);
                Link(vertex + 1, below, 0.070f);
                AddTriangle(vertex, vertex + 1, below);
                AddTriangle(vertex + 1, below + 1, below);
            }
            ArrayMesh? mesh = shader == null ? null : CreateCurtainMesh(frame.Visual, body, indices, shader, side);
            curtain.Add(new CurtainPanel(body, mesh));

            void Link(int a, int b, float softness)
            {
                RigidBody first = body.Vertices[a], second = body.Vertices[b];
                var spring = world.CreateConstraint<SpringConstraint>(first, second);
                spring.Initialize(first.Position, second.Position);
                spring.Bias = 0.23f;
                spring.Softness = softness;
                body.AddSpring(spring);
            }

            void AddTriangle(int a, int b, int c)
            {
                indices[nextIndex++] = a;
                indices[nextIndex++] = b;
                indices[nextIndex++] = c;
                body.AddShape(new SoftBodyTriangle(body, body.Vertices[a], body.Vertices[b], body.Vertices[c])
                {
                    Thickness = 0.042f
                });
            }
        }

        clothInteractor = world.CreateRigidBody();
        clothInteractor.Position = Physics(ClothInteractorParking);
        clothInteractor.AddShape(new CapsuleShape(0.35f, 1.04f));
        clothInteractor.MotionType = MotionType.Kinematic;
        clothInteractor.Tag = new ClothInteractor();
    }

    private static ArrayMesh CreateCurtainMesh(Node3D frame, SoftBody body, int[] indices, Shader shader, int side)
    {
        var points = new Vector3[body.Vertices.Count];
        var uvs = new Vector2[points.Length];
        Basis inverse = frame.Basis.Transposed();
        for (int vertex = 0; vertex < points.Length; vertex++)
        {
            points[vertex] = inverse * (View(body.Vertices[vertex].Position) - CurtainCenter);
            uvs[vertex] = new Vector2(vertex % CurtainStride / (float)CurtainColumns,
                vertex / CurtainStride / (float)CurtainRows);
        }

        var material = new ShaderMaterial { Shader = shader };
        material.SetShaderParameter("strip_offset", side < 0 ? 0.0f : 6.0f);
        var normals = new Vector3[points.Length];
        CurtainNormals(points, normals);
        material.SetShaderParameter("point_normals", normals);
        var surface = new Godot.Collections.Array();
        surface.Resize((int)Mesh.ArrayType.Max);
        surface[(int)Mesh.ArrayType.Vertex] = points;
        surface[(int)Mesh.ArrayType.TexUV] = uvs;
        surface[(int)Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh { CustomAabb = new Aabb(new Vector3(-3, -0.6f, -3.1f), new Vector3(6, 4.6f, 6.2f)) };
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, surface, flags: Mesh.ArrayFormat.FlagUseDynamicUpdate);
        mesh.SurfaceSetMaterial(0, material);
        var visual = new MeshInstance3D { Name = "Curtain panel", Mesh = mesh };
        visual.AddToGroup(ExcludeFromReflectionCapture);
        frame.AddChild(visual);
        return mesh;
    }

    private void PresentCurtain()
    {
        var inverse = new Basis(Vector3.Up, -Mathf.Pi * 0.5f);
        foreach (CurtainPanel panel in curtain)
        {
            if (panel.Mesh == null) continue;
            bool active = panel.Body.IsActive;
            if (!active && !panel.WasActive) continue;
            panel.WasActive = active;
            Span<Vector3> points = MemoryMarshal.Cast<byte, Vector3>(panel.Upload);
            for (int index = 0; index < points.Length; index++)
                points[index] = inverse * (View(panel.Body.Vertices[index].Position) - CurtainCenter);
            panel.Mesh.SurfaceUpdateVertexRegion(0, 0, panel.Upload);
            CurtainNormals(points, panel.Normals);
            panel.Material!.SetShaderParameter("point_normals", panel.Normals);
        }
    }

    private static void CurtainNormals(ReadOnlySpan<Vector3> points, Span<Vector3> normals)
    {
        for (int index = 0; index < points.Length; index++)
        {
            int column = index % CurtainStride, row = index / CurtainStride;
            Vector3 across = points[column == CurtainColumns ? index : index + 1] -
                points[column == 0 ? index : index - 1];
            Vector3 down = points[row == CurtainRows ? index : index + CurtainStride] -
                points[row == 0 ? index : index - CurtainStride];
            normals[index] = down.Cross(across).Normalized();
        }
    }

    private static void HitCloth(SoftBodyShape shape, Vector3 point, Vector3 direction, float pressure, float share)
    {
        CargoNet? net = shape.SoftBody as CargoNet;
        float radius = Mathf.Lerp(0.36f, net != null ? 0.78f : 0.64f, pressure);
        float speed = Mathf.Lerp(3.5f, net != null ? 17.5f : 12.0f, pressure) * share;
        IReadOnlyList<RigidBody> vertices = net != null ? net.Grid : shape.SoftBody.Vertices;
        for (int index = net != null ? 0 : CurtainStride; index < vertices.Count; index++)
        {
            if (net != null && NetPin(index / NetStride, index % NetStride)) continue;
            RigidBody vertex = vertices[index];
            float distanceSquared = point.DistanceSquaredTo(View(vertex.Position));
            if (distanceSquared >= radius * radius) continue;
            float strength = 1 - Mathf.Sqrt(distanceSquared) / radius;
            vertex.ApplyImpulse(Physics(direction * (speed * strength * (float)vertex.Mass)));
        }
    }

    private void BlastCurtain(Vector3 origin)
    {
        foreach (CurtainPanel panel in curtain)
        for (int index = CurtainStride; index < panel.Body.Vertices.Count; index++)
        {
            RigidBody vertex = panel.Body.Vertices[index];
            Vector3 point = View(vertex.Position);
            float strength = BlastStrength(origin, point);
            if (strength <= 0) continue;

            // The loose hem catches more of the blast than the cloth near the rail.
            float hem = (index / CurtainStride) / (float)CurtainRows;
            float response = Mathf.Lerp(1.20f, 1.95f, hem) * strength;
            Vector3 kick = BlastKick(origin, point, strength) + Vector3.Up * (2.1f * hem * strength);
            vertex.ApplyImpulse(Physics(kick * (response * (float)vertex.Mass)));
        }
    }

    private void MoveClothInteractor()
    {
        if (clothInteractor == null) return;
        bool nearNet = cargoNet is { } net && feet.DistanceSquaredTo(View(net.Swivel.Position) with { Y = 0 }) < 25;
        Vector3 center = !cinematic && driving == null &&
            (feet.DistanceSquaredTo(CurtainCenter) < 25 || nearNet)
            ? feet + Vector3.Up * 0.80f : ClothInteractorParking;
        JVector next = Physics(center);
        if (clothInteractor.Position == next) return;
        clothInteractor.Position = next;
        clothInteractor.SetActivationState(true);
    }

    private RigidBody BuildTruckCurtainInteractor(RigidBody truck)
    {
        // One sloped surface lets the curtain slide over either end of the truck.
        var corners = new List<JVector>(12);
        foreach (float side in new[] { -1f, 1f })
        foreach (float end in new[] { -1f, 1f })
        {
            corners.Add(new JVector(side * 1.10f, 0.08f - TruckCenterHeight, end * 2.24f));
            corners.Add(new JVector(side * 1.10f, 0.55f - TruckCenterHeight, end * 2.24f));
            corners.Add(new JVector(side * 0.95f, 2.68f - TruckCenterHeight, end * 0.83f));
        }
        RigidBody interactor = world.CreateRigidBody();
        interactor.Position = truck.Position;
        interactor.Orientation = truck.Orientation;
        interactor.MotionType = MotionType.Kinematic;
        interactor.Tag = new ClothInteractor(CurtainOnly: true);
        interactor.Friction = 0;
        interactor.AddShape(new PointCloudShape(corners));
        return interactor;
    }

    private void SetCurtainScenarioStart()
    {
        PlacePlayer(CurtainCenter - Vector3.Right * 3.72f + Vector3.Up * YardCheckpoint.Y, resetLook: false);
        cameraPose = new Transform3D(Basis.Identity, feet + Vector3.Up * EyeHeight)
            .LookingAt(CurtainCenter + new Vector3(1.2f, 1.51f, 0.03f), Vector3.Up);
        ReadCameraAngles();
        if (curtainShowcase)
            AddGuard(CurtainCenter + new Vector3(3.74f, 0, 0.82f), CurtainCenter + new Vector3(-3.9f, 0, 0.82f));
    }

    private void RunCurtainShowcase(float delta)
    {
        if (clock is > 0.69f and < 3.07f) SlidePlayer(Vector3.Right * (delta * 2.23f));
    }

    private Transform3D CurtainDetailCamera()
    {
        float time = clock - 2.83f;
        Vector3 eye = CurtainCenter + new Vector3(2.88f - time * 0.22f, 1.49f, -2.99f - time * 0.21f);
        return new Transform3D(Basis.Identity, eye).LookingAt(CurtainCenter + new Vector3(-0.1f, 1.55f, 0.26f), Vector3.Up);
    }

    private void RunCurtainSmoke(float delta)
    {
        if (curtainSmokeStage == 0 && clock is > 0.25f and < 2.55f) SlidePlayer(Vector3.Right * (delta * 2.55f));
        switch (curtainSmokeStage)
        {
            case 0:
                float deflection = curtain.Max(panel => panel.Body.Vertices.Max(vertex =>
                    Mathf.Abs(vertex.Position.X - CurtainCenter.X)));
                curtainMaxDeflection = Mathf.Max(curtainMaxDeflection, deflection);
                if (clock < 6) return;
                if (feet.X < CurtainCenter.X + 0.55f || curtainMaxDeflection < 0.31f || deflection > 0.46f)
                {
                    CurtainSmokeFailure($"Walk-through did not flex and settle: peak {curtainMaxDeflection:F2} m, settled {deflection:F2} m.");
                    return;
                }

                Vector3 target = CurtainCenter + new Vector3(0, 1.35f, 0.58f);
                cameraPose = new Transform3D(Basis.Identity, target + Vector3.Left * 2.4f).LookingAt(target, Vector3.Up);
                if (Aim() is not Hit { Cloth: { } triangle } hit)
                {
                    CurtainSmokeFailure("Aim ray did not hit the curtain.");
                    return;
                }
                RigidBody shotVertex = triangle.GetClosest(Physics(hit.Point));
                float beforeShot = shotVertex.Velocity.X;
                LooseProp backstop = AddLooseProp("Curtain test case", target + Vector3.Right, steel, 6,
                    [new BoxShape(0.38f)]);
                Shoot();
                if (shells != Magazine - 1 || shotVertex.Velocity.X - beforeShot < 1)
                {
                    CurtainSmokeFailure("Shotgun did not kick the curtain at the impact point.");
                    return;
                }
                if (backstop.Body.Velocity.X < 1)
                {
                    CurtainSmokeFailure("Shotgun did not reach the loose prop behind the curtain.");
                    return;
                }
                break;

            case 1 when clock >= curtainSmokeAt + 0.70f:
                int sample = 7 * CurtainStride + 3;
                RigidBody left = curtain[0].Body.Vertices[sample], right = curtain[1].Body.Vertices[sample];
                float beforeLeft = left.Velocity.X, beforeRight = right.Velocity.X;
                DetonateGrenade(CurtainCenter + new Vector3(-1.65f, 0.12f, 0));
                if (left.Velocity.X - beforeLeft < 6.0f || right.Velocity.X - beforeRight < 6.0f)
                {
                    CurtainSmokeFailure("A ground-level grenade did not give both curtain panels a strong push.");
                    return;
                }
                break;

            case 2 when clock >= curtainSmokeAt + 1.15f:
                if (!CurtainPinsHeld() || curtain.Any(panel => panel.Body.Vertices.Any(vertex => !View(vertex.Position).IsFinite())))
                {
                    CurtainSmokeFailure("Curtain pins or vertices became unstable after impacts.");
                    return;
                }

                float peak = curtainMaxDeflection;
                StartTruckCurtainPass(reverse: false);
                if (curtain.Count != 2 || curtain.Any(panel => panel.Body.Shapes.Count != CurtainColumns * CurtainRows * 2))
                {
                    CurtainSmokeFailure("Arena reset did not recreate both cloth meshes.");
                    return;
                }
                GD.Print($"FAULTLINE curtain: {peak:F2} m walk-through flex, shot and blast response, shot passthrough, fixed pins and reset.");
                break;

            case 3:
                if (!CheckTruckCurtainPass()) return;
                StartTruckCurtainPass(reverse: true);
                break;

            case 4:
                if (!CheckTruckCurtainPass()) return;
                GD.Print("FAULTLINE curtain smoke passed: the truck cleared the curtain in forward and reverse, and the panels settled.");
                GetTree().Quit();
                return;

            default:
                return;
        }
        curtainSmokeAt = clock;
        curtainSmokeStage++;
    }

    private bool CurtainPinsHeld() => curtain.All(panel => panel.Body.Vertices.Take(CurtainStride)
        .All(vertex => Mathf.Abs(vertex.Position.Y - CurtainTop) < 0.025f));

    private void StartTruckCurtainPass(bool reverse)
    {
        ResetArena();
        curtainTruckClearedAt = 0;
        Truck truck = trucks[0];
        truck.Body.Position = Physics(CurtainCenter + new Vector3(-7.5f, TruckCenterHeight, -0.46f));
        truck.Body.Orientation = Physics(new Quaternion(Vector3.Up, reverse ? Mathf.Pi * 0.5f : -Mathf.Pi * 0.5f));
        truck.Body.Velocity = Physics(Vector3.Right * (reverse ? 5.8f : 14.4f));
        truck.Body.SetActivationState(true);
        driving = truck;
        scriptedDrive = new DrivingInput(reverse ? -1 : 1, 0, false);
    }

    private bool CheckTruckCurtainPass()
    {
        Truck truck = trucks[0];
        float deflection = curtain.Max(panel => panel.Body.Vertices.Max(vertex =>
            Mathf.Abs(vertex.Position.X - CurtainCenter.X)));
        curtainMaxDeflection = Mathf.Max(curtainMaxDeflection, deflection);
        if (!float.IsFinite(deflection) || deflection > CurtainLength + 0.65f || !CurtainPinsHeld())
        {
            CurtainSmokeFailure($"Truck pulled the curtain out of shape: peak deflection {curtainMaxDeflection:F2} m.");
            return false;
        }

        if (curtainTruckClearedAt == 0)
        {
            if (truck.Body.Position.X > CurtainCenter.X + 2.6f && truck.Body.Velocity.X > 3.5f && truck.Frame.Basis.Y.Y > 0.95f)
            {
                curtainTruckClearedAt = clock;
                scriptedDrive = new DrivingInput(0, 0, true);
            }
            else if (clock > 2.3f)
                CurtainSmokeFailure($"Truck did not clear the curtain: position {truck.Frame.Origin}.");
            return false;
        }

        if (clock < curtainTruckClearedAt + 3.75f) return false;
        if (curtainMaxDeflection > 1.15f && deflection < 0.78f) return true;
        CurtainSmokeFailure($"Curtain did not flex and settle behind the truck: peak {curtainMaxDeflection:F2} m, settled {deflection:F2} m.");
        return false;
    }

    private void CurtainSmokeFailure(string message)
    {
        GD.PushError(message);
        GetTree().Quit(1);
    }
}
