using Godot;
using Jitter2;
using Jitter2.Collision.Shapes;
using Jitter2.Dynamics;
using Jitter2.Dynamics.Constraints;
using Jitter2.LinearMath;
using Jitter2.SoftBodies;
using JitterDemo;

namespace FaultlineDemo;

public partial class Faultline
{
    private const int NetCells = 8, NetStride = NetCells + 1;
    private const int WeaveSubdivisions = 3, WeaveCells = NetCells * WeaveSubdivisions, WeaveStride = WeaveCells + 1;
    private const int NetPinCount = 8;
    private const float NetHalfWidth = 1.87f, NetHalfDepth = 1.64f;
    private static readonly Vector3 CargoNetCenter = new(24.2f, 0, 17.8f);
    private static readonly Vector3 CargoHook = new(0, 4.63f, 0);
    private static readonly Vector3 BoomPivot = new(2.65f, 4.94f, 0);

    private sealed class CargoNet(World world, List<JTriangle> faces, RigidBody swivel) : SoftBodyCloth(world, faces)
    {
        public readonly RigidBody Swivel = swivel;
        public readonly RigidBody[] Grid = new RigidBody[NetStride * NetStride];
        public MultiMesh? Ropes, Knots;
        public Node3D? Hook;
        public float[]? RopeTransforms;
        public bool WasActive = true;
    }

    private CargoNet? cargoNet;

    private void BuildCargoNet()
    {
        (Scenery pole, RigidBody boom) = BuildCargoHoist();
        JVector pivot = Physics(CargoNetCenter + BoomPivot);
        JVector boomSpin = JVector.UnitY * 0.24f;
        boom.AngularVelocity = boomSpin;
        boom.Velocity = JVector.Cross(boomSpin, boom.Position - pivot);

        RigidBody swivel = world.CreateRigidBody();
        swivel.Position = Physics(CargoNetCenter + CargoHook);
        swivel.SetMassInertia(new JSymmetricMatrix(5, 0, 0, 0.35f, 0, 5), 14);
        swivel.AffectedByGravity = false;
        swivel.Damping = (0.025f, 0.004f);
        // Start both bearings in motion and let the load and contacts carry them from there.
        JVector initialSpin = JVector.UnitY * 0.50f;
        swivel.Velocity = JVector.Cross(boomSpin, swivel.Position - pivot);
        swivel.AngularVelocity = boomSpin + initialSpin;
        _ = new HingeJoint(world, boom, swivel, swivel.Position, JVector.UnitY);

        var points = new JVector[NetStride * NetStride];
        for (int row = 0; row <= NetCells; row++)
        for (int column = 0; column <= NetCells; column++)
        {
            float x = 2f * column / NetCells - 1, z = 2f * row / NetCells - 1;
            float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
            var at = new Vector3(x * NetHalfWidth, 1.41f + 1.11f * Mathf.Pow(edge, 2.3f) +
                0.31f * Mathf.Abs(x * z), z * NetHalfDepth);
            points[row * NetStride + column] = Physics(CargoNetCenter + at);
        }

        var faces = new List<JTriangle>(NetCells * NetCells * 2);
        for (int row = 0; row < NetCells; row++)
        for (int column = 0; column < NetCells; column++)
        {
            int index = row * NetStride + column;
            faces.Add(new JTriangle(points[index], points[index + NetStride], points[index + 1]));
            faces.Add(new JTriangle(points[index + NetStride + 1], points[index + 1], points[index + NetStride]));
        }

        var net = new CargoNet(world, faces, swivel);
        var vertexByPosition = net.Vertices.ToDictionary(vertex => vertex.Position);
        for (int i = 0; i < points.Length; i++)
        {
            RigidBody vertex = vertexByPosition[points[i]];
            net.Grid[i] = vertex;
            vertex.SetMassInertia(JSymmetricMatrix.Zero, 4.0f, setAsInverse: true);
            vertex.Damping = (0.010f, 0);
            vertex.Velocity = InitialCargoVelocity(vertex.Position);
            vertex.Friction = 0.68f;
            if (!NetPin(i / NetStride, i % NetStride)) continue;
            var pin = world.CreateConstraint<BallSocket>(vertex, swivel);
            pin.Initialize(vertex.Position);
            net.AddSpring(pin);
        }
        foreach (SpringConstraint spring in net.Springs.OfType<SpringConstraint>())
        {
            spring.Bias = 0.31f;
            spring.Softness = 0.012f;
        }
        foreach (SoftBodyTriangle face in net.Shapes)
            face.Thickness = 0.066f;

        if (!smoke)
        {
            var weave = new ShaderMaterial { Shader = GD.Load<Shader>("res://cargo_rope.gdshader") };
            var rope = new CylinderMesh
            {
                TopRadius = 1, BottomRadius = 1, Height = 1, RadialSegments = 8, Rings = 0,
                Material = weave
            };
            int ropeCount = 2 * WeaveCells * WeaveStride + NetPinCount;
            net.Ropes = CargoInstances(pole.Visual, "Cargo net strands", rope, ropeCount);
            net.RopeTransforms = new float[ropeCount * 12];
            net.Knots = CargoInstances(pole.Visual, "Cargo net knots", new SphereMesh
            {
                Radius = 1, Height = 2, RadialSegments = 8, Rings = 4, Material = weave
            }, net.Grid.Length);
            net.Hook = new MeshInstance3D
            {
                Name = "Crane swivel",
                Mesh = new TorusMesh { InnerRadius = 0.033f, OuterRadius = 0.073f, Rings = 12, RingSegments = 8 },
                MaterialOverride = steel.Cut
            };
            net.Hook.AddToGroup(ExcludeFromReflectionCapture);
            pole.Visual.AddChild(net.Hook);
        }
        cargoNet = net;
        PresentCargoNet();

        LoadCargo("Net portable generator", generatorMesh, new Vector3(-0.56f, 1.77f, 0.19f),
            0.65f, steel, 7.4f, -0.37f);
        LoadCargo("Net cable reel", cableSpool, new Vector3(0.61f, 1.75f, 0.37f),
            0.60f, timber, 4.6f, 0.32f, drum: true);
        LoadCargo("Net sealed carton", cartonMesh, new Vector3(0.04f, 1.74f, -0.73f),
            0.53f, cardboard, 3.2f, 0.64f);

        void LoadCargo(string name, ImportedProp asset, Vector3 feet, float height, Stock stock, float mass,
            float yaw, bool drum = false)
        {
            RigidBody prop = LooseAsset(name, asset, CargoNetCenter + feet, height, stock, mass, yaw, drum).Body;
            prop.Velocity = InitialCargoVelocity(prop.Position);
            prop.AngularVelocity = swivel.AngularVelocity;
        }

        JVector InitialCargoVelocity(JVector at) =>
            swivel.Velocity + JVector.Cross(swivel.AngularVelocity, at - swivel.Position);
    }

    private (Scenery Pole, RigidBody Boom) BuildCargoHoist()
    {
        float mast = BoomPivot.X, boomHeight = BoomPivot.Y;
        Scenery pole = FixedObject("Dockside hoist pole", CargoNetCenter, steel);
        SolidPart(pole, new Vector3(mast, 0.105f, 0), new Vector3(0.54f, 0.21f, 0.54f), concrete.Skin);
        SolidPart(pole, new Vector3(mast, 2.58f, 0), new Vector3(0.23f, 4.78f, 0.23f));
        YardDetail(pole.Visual, new Vector3(mast, 0.217f, 0), new Vector3(0.40f, 0.03f, 0.40f), steel.Cut);

        Vector3 beamCenter = new(1.14f, boomHeight, 0);
        // Leave clearance between the rotating beam collider and the square mast.
        var boom = AddLooseProp("Crane boom", CargoNetCenter + beamCenter, steel, 17,
            [new BoxShape(2.48f, 0.20f, 0.18f)], damping: (0.007f, 0.009f));
        YardDetail(boom.Visual, new Vector3(mast * 0.5f, boomHeight, 0) - beamCenter,
            new Vector3(mast + 0.27f, 0.20f, 0.18f), steel.Skin);
        Brace(boom.Visual, new Vector3(mast, 4.09f, 0) - beamCenter,
            new Vector3(1.34f, boomHeight - 0.08f, 0) - beamCenter, 0.102f);
        YardDetail(boom.Visual, CargoHook + Vector3.Up * 0.17f - beamCenter,
            new Vector3(0.14f, 0.13f, 0.14f), steel.Cut);
        if (!smoke)
        {
            var collar = new CylinderMesh
            {
                TopRadius = 0.20f, BottomRadius = 0.20f, Height = 0.19f, RadialSegments = 20,
                Material = steel.Cut
            };
            foreach (float height in new[] { 4.09f, boomHeight })
                boom.Visual.AddChild(new MeshInstance3D
                {
                    Position = new Vector3(mast, height, 0) - beamCenter, Mesh = collar
                });
        }

        var bearing = new HingeJoint(world, pole.Body, boom.Body, Physics(CargoNetCenter + BoomPivot), JVector.UnitY,
            AngularLimit.FromDegree(-55, 55));
        // The mast bearing carries the cantilever load while leaving yaw free within the stops.
        bearing.HingeAngle.Softness = 0;
        bearing.HingeAngle.Bias = 0.35f;
        bearing.BallSocket.Softness = 0;
        return (pole, boom.Body);
    }

    private static MultiMesh CargoInstances(Node3D parent, string name, Mesh mesh, int count)
    {
        var instances = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh,
            InstanceCount = count, CustomAabb = new Aabb(new Vector3(-5, -0.5f, -5), new Vector3(10, 6, 10))
        };
        var visual = new MultiMeshInstance3D { Name = name, Multimesh = instances };
        visual.AddToGroup(ExcludeFromReflectionCapture);
        parent.AddChild(visual);
        return instances;
    }

    private static bool NetPin(int row, int column)
    {
        bool edgeRow = row is 0 or NetCells, edgeColumn = column is 0 or NetCells;
        return (edgeRow && (edgeColumn || column == NetCells / 2)) ||
            (edgeColumn && row == NetCells / 2);
    }

    private static Transform3D RopeTransform(Vector3 first, Vector3 second, float radius)
    {
        Vector3 axis = second - first;
        float length = axis.Length();
        Basis direction = length > 0.001f ? new Basis(new Quaternion(Vector3.Up, axis / length)) : Basis.Identity;
        return new Transform3D(direction.ScaledLocal(new Vector3(radius, length, radius)), (first + second) * 0.5f);
    }

    private void PresentCargoNet()
    {
        if (cargoNet is not { Ropes: { } ropes, Knots: { } knots, RopeTransforms: { } transforms, Hook: { } hook } net)
            return;
        bool active = net.IsActive;
        if (!active && !net.WasActive) return;
        net.WasActive = active;

        Vector3 liftPoint = View(net.Swivel.Position) - CargoNetCenter;
        Basis swivel = new(View(net.Swivel.Orientation));
        hook.Transform = new Transform3D(swivel * new Basis(Vector3.Right, Mathf.Pi * 0.5f),
            liftPoint + swivel.Y * 0.055f);

        Span<Vector3> points = stackalloc Vector3[NetStride * NetStride];
        int ropeIndex = 0;
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = View(net.Grid[i].Position) - CargoNetCenter;
            bool pinned = NetPin(i / NetStride, i % NetStride);
            float size = pinned ? 0.019f : 0.009f;
            knots.SetInstanceTransform(i, new Transform3D(Basis.FromScale(new Vector3(size, size * 0.77f, size)), points[i]));
            if (pinned) WriteRope(transforms, ropeIndex++, liftPoint, points[i], 0.012f);
        }

        // Sample the same two triangles as the collision mesh at intermediate points.
        // The denser rope mesh adds no physics vertices or contacts.
        Span<Vector3> weave = stackalloc Vector3[WeaveStride * WeaveStride];
        for (int row = 0; row <= WeaveCells; row++)
        for (int column = 0; column <= WeaveCells; column++)
        {
            int cellX = Math.Min(column / WeaveSubdivisions, NetCells - 1);
            int cellZ = Math.Min(row / WeaveSubdivisions, NetCells - 1);
            float u = (column - cellX * WeaveSubdivisions) / (float)WeaveSubdivisions;
            float v = (row - cellZ * WeaveSubdivisions) / (float)WeaveSubdivisions;
            int cell = cellZ * NetStride + cellX;
            Vector3 a = points[cell], b = points[cell + 1];
            Vector3 c = points[cell + NetStride], d = points[cell + NetStride + 1];
            weave[row * WeaveStride + column] = u + v <= 1
                ? a + (b - a) * u + (c - a) * v
                : d + (c - d) * (1 - u) + (b - d) * (1 - v);
        }
        for (int row = 0; row <= WeaveCells; row++)
        for (int column = 0; column <= WeaveCells; column++)
        {
            int index = row * WeaveStride + column;
            if (column < WeaveCells)
                WriteRope(transforms, ropeIndex++, weave[index], weave[index + 1], row is 0 or WeaveCells ? 0.013f : 0.0052f);
            if (row < WeaveCells)
                WriteRope(transforms, ropeIndex++, weave[index], weave[index + WeaveStride], column is 0 or WeaveCells ? 0.013f : 0.0052f);
        }
        RenderingServer.MultimeshSetBuffer(ropes.GetRid(), transforms.AsSpan());
    }

    private static void WriteRope(float[] transforms, int index, Vector3 from, Vector3 to, float radius)
    {
        Transform3D pose = RopeTransform(from, to, radius);
        Span<float> instance = transforms.AsSpan(index * 12, 12);
        instance[0] = pose.Basis.X.X;
        instance[1] = pose.Basis.Y.X;
        instance[2] = pose.Basis.Z.X;
        instance[3] = pose.Origin.X;
        instance[4] = pose.Basis.X.Y;
        instance[5] = pose.Basis.Y.Y;
        instance[6] = pose.Basis.Z.Y;
        instance[7] = pose.Origin.Y;
        instance[8] = pose.Basis.X.Z;
        instance[9] = pose.Basis.Y.Z;
        instance[10] = pose.Basis.Z.Z;
        instance[11] = pose.Origin.Z;
    }

    private void ClearCargoNet()
    {
        if (cargoNet is not { } net) return;
        net.Destroy();
        if (net.Swivel.IsValid) world.Remove(net.Swivel);
        cargoNet = null;
    }

    private void BlastCargoNet(Vector3 origin)
    {
        if (cargoNet == null ||
            origin.DistanceSquaredTo(View(cargoNet.Swivel.Position) - Vector3.Up * 2.4f) > (BlastRadius + 3) * (BlastRadius + 3))
            return;
        for (int i = 0; i < cargoNet.Grid.Length; i++)
        {
            if (NetPin(i / NetStride, i % NetStride)) continue;
            RigidBody vertex = cargoNet.Grid[i];
            Vector3 point = View(vertex.Position);
            float strength = BlastStrength(origin, point);
            if (strength <= 0) continue;
            Vector3 kick = BlastKick(origin, point, strength) * (0.92f * strength);
            vertex.ApplyImpulse(Physics(kick * (float)vertex.Mass));
        }
    }
}
