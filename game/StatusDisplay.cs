using Godot;

namespace FaultlineDemo;

internal partial class StatusDisplay : Control
{
    private static readonly Color Pale = new("#f0eee6");
    private static readonly Color Mist = new("#9caeb8");
    private static readonly Color Aqua = new("#a7e8e1");
    private static readonly Color Gold = new("#ffc07b");
    private static readonly Color BossRed = new("#f27450");
    private static readonly Color Rule = new(0.83f, 0.88f, 0.90f, 0.25f);
    private static readonly Color Outline = new(0.03f, 0.05f, 0.07f, 0.81f);

    private readonly Font heading = DepotTypography.Body;
    private readonly Font mono = DepotTypography.Mono;
    private int intact, total, debris, fractured, shells, magazine;
    private int sentries, standing, grenades;
    private string status = "", target = "", location = "";
    private string? drivenTruck, nearbyTruck;
    private bool cinematic, cursorFree, reloading, establishing, survey, heavyShot, gamepad;
    private bool showFrameRate;
    private double runElapsed;
    private bool runComplete;
    private float focus = 1, rate = 1, hitFlash;
    private float truckSpeed;
    private float? bossHealth;
    private float bossTrail, bossDamageHold;
    private string? notice;

    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;

    internal void ToggleFrameRate()
    {
        showFrameRate = !showFrameRate;
        QueueRedraw();
    }

    internal void Update(int live, int original, int shards, int breaks, string eventText, string? aim,
        bool cinema, bool releasedCursor, int rounds, int capacity, float charge, float timeScale,
        bool loading, float hit, bool intro, bool surveyMode, string region,
        int standingSentries, int sentryTotal, string? vehicle, float speed, string? ridePrompt,
        int grenadeCount, bool heavyImpact, bool controller, string? message, double elapsed, bool completed)
    {
        intact = live;
        total = original;
        debris = shards;
        fractured = breaks;
        status = eventText;
        target = aim ?? "";
        cinematic = cinema;
        cursorFree = releasedCursor;
        shells = rounds;
        magazine = capacity;
        focus = charge;
        rate = timeScale;
        reloading = loading;
        establishing = intro;
        survey = surveyMode;
        location = region;
        runElapsed = elapsed;
        runComplete = completed;
        hitFlash = hit;
        standing = standingSentries;
        sentries = sentryTotal;
        drivenTruck = vehicle;
        truckSpeed = speed;
        nearbyTruck = ridePrompt;
        grenades = grenadeCount;
        heavyShot = heavyImpact;
        gamepad = controller;
        notice = message;
        QueueRedraw();
    }

    internal void UpdateBoss(float? health, float dt)
    {
        if (health is float value)
        {
            if (value <= 0 || bossHealth is not float previous || value > previous)
                bossTrail = value;
            else if (value < previous)
                bossDamageHold = 0.16f;
            bossDamageHold = Mathf.Max(0, bossDamageHold - dt);
            if (bossDamageHold <= 0) bossTrail = Mathf.MoveToward(bossTrail, value, dt * 0.68f);
        }
        else bossDamageHold = 0;
        bossHealth = health;
    }

    public override void _Draw()
    {
        float scale = Mathf.Min(Mathf.Min(Size.X / 1180, Size.Y / 700), 1.5f);
        if (scale <= 0) return;
        DrawSetTransform(Vector2.Zero, 0, Vector2.One * scale);
        float width = Size.X / scale, height = Size.Y / scale;
        const float edge = 38;
        float right = width - edge;
        if (showFrameRate)
        {
            string fps = $"{Engine.GetFramesPerSecond()} FPS";
            Text(mono, fps, right - Measure(mono, fps, 14), 91, 14, Pale);
        }
        if (establishing)
        {
            DrawRect(new Rect2(edge, height - 152, 40, 2), Gold);
            Text(mono, "NIGHT SHIFT   /   BERTH 04", edge, height - 124, 16, Gold);
            Text(DepotTypography.Display, "BREAKWATER", edge - 2, height - 67, 58, Pale);
            return;
        }
        if (survey)
        {
            DrawRect(new Rect2(edge, height - 113, 37, 2), Gold);
            Text(heading, location, edge - 1, height - 66, 31, Pale);
            Text(mono, gamepad ? "VIEW  RETURN TO PLAYER" : "C  RETURN TO PLAYER", edge, height - 41, 14, Mist);
            return;
        }

        if (sentries != 0)
        {
            string tally = standing == 0 ? "SENTRIES CLEARED" : $"SENTRIES  {standing}/{sentries} LEFT";
            Text(mono, tally, right - Measure(mono, tally, 15), 41, 15, standing == 0 ? Gold : Pale);
        }
        long tenths = (long)(runElapsed * 10);
        string timer = $"{(runComplete ? "FINISH" : "TIME")}  {tenths / 600:00}:{tenths / 10 % 60:00}.{tenths % 10}";
        Text(mono, timer, right - Measure(mono, timer, 15), 65, 15, runComplete ? Gold : Mist);

        if (cinematic)
        {
            Text(mono, "STRUCTURE OVERVIEW", edge, height - 84, 15, Gold);
            Text(heading, $"{fractured} fractures   /   {debris} live shards", edge - 1, height - 56, 22, Pale);
            Text(mono, $"STRUCTURE  {intact}/{total}", edge, height - 34, 13, Mist);
            return;
        }

        bool focused = rate < 0.83f;
        Text(mono, location, edge, 41, 14, Mist);
        if (target.Length != 0 && !focused)
            Text(mono, target, edge, 66, 14, Pale);
        if (bossHealth is float health) DrawBoss(width / 2, health);
        float hudY = height - 72;
        Text(mono, focused ? "BULLET TIME" : "FOCUS", edge, hudY, 15, focused ? Aqua : Pale);
        string focusHint = gamepad ? drivenTruck == null ? "HOLD LT" : "B TO TOGGLE" : "HOLD RMB";
        Text(mono, focused ? $"{Mathf.RoundToInt(rate * 100)}% SPEED" : focusHint,
            edge, hudY + 35, 13, focused ? Aqua : Mist);
        DrawRect(new Rect2(edge, hudY + 12, 122, 2), Rule);
        DrawRect(new Rect2(edge, hudY + 12, 122 * focus, 2), Aqua);
        if (drivenTruck != null)
        {
            string name = drivenTruck.ToUpperInvariant();
            Text(mono, name, right - Measure(mono, name, 14), hudY - 7, 14, Gold);
            string speed = $"{Mathf.RoundToInt(Mathf.Abs(truckSpeed) * 3.6f):00}";
            Text(heading, speed, right - 129, hudY + 32, 35, Pale);
            Text(mono, "KM/H", right - 42, hudY + 29, 14, Mist);
            string gear = truckSpeed < -0.5f ? "R" : truckSpeed > 0.5f ? "D" : "N";
            Text(mono, gear, right - 44, hudY + 5, 16, Gold);
            string drivingHelp = gamepad ? "RT / LT  Drive   ·   A  Brake   ·   Y  Get out" :
                "WASD  Drive   ·   Space  Brake   ·   E  Get out";
            Center(mono, cursorFree ? "CLICK TO TAKE CONTROL" : drivingHelp, width / 2, height - 41, 15, Pale);
            if (status is "Brake to get out" or "Find a clear place to get out")
                Center(mono, status, width / 2, height - 65, 15, Gold);
            else if (!cursorFree && notice != null) Center(heading, notice, width / 2, height - 67, 17, Gold);
            return;
        }
        string grenadeButton = gamepad ? "RB" : "G";
        string grenadeLabel = $"{grenadeButton}  GRENADES  {grenades:000}";
        Text(mono, grenadeLabel, right - Measure(mono, grenadeLabel, 14), hudY - 30, 14, grenades > 0 ? Gold : Mist);
        string weaponName = reloading ? "RELOADING" : "SPAS-12";
        Text(mono, weaponName, right - Measure(mono, weaponName, 14), hudY - 7, 14, reloading ? Gold : Pale);
        Text(heading, $"{shells:00}", right - 113, hudY + 31, 35, shells == 0 ? Gold : Pale);
        for (int index = 0; index < magazine; index++)
        {
            float x = right - magazine * 11 + index * 11 + 4;
            DrawRect(new Rect2(x, hudY + 9, 7, 14), index < shells ? Gold : Rule);
            if (index < shells) DrawRect(new Rect2(x, hudY + 22, 7, 2), Pale);
        }

        var middle = new Vector2(width / 2, height / 2);
        Color aim = target.Length == 0 ? new Color(0.90f, 0.95f, 0.98f, 0.77f) : Aqua;
        float gap = (focused ? 6 : 9) + hitFlash * 5;
        Cross(Vector2.Up);
        Cross(Vector2.Down);
        Cross(Vector2.Left);
        Cross(Vector2.Right);
        if (hitFlash > 0)
        {
            Color confirm = new(Gold, hitFlash);
            DrawLine(middle + new Vector2(-6, -6), middle + new Vector2(-11, -11), confirm, 1.8f, true);
            DrawLine(middle + new Vector2(6, -6), middle + new Vector2(11, -11), confirm, 1.8f, true);
            DrawLine(middle + new Vector2(-6, 6), middle + new Vector2(-11, 11), confirm, 1.8f, true);
            DrawLine(middle + new Vector2(6, 6), middle + new Vector2(11, 11), confirm, 1.8f, true);
        }
        if (!cursorFree && nearbyTruck != null)
            Center(mono, $"{(gamepad ? "Y" : "E")}  DRIVE  ·  {nearbyTruck.ToUpperInvariant()}", width / 2, middle.Y + 60, 15, Gold);
        if (!cursorFree && heavyShot && grenades > 0)
            Center(mono, $"HEAVY STRUCTURE  ·  {grenadeButton}  THROW GRENADE", width / 2, height - 93, 15, Gold);

        if (cursorFree)
        {
            Center(heading, "Click to take control", width / 2, height - 93, 22, Pale);
            Center(mono, "WASD Move   ·   LMB Fire   ·   R Reload   ·   G Grenade   ·   Space Jump", width / 2, height - 63, 13, Pale);
            Center(mono, "E Drive   ·   C Overview   ·   Backspace Rebuild", width / 2, height - 41, 13, Mist);
        }
        else if (notice != null) Center(heading, notice, width / 2, height - 42, 18, Gold);

        void Cross(Vector2 direction)
        {
            Vector2 from = middle + direction * gap, to = from + direction * 5;
            DrawLine(from, to, Outline, 3, true);
            DrawLine(from, to, aim, 1.2f, true);
        }
    }

    private void DrawBoss(float center, float health)
    {
        const float barWidth = 340;
        float left = center - barWidth / 2;
        DrawRect(new Rect2(left - 12, 21, barWidth + 24, 58), new Color("#14181de6"));
        string caption = health > 0 ? "FINAL BOSS   /   GATE 04" : "COLOSSUS DESTROYED";
        Center(mono, caption, center, 39, 12, health > 0 ? BossRed : Gold);
        Center(heading, Faultline.BossName, center, 59, 19, Pale);
        DrawRect(new Rect2(left, 67, barWidth, 5), Rule);
        if (bossTrail > 0) DrawRect(new Rect2(left, 67, barWidth * bossTrail, 5), Gold);
        if (health > 0) DrawRect(new Rect2(left, 67, barWidth * health, 5), BossRed);
    }

    private void Text(Font face, string value, float x, float y, int size, Color color) =>
        DrawLabel(face, value, new Vector2(x, y), size, color);

    private void DrawLabel(Font face, string value, Vector2 position, int size, Color color)
    {
        DrawStringOutline(face, position, value, HorizontalAlignment.Left, -1, size, size >= 28 ? 3 : 2, Outline);
        DrawString(face, position, value, HorizontalAlignment.Left, -1, size, color);
    }

    private void Center(Font face, string value, float x, float y, int size, Color color) =>
        Text(face, value, x - Measure(face, value, size) * 0.5f, y, size, color);

    private static float Measure(Font face, string value, int size) =>
        face.GetStringSize(value, HorizontalAlignment.Left, -1, size).X;
}
