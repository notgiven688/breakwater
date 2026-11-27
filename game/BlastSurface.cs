using Godot;
using Jitter2.Collision;
using Jitter2.Collision.Shapes;
using Jitter2.LinearMath;

namespace FaultlineDemo;

internal readonly record struct BlastSurface(Vector3 Center, Vector3 Normal, Vector3 Tangent, Vector2 HalfSize,
    Func<bool>? StillPresent = null)
{
    internal Vector3 Bitangent => Normal.Cross(Tangent);
    internal bool Present => StillPresent?.Invoke() ?? true;
    internal float Distance(Vector3 point) => Normal.Dot(point - Center);

    internal bool ContainsProjection(Vector3 point, float margin = 0)
    {
        Vector3 offset = point - Center;
        return Mathf.Abs(offset.Dot(Tangent)) <= HalfSize.X + margin &&
            Mathf.Abs(offset.Dot(Bitangent)) <= HalfSize.Y + margin;
    }
}

public partial class Faultline
{
    private const float BlastSurfaceReach = 2.05f;
    private static readonly Vector3[] BlastSurfaceDirections =
        [Vector3.Down, Vector3.Left, Vector3.Right, Vector3.Forward, Vector3.Back, Vector3.Up];

    private void PresentGrenadeBlast(Vector3 at)
    {
        if (effects == null) return;
        Vector3 center = at + Vector3.Up * 0.18f;
        var nearby = new List<BlastSurface>(3);
        foreach (Vector3 direction in BlastSurfaceDirections)
        {
            if (!world.DynamicTree.RayCast(Physics(center), Physics(direction), BlastSurfaceReach, IsGeometry, HasWideFace,
                    out var proxy, out JVector normal, out float distance) || proxy is not RigidBodyShape hit)
                continue;
            BlastSurface face = FaceFor(hit, View(normal));
            if (nearby.Any(other => other.Normal.Dot(face.Normal) > 0.98f &&
                Mathf.Abs(other.Distance(face.Center)) < 0.14f)) continue;
            Vector3 point = center + direction * distance;
            if (hit.RigidBody.Tag is Scenery receiver && !BlastBlocked(center, point, receiver.Body))
                ScorchBlastSurface(receiver.Visual, receiver.Body, point, face.Normal, distance);
            nearby.Add(hit.RigidBody.Tag is Piece piece
                ? face with { StillPresent = () => piece.Anchored && !piece.Removed }
                : face);
        }
        effects.Detonation(at, nearby.OrderBy(face => face.Distance(center)).Take(ArenaEffects.BlastSurfaceLimit).ToArray());

        bool IsGeometry(IDynamicTreeProxy proxy) =>
            proxy is RigidBodyShape shape &&
            shape is (BoxShape or TransformedShape { OriginalShape: BoxShape }) &&
            (shape.RigidBody.Tag is Scenery fixedShape && fixedShape.Stock != glass ||
             shape.RigidBody.Tag is Piece { Anchored: true, Removed: false } piece && piece.Stock != glass);

        static bool HasWideFace(DynamicTree.RayCastResult result)
        {
            Vector3 normal = View(result.Normal);
            if (normal.IsZeroApprox() || result.Entity is not RigidBodyShape hit) return false;
            BlastSurface face = FaceFor(hit, normal);
            return face.HalfSize.X >= 0.47f && face.HalfSize.Y >= 0.47f;
        }
    }

    private static BlastSurface FaceFor(RigidBodyShape shape, Vector3 normal)
    {
        var basis = new Basis(View(shape.RigidBody.Orientation));
        Vector3 center = View(shape.RigidBody.Position);
        if (shape is TransformedShape transformed)
        {
            center += basis * View(transformed.Translation);
            JMatrix matrix = transformed.Transformation;
            basis *= new Basis(View(JVector.Transform(JVector.UnitX, matrix)),
                View(JVector.Transform(JVector.UnitY, matrix)), View(JVector.Transform(JVector.UnitZ, matrix)));
            shape = transformed.OriginalShape;
        }
        Vector3 half = View(((BoxShape)shape).Size) * 0.5f;
        Vector3 local = basis.Transposed() * normal;
        int axis = (int)local.Abs().MaxAxisIndex();
        int tangent = (axis + 1) % 3, width = (axis + 2) % 3;
        Vector3 onFace = center + basis[axis] * (Mathf.Sign(local[axis]) * half[axis]);
        return new BlastSurface(onFace, normal, basis[tangent].Normalized(),
            new Vector2(half[tangent] * basis[tangent].Length(), half[width] * basis[width].Length()));
    }
}
