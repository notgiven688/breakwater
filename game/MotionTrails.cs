using System.Runtime.InteropServices;
using Godot;
using Jitter2.Dynamics;

namespace FaultlineDemo;

internal partial class MotionTrails : MeshInstance3D
{
    private const int TrailLimit = 36;
    private const int GrenadeSlots = 8;
    private const int SampleLimit = 14;
    private const int VertexCount = TrailLimit * SampleLimit * 2;

    private readonly record struct Sample(Vector3 Position, float Time);

    private sealed class Ribbon
    {
        internal readonly Sample[] Samples = new Sample[SampleLimit];
        internal RigidBody? Body;
        internal int Count, Next;
        internal bool Grenade;

        internal Sample At(int index) => Samples[(Next + SampleLimit - Count + index) % SampleLimit];

        internal void Add(Vector3 position, float time)
        {
            Samples[Next] = new Sample(position, time);
            Next = (Next + 1) % SampleLimit;
            Count = Math.Min(Count + 1, SampleLimit);
        }
    }

    private readonly Ribbon[] ribbons = Enumerable.Range(0, TrailLimit).Select(_ => new Ribbon()).ToArray();
    private readonly Dictionary<RigidBody, Ribbon> tracked = new(TrailLimit);
    private readonly byte[] vertices = new byte[VertexCount * 3 * sizeof(float)];
    private readonly byte[] attributes = new byte[VertexCount * 2 * sizeof(float)];
    private ArrayMesh ribbonMesh = null!;
    private Vector3 eye, viewDirection;
    private float time, lifetime, slowMotion;

    public override void _Ready()
    {
        Name = "Motion trails";
        CastShadow = ShadowCastingSetting.Off;
        Visible = false;

        int[] indices = new int[TrailLimit * (SampleLimit - 1) * 6];
        int next = 0;
        for (int ribbon = 0; ribbon < TrailLimit; ribbon++)
        for (int step = 0; step < SampleLimit - 1; step++)
        {
            int vertex = (ribbon * SampleLimit + step) * 2;
            indices[next++] = vertex;
            indices[next++] = vertex + 1;
            indices[next++] = vertex + 2;
            indices[next++] = vertex + 2;
            indices[next++] = vertex + 1;
            indices[next++] = vertex + 3;
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Godot.Mesh.ArrayType.Max);
        arrays[(int)Godot.Mesh.ArrayType.Vertex] = new Vector3[VertexCount];
        arrays[(int)Godot.Mesh.ArrayType.TexUV] = new Vector2[VertexCount];
        arrays[(int)Godot.Mesh.ArrayType.Index] = indices;
        ribbonMesh = new ArrayMesh { CustomAabb = new Aabb(new Vector3(-96, -24, -96), new Vector3(192, 76, 192)) };
        ribbonMesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays,
            flags: Godot.Mesh.ArrayFormat.FlagUseDynamicUpdate);
        Mesh = ribbonMesh;
        MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://motion_trail.gdshader") };
    }

    internal void BeginFrame(float delta, Camera3D camera, float simulationRate)
    {
        time += delta;
        eye = camera.Position;
        viewDirection = -camera.Basis.Z;
        slowMotion = 1 - Mathf.SmoothStep(0.29f, 0.97f, simulationRate);
        lifetime = Mathf.Lerp(0.17f, 0.44f, slowMotion);
    }

    internal void Track(RigidBody body, float speedThreshold, bool grenade = false)
    {
        float threshold = speedThreshold * Mathf.Lerp(1, 0.71f, slowMotion);
        if (body.Velocity.LengthSquared() < threshold * threshold) return;

        Vector3 position = Faultline.View(body.Position);
        Vector3 offset = position - eye;
        if (offset.LengthSquared() > 38 * 38 || offset.Dot(viewDirection) < -0.15f) return;
        if (!tracked.TryGetValue(body, out Ribbon? ribbon))
        {
            int first = grenade ? 0 : GrenadeSlots;
            int end = grenade ? GrenadeSlots : TrailLimit;
            for (int slot = first; slot < end; slot++)
            {
                if (ribbons[slot].Body != null) continue;
                ribbon = ribbons[slot];
                ribbon.Body = body;
                ribbon.Grenade = grenade;
                tracked.Add(body, ribbon);
                break;
            }
            if (ribbon == null) return;
        }

        if (ribbon.Count != 0)
        {
            Sample latest = ribbon.At(ribbon.Count - 1);
            float gap = position.DistanceSquaredTo(latest.Position);
            if (gap < 0.032f * 0.032f) return;
            // A discontinuity can be a reset or a long gap between rendered frames.
            if (gap > 3.0f * 3.0f || time - latest.Time >= lifetime) ribbon.Count = ribbon.Next = 0;
        }
        ribbon.Add(position, time);
    }

    internal void DrawTrails()
    {
        Span<Vector3> points = MemoryMarshal.Cast<byte, Vector3>(vertices);
        Span<Vector2> uvs = MemoryMarshal.Cast<byte, Vector2>(attributes);
        int used = 0;
        foreach (Ribbon ribbon in ribbons)
        {
            if (ribbon.Body == null) continue;
            while (ribbon.Count > 0 && time - ribbon.At(0).Time >= lifetime) ribbon.Count--;
            if (ribbon.Count == 0)
            {
                tracked.Remove(ribbon.Body);
                ribbon.Body = null;
                ribbon.Next = 0;
                continue;
            }
            if (ribbon.Count < 2) continue;

            int start = used;
            Vector3 previousSide = Vector3.Zero;
            for (int index = 0; index < ribbon.Count; index++)
            {
                Sample sample = ribbon.At(index);
                Vector3 tangent = ribbon.At(Math.Min(index + 1, ribbon.Count - 1)).Position -
                    ribbon.At(Math.Max(index - 1, 0)).Position;
                Vector3 toEye = eye - sample.Position;
                Vector3 side = tangent.Cross(toEye).Normalized();
                if (side.LengthSquared() < 0.1f) side = previousSide;
                if (side.Dot(previousSide) < 0) side = -side;
                previousSide = side;

                float along = (float)index / (ribbon.Count - 1);
                float fade = 1 - (time - sample.Time) / lifetime;
                float strength = 0.94f * fade * fade * Mathf.SmoothStep(0, 0.62f, along);
                strength *= Mathf.Lerp(0.78f, 1.0f, slowMotion);
                float width = (ribbon.Grenade ? 0.087f : 0.064f) * Mathf.Lerp(0.38f, 1, along) +
                    Mathf.Min(0.041f, toEye.Length() * 0.0022f);
                side *= width;
                points[used] = sample.Position - side;
                points[used + 1] = sample.Position + side;
                // The whole part selects the tint. The fractional part controls opacity.
                float glow = strength + (ribbon.Grenade ? 1 : 0);
                uvs[used] = new Vector2(glow, 0);
                uvs[used + 1] = new Vector2(glow, 1);
                used += 2;
            }

            // The unused triangles in this ribbon collapse to its last point.
            int end = start + SampleLimit * 2;
            points.Slice(used, end - used).Fill(ribbon.At(ribbon.Count - 1).Position);
            used = end;
        }

        Visible = used != 0;
        if (!Visible) return;
        points[used..].Clear();
        ribbonMesh.SurfaceUpdateVertexRegion(0, 0, vertices);
        RenderingServer.MeshSurfaceUpdateAttributeRegion(ribbonMesh.GetRid(), 0, 0, attributes);
    }

    internal void Clear()
    {
        tracked.Clear();
        foreach (Ribbon ribbon in ribbons)
        {
            ribbon.Body = null;
            ribbon.Count = ribbon.Next = 0;
        }
        Visible = false;
        time = 0;
    }
}
