using System.Diagnostics;
using System.Reflection;
using Godot;
using Jitter2;

namespace FaultlineDemo;

public partial class Faultline
{
    private WelcomeMenu? welcome;
    private float menuClock;
    private bool hasStarted, menuShowcase, settingsShowcase;
    private Input.MouseModeEnum mouseModeBeforePause;
    private CanvasLayer bossFadeLayer = null!;
    private ColorRect bossWhiteout = null!;
    private Tween? bossResetTween;

    private void AddPhysicsBuildWarning()
    {
        if (typeof(World).Assembly.GetCustomAttribute<DebuggableAttribute>()?.IsJITOptimizerDisabled != true)
            return;

        var layer = new CanvasLayer { Layer = 6 };
        AddChild(layer);
        var banner = new CenterContainer { Name = "PhysicsBuildWarning", MouseFilter = Control.MouseFilterEnum.Ignore };
        layer.AddChild(banner);
        banner.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        banner.OffsetTop = banner.OffsetBottom = 14;

        var card = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        card.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.13f, 0.085f, 0.05f, 0.94f),
            BorderColor = new Color("#a57743"),
            BorderWidthBottom = 1,
            ContentMarginLeft = 12, ContentMarginRight = 12,
            ContentMarginTop = 5, ContentMarginBottom = 5
        });
        banner.AddChild(card);
        var label = new Label { Text = "JITTER2 DEBUG BUILD  ·  PHYSICS TIMINGS MAY BE SLOWER" };
        label.AddThemeFontOverride("font", DepotTypography.Mono);
        label.AddThemeFontSizeOverride("font_size", 14);
        label.AddThemeColorOverride("font_color", Amber);
        card.AddChild(label);
    }

    private void SetUpWelcome()
    {
        bool scripted = showcase || rangeShowcase || yardShowcase || mannequinShowcase || truckShowcase ||
            grenadeShowcase || curtainShowcase;
        bool menuCapture = (menuShowcase || settingsShowcase) && !scripted;
        if (smoke || (capturePath != null && !menuCapture)) return;

        var layer = new CanvasLayer { Layer = 5 };
        AddChild(layer);
        welcome = new WelcomeMenu
        {
            ProcessMode = ProcessModeEnum.Always,
            InitialPhysicsTimings = scripted || showPhysicsTimings ? showPhysicsTimings : null,
            MotionBlurAvailable = motionBlur != null
        };
        welcome.StartRequested += EnterDepot;
        welcome.EndRequested += () => Shutdown();
        welcome.PhysicsTimingsChanged += SetPhysicsTimings;
        welcome.MotionBlurChanged += SetMotionBlur;
        layer.AddChild(welcome);
        SetMotionBlur(welcome.MotionBlurPercent);
        welcome.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        if (scripted)
        {
            hasStarted = true;
            welcome.Hide();
            return;
        }
        SetPhysicsTimings(welcome.PhysicsTimingsEnabled);
        ShowWelcome();
        if (settingsShowcase) welcome.ShowSettings();
    }

    private void EnterDepot()
    {
        if (quitting) return;
        bool starting = !hasStarted;
        hasStarted = true;
        welcome?.Hide();
        bossFadeLayer.Show();
        hud?.Show();
        SetPhysicsTimings(showPhysicsTimings);
        Input.MouseMode = starting ? Input.MouseModeEnum.Captured : mouseModeBeforePause;
        GetTree().Paused = false;
        if (!starting) return;
        audio?.StartMusic();
        camera.Fov = 74;
        camera.Transform = cameraPose;
    }

    private void ShowWelcome()
    {
        if (welcome == null) return;
        motionBlur?.ResetHistory();
        pendingShotUntil = float.NegativeInfinity;
        bossFadeLayer.Hide();
        if (hasStarted)
        {
            mouseModeBeforePause = Input.MouseMode;
            GetTree().Paused = true;
        }
        else weapon?.SetVisible(false);
        Input.MouseMode = Input.MouseModeEnum.Visible;
        hud?.Hide();
        timingGraph?.Hide();
        welcome.ShowHome(hasStarted);
    }

    private void BuildBossWhiteout()
    {
        bossFadeLayer = new CanvasLayer { Name = "Boss transition", Layer = 8 };
        AddChild(bossFadeLayer);
        bossWhiteout = new ColorRect
        {
            Name = "Whiteout", Color = new Color(Colors.White, 0), Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        bossFadeLayer.AddChild(bossWhiteout);
        bossWhiteout.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    private void QueueBossReset()
    {
        if (bossResetTween != null || quitting) return;
        Tween tween = CreateTween().SetPauseMode(Tween.TweenPauseMode.Bound)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        bossResetTween = tween;
        tween.TweenInterval(1.85);
        tween.TweenCallback(Callable.From(bossWhiteout.Show));
        tween.TweenProperty(bossWhiteout, "color:a", 1.0f, 1.05);
        tween.TweenInterval(0.15);
        tween.TweenCallback(Callable.From(RebuildArena));
        tween.TweenInterval(0.23);
        tween.TweenProperty(bossWhiteout, "color:a", 0.0f, 0.85);
        tween.TweenCallback(Callable.From(() =>
        {
            bossWhiteout.Hide();
            bossResetTween = null;
        }));
    }

    private void CancelBossReset()
    {
        if (bossResetTween == null) return;
        bossResetTween.Kill();
        bossResetTween = null;
        bossWhiteout.Color = new Color(Colors.White, 0);
        bossWhiteout.Hide();
    }

    private void SetMotionBlur(double percent)
    {
        motionBlurStrength = (float)percent / 100;
        if (motionBlur != null) motionBlur.Enabled = motionBlurStrength > 0;
    }

    private void UpdateWelcome(float delta)
    {
        menuClock += delta;
        Vector3 viewpoint = new(-9.3f + Mathf.Sin(menuClock * 0.15f) * 1.05f, 4.45f, 25.2f);
        camera.Transform = new Transform3D(Basis.Identity, viewpoint)
            .LookingAt(new Vector3(-1.82f, 3.18f, 6.20f), Vector3.Up);
        camera.Fov = 66;
        weather?.Animate(delta, 1);
        audio?.Advance(delta, camera.Position, 1);
        focusTint?.SetShaderParameter("amount", 0);
        if (!captureStarted && capturePath != null && menuClock >= captureTime)
        {
            captureStarted = true;
            SaveCapture();
        }
    }
}
