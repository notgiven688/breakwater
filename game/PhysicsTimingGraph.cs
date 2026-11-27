using Godot;
using TreeTime = Jitter2.Collision.DynamicTree.Timings;
using WorldTime = Jitter2.World.Timings;

namespace FaultlineDemo;

internal sealed partial class PhysicsTimingGraph : Control
{
    private const int HistoryLength = 240;
    private const int SeriesCount = 6;
    private const int PointsPerSeries = HistoryLength * 2;
    private const float Width = 510;
    private const float Height = 352;
    private static readonly Color Ink = new("#edf2ee");
    private static readonly Color Muted = new("#a3b8bf");
    private static readonly Color Grid = new(0.47f, 0.66f, 0.71f, 0.21f);
    private static readonly Color Accent = new("#8ae6df");
    private static readonly Color Warm = new("#ffc17c");

    private readonly record struct Series(string Name, Color Color);

    private static readonly Series[] WorldSeries =
    [
        new("Solve", new Color("#58cec9")),
        new("Narrow phase", new Color("#f2b879")),
        new("Broad phase", new Color("#a7a9f5")),
        new("Update bodies", new Color("#77be9d")),
        new("Contact upkeep", new Color("#e8889f")),
        new("Step callbacks", new Color("#8ba5ba"))
    ];

    private static readonly Series[] TreeSeries =
    [
        new("Prune pairs", new Color("#f2b879")),
        new("Update bounds", new Color("#58cec9")),
        new("Scan moved", new Color("#a7a9f5")),
        new("Reinsert proxies", new Color("#77be9d")),
        new("Find overlaps", new Color("#e8889f")),
        new("Optimize tree", new Color("#8ba5ba"))
    ];

    private sealed class History
    {
        private readonly float[] values = new float[HistoryLength * SeriesCount];
        private readonly float[] totals = new float[HistoryLength];
        private readonly double[] sums = new double[SeriesCount];
        private double totalSum;
        private int next;

        internal int Count { get; private set; }
        internal float Average => Count == 0 ? 0 : (float)(totalSum / Count);
        internal float Latest => Count == 0 ? 0 : totals[(next + HistoryLength - 1) % HistoryLength];

        internal float Peak
        {
            get
            {
                float peak = 0;
                for (int i = 0; i < Count; i++) peak = Mathf.Max(peak, totals[i]);
                return peak;
            }
        }

        internal void Add(ReadOnlySpan<float> stages)
        {
            int start = next * SeriesCount;
            float total = 0;
            bool full = Count == HistoryLength;
            for (int i = 0; i < SeriesCount; i++)
            {
                if (full) sums[i] -= values[start + i];
                float stage = stages[i];
                values[start + i] = stage;
                sums[i] += stage;
                total += stage;
            }
            if (full) totalSum -= totals[next];
            else Count++;
            totals[next] = total;
            totalSum += total;
            next = (next + 1) % HistoryLength;
        }

        internal ReadOnlySpan<float> At(int index) =>
            values.AsSpan(((next + HistoryLength - Count + index) % HistoryLength) * SeriesCount, SeriesCount);

        internal float Mean(int series) => Count == 0 ? 0 : (float)(sums[series] / Count);

        internal void Clear()
        {
            next = Count = 0;
            totalSum = 0;
            Array.Clear(sums);
        }
    }

    private readonly Font mono = DepotTypography.Mono;
    private readonly Font figures = DepotTypography.Body;
    private readonly StyleBoxFlat frame = new()
    {
        BgColor = new Color(0.033f, 0.064f, 0.084f, 0.94f),
        BorderColor = new Color(0.39f, 0.65f, 0.66f, 0.48f),
        BorderWidthLeft = 1, BorderWidthTop = 1, BorderWidthRight = 1, BorderWidthBottom = 1,
        CornerRadiusTopLeft = 10, CornerRadiusTopRight = 10, CornerRadiusBottomLeft = 10, CornerRadiusBottomRight = 10,
        ShadowColor = new Color(0, 0, 0, 0.43f), ShadowSize = 7, ShadowOffset = new Vector2(0, 4)
    };

    private readonly History world = new(), tree = new();
    private readonly Vector2[] columns = new Vector2[SeriesCount * PointsPerSeries];
    private readonly Vector2[] ridge = new Vector2[HistoryLength];
    private bool showTree, gamepadPrompts;

    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;

    internal void SetGamepadPrompts(bool enabled)
    {
        gamepadPrompts = enabled;
        QueueRedraw();
    }

    internal void SetTreeView(bool enabled)
    {
        showTree = enabled;
        QueueRedraw();
    }

    internal void ToggleView() => SetTreeView(!showTree);

    internal void ResetHistory()
    {
        world.Clear();
        tree.Clear();
        QueueRedraw();
    }

    internal void Record(ReadOnlySpan<double> step, ReadOnlySpan<double> broadPhase)
    {
        Span<float> stages = stackalloc float[SeriesCount]
        {
            (float)step[(int)WorldTime.Solve],
            (float)step[(int)WorldTime.NarrowPhase],
            (float)step[(int)WorldTime.BroadPhase],
            (float)step[(int)WorldTime.UpdateBodies],
            (float)(step[(int)WorldTime.AddArbiter] + step[(int)WorldTime.RemoveArbiter] + step[(int)WorldTime.CheckDeactivation]),
            (float)(step[(int)WorldTime.PreStep] + step[(int)WorldTime.PostStep])
        };
        world.Add(stages);
        stages[0] = (float)broadPhase[(int)TreeTime.PruneInvalidPairs];
        stages[1] = (float)broadPhase[(int)TreeTime.UpdateBoundingBoxes];
        stages[2] = (float)broadPhase[(int)TreeTime.ScanMoved];
        stages[3] = (float)broadPhase[(int)TreeTime.UpdateProxies];
        stages[4] = (float)broadPhase[(int)TreeTime.ScanOverlaps];
        stages[5] = (float)broadPhase[(int)TreeTime.Optimize];
        tree.Add(stages);
        QueueRedraw();
    }

    public override void _Draw()
    {
        float scale = Mathf.Min(Mathf.Min(Size.X / 1300, Size.Y / 860), 1.10f);
        if (scale <= 0) return;
        float hudScale = Mathf.Min(Mathf.Min(Size.X / 1180, Size.Y / 700), 1.5f);
        DrawSetTransform(new Vector2(38, 88) * hudScale, 0, Vector2.One * scale);
        DrawStyleBox(frame, new Rect2(0, 0, Width, Height));
        Text(mono, "JITTER2 / PHYSICS TIMINGS", 20, 30, 20, Accent);
        Right(mono, gamepadPrompts ? "D-PAD LEFT  HIDE" : "F2  HIDE", Width - 19, 30, 14, Muted);

        History timing = showTree ? tree : world;
        Series[] series = showTree ? TreeSeries : WorldSeries;
        float peak = timing.Peak;
        float budget = 1000f / Engine.PhysicsTicksPerSecond;
        Metric(showTree ? "BROAD PHASE" : "WORLD STEP", timing.Latest, 20, !showTree && timing.Latest > budget ? Warm : Ink);
        Metric("AVERAGE", timing.Average, 181, Ink);
        Metric("PEAK", peak, 345, Ink);
        DrawLine(new Vector2(20, 104), new Vector2(490, 104), Grid);

        var plot = new Rect2(68, 123, 421, 112);
        DrawChart(plot, timing, series, GraphMax(peak), budget);
        float span = (HistoryLength - 1f) / Engine.PhysicsTicksPerSecond;
        Text(mono, $"−{span:0.0} s", plot.Position.X, 252, 13, Muted);
        Right(mono, "NOW", plot.End.X, 252, 13, Muted);

        for (int i = 0; i < SeriesCount; i++)
        {
            int column = i % 2;
            float x = 20 + column * 246;
            float baseline = 275 + (i / 2) * 18;
            DrawRect(new Rect2(x, baseline - 9, 7, 7), series[i].Color);
            Text(mono, series[i].Name, x + 14, baseline, 14, Ink);
            Right(mono, $"{timing.Mean(i):0.000} ms", x + 220, baseline, 13, Muted);
        }

        DrawLine(new Vector2(20, 323), new Vector2(490, 323), Grid);
        string viewKey = gamepadPrompts ? "R3" : "F4";
        Text(mono, $"{viewKey}  {(showTree ? "WORLD STEP" : "BROAD PHASE")}", 20, 340, 13, Accent);
        Right(mono, $"TICK BUDGET  {budget:0.00} ms", 490, 340, 13, Muted);
    }

    private void DrawChart(Rect2 plot, History timing, Series[] series, float maximum, float budget)
    {
        DrawRect(plot, new Color(0.018f, 0.039f, 0.057f, 0.87f));
        for (int i = 0; i < 5; i++)
        {
            float y = plot.Position.Y + plot.Size.Y * i / 4;
            DrawLine(new Vector2(plot.Position.X, y), new Vector2(plot.End.X, y), Grid);
            if (i % 2 == 0) Right(mono, $"{maximum * (1 - i / 4f):0.##} ms", plot.Position.X - 8, y + 4, 13, Muted);
        }
        for (int i = 1; i < 4; i++)
        {
            float x = plot.Position.X + plot.Size.X * i / 4;
            DrawLine(new Vector2(x, plot.Position.Y), new Vector2(x, plot.End.Y), Grid);
        }

        if (timing.Count == 0)
        {
            Text(mono, "WAITING FOR FIRST STEP", plot.Position.X + 14, plot.Position.Y + 59, 12, Muted);
            return;
        }

        float pitch = plot.Size.X / HistoryLength;
        float start = plot.End.X - (timing.Count - 0.5f) * pitch;
        float gain = plot.Size.Y / maximum;
        for (int i = 0; i < timing.Count; i++)
        {
            ReadOnlySpan<float> step = timing.At(i);
            float x = start + i * pitch;
            float y = plot.End.Y;
            for (int stage = 0; stage < SeriesCount; stage++)
            {
                float top = y - step[stage] * gain;
                int point = stage * PointsPerSeries + 2 * i;
                columns[point] = new Vector2(x, y);
                columns[point + 1] = new Vector2(x, top);
                y = top;
            }
            ridge[i] = new Vector2(x, y);
        }

        for (int stage = 0; stage < SeriesCount; stage++)
            DrawMultiline(columns.AsSpan(stage * PointsPerSeries, timing.Count * 2),
                new Color(series[stage].Color, 0.80f), pitch);
        if (!showTree && budget < maximum)
        {
            float y = plot.End.Y - budget * gain;
            DrawDashedLine(new Vector2(plot.Position.X, y), new Vector2(plot.End.X, y),
                new Color(Warm, 0.8f), 1, 5);
        }
        if (timing.Count > 1) DrawPolyline(ridge.AsSpan(0, timing.Count), new Color(0.88f, 0.98f, 0.96f, 0.88f), 1.25f, true);
        DrawCircle(ridge[timing.Count - 1], 2.5f, Ink, antialiased: true);
    }

    private static float GraphMax(float peak)
    {
        float need = Mathf.Max(peak * 1.10f, 0.10f);
        float power = Mathf.Pow(10, Mathf.Floor(Mathf.Log(need) / Mathf.Log(10)));
        float normalized = need / power;
        return power * (normalized <= 1 ? 1 : normalized <= 2 ? 2 : normalized <= 5 ? 5 : 10);
    }

    private void Metric(string name, float value, float x, Color color)
    {
        Text(mono, name, x, 56, 13, Muted);
        string number = $"{value:0.000}";
        Text(figures, number, x - 1, 91, 35, color);
        Text(mono, "ms", x + Measure(figures, number, 35) + 6, 89, 14, Muted);
    }

    private void Right(Font font, string text, float x, float baseline, int size, Color color) =>
        Text(font, text, x - Measure(font, text, size), baseline, size, color);

    private void Text(Font font, string text, float x, float baseline, int size, Color color) =>
        DrawString(font, new Vector2(x, baseline), text, HorizontalAlignment.Left, -1, size, color);

    private static float Measure(Font font, string text, int size) =>
        font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
}
