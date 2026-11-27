using Godot;

namespace FaultlineDemo;

public partial class Faultline
{
    private const uint ReflectionCaptureLayer = 1u << 1;
    private const string ExcludeFromReflectionCapture = "exclude_from_reflection_capture";

    private sealed class ProbeCapture(ReflectionProbe node)
    {
        public readonly ReflectionProbe Node = node;
        public readonly Vector3 Position = node.Position;
        public float RefreshAt = float.PositiveInfinity;
    }

    private readonly List<ProbeCapture> reflectionProbes = [];
    private float nextReflectionRefresh;

    private void ClearReflectionProbes()
    {
        foreach (ProbeCapture capture in reflectionProbes)
        {
            capture.Node.Hide();
            capture.Node.QueueFree();
        }
        reflectionProbes.Clear();
        nextReflectionRefresh = 0;
    }

    private void BuildReflectionProbes()
    {
        if (smoke) return;
        SetReflectionCapture(customsFloor.Visual, true);
        foreach (Piece piece in pieces)
            if (piece.Anchored) SetReflectionCapture(piece.Visual, true);
        foreach (Node node in dockyard.GetChildren())
            if (!trucks.Any(truck => truck.Visual == node)) SetReflectionCapture(node, true);

        var root = new Node3D { Name = "Reflection probes" };
        construction.AddChild(root);
        Add("Customs hall", new(0, 2.0f, 7.2f), new(22.1f, 10.1f, 20.2f), 28, 3.0f, 0.91f, true);
        Add("Open berth", new(0, 2.0f, -8.6f), new(22.1f, 10.1f, 20.9f), 32, 3.5f, 0.87f);
        Add("West truck court", new(-9.2f, 1.8f, 30.9f), new(31.0f, 9.4f, 27.8f), 37, 5.1f, 0.93f);
        Add("East truck court", new(15.8f, 1.8f, 30.9f), new(31.0f, 9.4f, 27.8f), 37, 5.1f, 0.93f);
        Add("Maintenance shed", new(36.7f, 1.9f, 2.05f), new(21.9f, 8.6f, 22.7f), 27, 3.5f, 0.88f);

        void Add(string name, Vector3 position, Vector3 size, float distance, float blend, float intensity,
            bool interior = false)
        {
            var probe = new ReflectionProbe
            {
                Name = name, Position = position, Size = size, OriginOffset = Vector3.Down * 0.24f,
                MaxDistance = distance, Intensity = intensity, BlendDistance = blend,
                AmbientMode = ReflectionProbe.AmbientModeEnum.Disabled, Interior = interior,
                BoxProjection = true, UpdateMode = ReflectionProbe.UpdateModeEnum.Once,
                CullMask = ReflectionCaptureLayer, MeshLodThreshold = 2
            };
            root.AddChild(probe);
            reflectionProbes.Add(new ProbeCapture(probe));
        }
    }

    private static void SetReflectionCapture(Node node, bool capture)
    {
        if (node.IsInGroup(ExcludeFromReflectionCapture)) return;
        if (node is MeshInstance3D or Light3D or Label3D)
        {
            var visible = (VisualInstance3D)node;
            visible.Layers = capture ? visible.Layers | ReflectionCaptureLayer : visible.Layers & ~ReflectionCaptureLayer;
        }
        foreach (Node child in node.GetChildren()) SetReflectionCapture(child, capture);
    }

    private void ReflectionGeometryChanged(Piece piece)
    {
        if ((piece.Visual.Layers & ReflectionCaptureLayer) == 0) return;
        SetReflectionCapture(piece.Visual, false);
        Vector3 position = piece.Visual.Position;
        foreach (ProbeCapture capture in reflectionProbes)
        {
            // Long roof trusses can reach the cubemap even when their centers are outside it.
            float range = capture.Node.MaxDistance + 12;
            if (capture.Position.DistanceSquaredTo(position) < range * range)
                capture.RefreshAt = presentationTime + 0.45f;
        }
    }

    private void RefreshReflections()
    {
        if (presentationTime < nextReflectionRefresh) return;
        foreach (ProbeCapture capture in reflectionProbes)
        {
            if (presentationTime < capture.RefreshAt) continue;
            capture.RefreshAt = float.PositiveInfinity;
            nextReflectionRefresh = presentationTime + 0.28f;
            // A transform change queues a new capture in Update Once mode.
            capture.Node.Position = capture.Node.Position == capture.Position
                ? capture.Position + Vector3.Right * 0.003f : capture.Position;
            return;
        }
    }
}
