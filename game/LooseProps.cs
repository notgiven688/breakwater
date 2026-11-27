using Godot;
using Jitter2.Collision.Shapes;
using Jitter2.Dynamics;

namespace FaultlineDemo;

public partial class Faultline
{
    private const float PropLinearDamping = 0.035f;
    private const float PropAngularDamping = 0.12f;

    private sealed record LooseProp(string Name, Stock Stock, RigidBody Body, Node3D Visual)
    {
        public bool WasActive;
        public BottleBurn? Propane;
        public (float linear, float angular)? DampingOverride;
    }

    private readonly List<LooseProp> looseProps = [];
    private Node3D loosePropRoot = null!;
    private (float linear, float angular) loosePropDamping = (PropLinearDamping, PropAngularDamping);

    private LooseProp AddLooseProp(string name, Vector3 center, Stock stock, float mass,
        ReadOnlySpan<RigidBodyShape> shapes, float yaw = 0, float friction = 0.58f,
        (float linear, float angular)? damping = null)
    {
        var visual = new Node3D { Name = name, Position = center, Rotation = new Vector3(0, yaw, 0) };
        loosePropRoot.AddChild(visual);
        var body = world.CreateRigidBody();
        body.Position = Physics(center);
        body.Orientation = Physics(new Quaternion(Vector3.Up, yaw));
        body.Friction = friction;
        body.Restitution = 0.13f;
        body.Damping = damping is { } ownDamping ? ScalePropDamping(ownDamping) : loosePropDamping;
        body.EnableCcd = true;
        foreach (RigidBodyShape shape in shapes) body.AddShape(shape, MassInertiaUpdateMode.Preserve);
        body.SetMassInertia(mass);
        var prop = new LooseProp(name, stock, body, visual) { DampingOverride = damping };
        body.Tag = prop;
        if (!smoke) body.BeginCollide += arbiter => LoosePropContact(prop, arbiter);
        looseProps.Add(prop);
        return prop;
    }

    private void UpdateLoosePropDamping()
    {
        // Jitter damps once per step. Match the smaller amount of time simulated in bullet time.
        var damping = ScalePropDamping((PropLinearDamping, PropAngularDamping));
        if (damping == loosePropDamping) return;
        loosePropDamping = damping;
        foreach (LooseProp prop in looseProps)
            prop.Body.Damping = prop.DampingOverride is { } ownDamping ? ScalePropDamping(ownDamping) : damping;
    }

    private (float linear, float angular) ScalePropDamping((float linear, float angular) damping) =>
        (1 - Mathf.Pow(1 - damping.linear, simulationRate), 1 - Mathf.Pow(1 - damping.angular, simulationRate));

    private LooseProp LooseAsset(string name, ImportedProp asset, Vector3 feet, float height, Stock stock, float mass,
        float yaw = 0, bool drum = false)
    {
        float scale = height / asset.Bounds.Size.Y;
        Vector3 size = asset.Bounds.Size * scale;
        RigidBodyShape shape = drum
            ? new CylinderShape(size.Y, Mathf.Min(size.X, size.Z) * 0.5f)
            : new BoxShape(Physics(size));
        LooseProp prop = AddLooseProp(name, feet + Vector3.Up * (height * 0.5f + 0.008f), stock, mass, [shape], yaw);
        if (!smoke) DisplayImportedProp(prop.Visual, asset, scale);
        return prop;
    }

    private void PresentLooseProps()
    {
        foreach (LooseProp prop in looseProps)
        {
            bool active = prop.Body.IsActive;
            if (active || prop.WasActive)
                prop.Visual.Transform = new Transform3D(new Basis(View(prop.Body.Orientation)), View(prop.Body.Position));
            if (active) effects?.Motion.Track(prop.Body, 10.5f);
            prop.WasActive = active;
        }
    }

    private void CullLooseProps()
    {
        for (int index = looseProps.Count - 1; index >= 0; index--)
        {
            LooseProp prop = looseProps[index];
            if (prop.Body.Position.Y >= -12) continue;
            world.Remove(prop.Body);
            prop.Visual.Hide();
            prop.Visual.QueueFree();
            looseProps.RemoveAt(index);
        }
    }

    private void LoosePropContact(LooseProp prop, Arbiter arbiter)
    {
        if (audio is not { CanNominateContact: true }) return;
        RigidBody first = arbiter.Body1, second = arbiter.Body2;
        if (second == prop.Body && first.Tag is LooseProp) return;
        ref readonly ContactData manifold = ref arbiter.Handle.Data;
        if ((manifold.UsageMask & ContactData.MaskContact0) == 0) return;
        Vector3 offsetFirst = View(manifold.Contact0.RelativePosition1);
        Vector3 point = View(first.Position) + offsetFirst;
        Vector3 offsetSecond = point - View(second.Position);
        Vector3 relative = View(first.Velocity - second.Velocity) + View(first.AngularVelocity).Cross(offsetFirst) -
            View(second.AngularVelocity).Cross(offsetSecond);
        float speed = relative.Dot(View(manifold.Normal));
        if (speed > 1.2f)
            audio.NominateContact(point, prop.Stock.Name,
                speed * Mathf.Clamp(Mathf.Sqrt((float)prop.Body.Mass) * 0.17f, 0.3f, 0.85f));
    }
}
