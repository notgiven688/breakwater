using Godot;

namespace FaultlineDemo;

internal sealed partial class WelcomeMenu : Control
{
    private const string PreferencesPath = "user://breakwater.cfg";
    private static readonly Color Ink = new("#f3eee3");
    private static readonly Color Quiet = new("#b4c6cd");
    private static readonly Color Accent = new("#f4b66f");
    private readonly Font display = DepotTypography.Display;
    private readonly Font body = DepotTypography.Body;
    private readonly Font mono = DepotTypography.Mono;
    private readonly ConfigFile preferences = new();
    private Control panel = null!;
    private VBoxContainer heading = null!, home = null!, settings = null!, controls = null!;
    private Button start = null!, settingsButton = null!, controlsButton = null!;
    private HSlider volume = null!, musicVolume = null!, sensitivity = null!, gamepadSensitivity = null!;
    private HSlider? motionBlur;
    private CheckButton fullscreen = null!, physicsTimings = null!, invertGamepadY = null!;
    private bool inRun, settingsReady;

    internal event Action? StartRequested;
    internal event Action? EndRequested;
    internal event Action<bool>? PhysicsTimingsChanged;
    internal event Action<double>? MotionBlurChanged;
    internal bool? InitialPhysicsTimings { get; init; }
    internal bool MotionBlurAvailable { get; init; }
    internal double MotionBlurPercent => motionBlur?.Value ?? 0;
    internal float LookSensitivity => (float)sensitivity.Value;
    internal float GamepadLookSensitivity => (float)gamepadSensitivity.Value;
    internal bool InvertGamepadLook => invertGamepadY.ButtonPressed;
    internal bool PhysicsTimingsEnabled => physicsTimings.ButtonPressed;
    internal void SetPhysicsTimings(bool visible) => physicsTimings.ButtonPressed = visible;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        var backdrop = new ColorRect
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://menu_backdrop.gdshader") }
        };
        AddChild(backdrop);
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        panel = new Control { MouseFilter = MouseFilterEnum.Ignore, Size = new Vector2(690, 440) };
        AddChild(panel);

        heading = new VBoxContainer { Position = Vector2.Zero, MouseFilter = MouseFilterEnum.Ignore };
        heading.AddThemeConstantOverride("separation", 1);
        panel.AddChild(heading);
        heading.AddChild(Text("JITTER2  PHYSICS DEMO", mono, 19, Accent));
        heading.AddChild(Text("BREAKWATER", display, 96, Ink));
        heading.AddChild(new ColorRect { Color = new Color(Accent, 0.64f), CustomMinimumSize = new Vector2(44, 2),
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin, MouseFilter = MouseFilterEnum.Ignore });

        home = new VBoxContainer { Position = new Vector2(1, 177), CustomMinimumSize = new Vector2(312, 0) };
        home.AddThemeConstantOverride("separation", 9);
        panel.AddChild(home);
        start = HomeButton("Start", () => StartRequested?.Invoke(), primary: true);
        settingsButton = HomeButton("Settings", ShowSettings);
        home.AddChild(start);
        home.AddChild(settingsButton);
        creditsButton = HomeButton("Credits", ShowCredits);
        home.AddChild(creditsButton);
        home.AddChild(HomeButton("End", () => EndRequested?.Invoke()));

        settings = new VBoxContainer { Position = new Vector2(1, 173), CustomMinimumSize = new Vector2(360, 0) };
        settings.AddThemeConstantOverride("separation", 11);
        panel.AddChild(settings);
        settings.AddChild(Text("SETTINGS", mono, 17, Quiet));
        volume = AddSlider(settings, "Master volume", 0, 100, 1, "%", value =>
        {
            AudioServer.SetBusMute(0, value == 0);
            if (value > 0) AudioServer.SetBusVolumeDb(0, Mathf.LinearToDb((float)value / 100));
            Save("volume", value);
        });
        musicVolume = AddSlider(settings, "Music volume", 0, 100, 1, "%", value =>
        {
            DepotAudio.SetMusicVolume(value);
            Save("music_volume", value);
        });
        sensitivity = AddSlider(settings, "Mouse sensitivity", 0.35, 2.4, 0.05, "×", value => Save("sensitivity", value));
        if (MotionBlurAvailable)
            motionBlur = AddSlider(settings, "Motion blur", 0, 100, 5, "%", value =>
            {
                MotionBlurChanged?.Invoke(value);
                Save("motion_blur", value);
            });
        fullscreen = AddToggle(settings, "Fullscreen");
        physicsTimings = AddToggle(settings, "Physics timings");
        controlsButton = MenuButton("Controls", ShowControls);
        settings.AddChild(controlsButton);
        settings.AddChild(MenuButton("Back", () =>
        {
            ShowHome(inRun);
            settingsButton.GrabFocus();
        }));
        BuildControlsPage();
        BuildCreditsPage();

        preferences.Load(PreferencesPath);
        volume.Value = Mathf.Clamp((float)preferences.GetValue("settings", "volume", 100.0).AsDouble(), 0, 100);
        musicVolume.Value = Mathf.Clamp((float)preferences.GetValue("settings", "music_volume", 100.0).AsDouble(), 0, 100);
        sensitivity.Value = Mathf.Clamp((float)preferences.GetValue("settings", "sensitivity", 1.0).AsDouble(), 0.35f, 2.4f);
        if (motionBlur != null)
            motionBlur.Value = Mathf.Clamp((float)preferences.GetValue("settings", "motion_blur",
                DepotMotionBlur.DefaultStrength * 100.0).AsDouble(), 0, 100);
        gamepadSensitivity.Value = Mathf.Clamp((float)preferences.GetValue("settings", "gamepad_sensitivity", 1.0).AsDouble(), 0.35f, 2.4f);
        invertGamepadY.ButtonPressed = preferences.GetValue("settings", "gamepad_invert_y", false).AsBool();
        invertGamepadY.Toggled += value => Save("gamepad_invert_y", value);
        AudioServer.SetBusMute(0, volume.Value == 0);
        if (volume.Value > 0) AudioServer.SetBusVolumeDb(0, Mathf.LinearToDb((float)volume.Value / 100));
        DepotAudio.SetMusicVolume(musicVolume.Value);
        fullscreen.ButtonPressed = preferences.GetValue("settings", "fullscreen", false).AsBool();
        if (fullscreen.ButtonPressed) ApplyFullscreen(true);
        fullscreen.Toggled += value => { ApplyFullscreen(value); Save("fullscreen", value); };
        physicsTimings.ButtonPressed = InitialPhysicsTimings ?? preferences.GetValue("settings", "physics_timings", false).AsBool();
        physicsTimings.Toggled += value =>
        {
            PhysicsTimingsChanged?.Invoke(value);
            Save("physics_timings", value);
        };
        settingsReady = true;
        Resized += PlacePanel;
        PlacePanel();
        ShowHome(false);
    }

    internal void ShowHome(bool hasStarted)
    {
        inRun = hasStarted;
        Show();
        start.Text = hasStarted ? "Resume" : "Start";
        home.Show();
        settings.Hide();
        controls.Hide();
        credits.Hide();
        PlacePanel();
        if (IsVisibleInTree()) start.GrabFocus();
    }

    internal void ShowSettings()
    {
        home.Hide();
        controls.Hide();
        credits.Hide();
        settings.Show();
        PlacePanel();
        if (IsVisibleInTree()) volume.GrabFocus();
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (!IsVisibleInTree() || input.IsEcho() ||
            !(input.IsActionPressed(GameControls.MenuBack) || input.IsActionPressed(GameControls.Pause))) return;
        GetViewport().SetInputAsHandled();
        Cancel();
    }

    private void Cancel()
    {
        if (credits.Visible)
        {
            ShowHome(inRun);
            creditsButton.GrabFocus();
        }
        else if (controls.Visible)
        {
            ShowSettings();
            controlsButton.GrabFocus();
        }
        else if (settings.Visible)
        {
            ShowHome(inRun);
            settingsButton.GrabFocus();
        }
        else if (inRun) StartRequested?.Invoke();
    }

    private void PlacePanel()
    {
        VBoxContainer page = credits.Visible ? credits : controls.Visible ? controls : settings.Visible ? settings : home;
        Vector2 minimum = page.GetCombinedMinimumSize() + page.Position;
        float width = Mathf.Max(minimum.X, heading.GetCombinedMinimumSize().X);
        float scale = Mathf.Min(Mathf.Min(Size.X * 0.858f / width, Size.Y * 0.84f / minimum.Y), 1.16f);
        if (scale <= 0) return;
        panel.Scale = Vector2.One * scale;
        float y = Mathf.Clamp((Size.Y - minimum.Y * scale) * 0.46f, Size.Y * 0.08f, Size.Y * 0.23f);
        panel.Position = new Vector2(Size.X * 0.071f, y);
    }

    private void ShowControls()
    {
        settings.Hide();
        controls.Show();
        PlacePanel();
        if (IsVisibleInTree()) gamepadSensitivity.GrabFocus();
    }

    private void BuildControlsPage()
    {
        controls = new VBoxContainer { Position = new Vector2(1, 168), CustomMinimumSize = new Vector2(1060, 0) };
        controls.AddThemeConstantOverride("separation", 10);
        panel.AddChild(controls);
        controls.AddChild(Text("CONTROLS", mono, 17, Quiet));
        var tables = new HBoxContainer();
        tables.AddThemeConstantOverride("separation", 16);
        controls.AddChild(tables);

        (string Name, string Key, string Pad) Binding(string label, StringName action) =>
            (label, GameControls.KeyboardBinding(action), GameControls.PadBinding(action));

        var onFoot = new (string Name, string Key, string Pad)[]
        {
            ("Move", "WASD", "Left stick"),
            ("Look", "Mouse", "Right stick"),
            Binding("Sprint", GameControls.Sprint),
            Binding("Jump", GameControls.JumpBrake),
            Binding("Fire shotgun", GameControls.Fire),
            Binding("Reload", GameControls.Reload),
            Binding("Throw grenade", GameControls.Grenade),
            ("Hold bullet time", GameControls.KeyboardBinding(GameControls.MouseFocus), GameControls.PadBinding(GameControls.PadFocus)),
            Binding("Toggle bullet time", GameControls.ToggleFocus)
        };
        var arena = new (string Name, string Key, string Pad)[]
        {
            Binding("Enter / exit truck", GameControls.Interact),
            ("Drive / reverse", "W / S", "RT / LT · R2 / L2"),
            ("Steer / look", "A / D · Mouse", "Left / right stick"),
            Binding("Brake", GameControls.JumpBrake),
            Binding("Survey terminal", GameControls.Survey),
            Binding("Rebuild arena", GameControls.Rebuild),
            Binding("Physics graph", GameControls.ToggleTimings),
            Binding("Timing view", GameControls.SwitchTimings),
            Binding("Frame rate", GameControls.ToggleFps),
            Binding("Pause", GameControls.Pause)
        };
        tables.AddChild(BindingTable("ON FOOT", onFoot));
        tables.AddChild(BindingTable("TRUCK & DEMO", arena));

        var options = new HBoxContainer();
        options.AddThemeConstantOverride("separation", 16);
        controls.AddChild(options);
        var lookSettings = new VBoxContainer { CustomMinimumSize = new Vector2(522, 0) };
        options.AddChild(lookSettings);
        gamepadSensitivity = AddSlider(lookSettings, "Gamepad look speed", 0.35, 2.4, 0.05, "×",
            value => Save("gamepad_sensitivity", value));
        var invert = new VBoxContainer { CustomMinimumSize = new Vector2(522, 0) };
        options.AddChild(invert);
        invertGamepadY = AddToggle(invert, "Invert gamepad look Y");
        var back = MenuButton("Back to Settings", Cancel);
        back.CustomMinimumSize = new Vector2(245, 48);
        back.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        var footer = new HBoxContainer();
        controls.AddChild(footer);
        footer.AddChild(back);
        Label navigation = Text("D-pad / left stick · A / Cross select · B / Circle back", mono, 15, Quiet);
        navigation.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        navigation.HorizontalAlignment = HorizontalAlignment.Right;
        footer.AddChild(navigation);
        gamepadSensitivity.FocusNeighborBottom = gamepadSensitivity.GetPathTo(invertGamepadY);
        invertGamepadY.FocusNeighborTop = invertGamepadY.GetPathTo(gamepadSensitivity);
        invertGamepadY.FocusNeighborBottom = invertGamepadY.GetPathTo(back);
        back.FocusNeighborTop = back.GetPathTo(invertGamepadY);
    }

    private Control BindingTable(string title, (string Name, string Key, string Pad)[] bindings)
    {
        var card = new PanelContainer { CustomMinimumSize = new Vector2(522, 0), MouseFilter = MouseFilterEnum.Ignore };
        card.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.044f, 0.077f, 0.097f, 0.94f), BorderColor = new Color("#31464f"),
            BorderWidthBottom = 1, BorderWidthTop = 1, ContentMarginLeft = 13, ContentMarginRight = 13,
            ContentMarginTop = 11, ContentMarginBottom = 11
        });
        var grid = new GridContainer { Columns = 3, MouseFilter = MouseFilterEnum.Ignore };
        grid.AddThemeConstantOverride("h_separation", 9);
        grid.AddThemeConstantOverride("v_separation", 3);
        card.AddChild(grid);
        Cell(title, mono, 158, Accent, 16);
        Cell("KEYBOARD", mono, 136, Quiet, 14);
        Cell("GAMEPAD", mono, 184, Quiet, 14);
        foreach (var row in bindings)
        {
            Cell(row.Name, body, 158, Ink, 19);
            Cell(row.Key, mono, 136, Quiet, 16);
            Cell(row.Pad, mono, 184, Quiet, 16);
        }
        return card;

        void Cell(string value, Font font, float width, Color color, int size)
        {
            Label label = Text(value, font, size, color);
            label.CustomMinimumSize = new Vector2(width, 23);
            grid.AddChild(label);
        }
    }

    private static Label Text(string value, Font font, int size, Color color)
    {
        var label = new Label { Text = value, MouseFilter = MouseFilterEnum.Ignore };
        label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    private Button MenuButton(string title, Action action)
    {
        var button = new Button
        {
            Text = title, Alignment = HorizontalAlignment.Left, MouseDefaultCursorShape = CursorShape.PointingHand,
            CustomMinimumSize = new Vector2(0, 51)
        };
        StyleControl(button, body, 25);
        button.Pressed += action;
        button.MouseEntered += () => button.GrabFocus();
        return button;
    }

    private Button HomeButton(string title, Action action, bool primary = false)
    {
        Button button = MenuButton(title, action);
        button.CustomMinimumSize = new Vector2(0, primary ? 54 : 46);
        button.AddThemeFontSizeOverride("font_size", primary ? 27 : 23);
        var face = new StyleBoxEmpty { ContentMarginLeft = 17, ContentMarginRight = 40 };
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus", "disabled" })
            button.AddThemeStyleboxOverride(state, face);
        button.AddThemeColorOverride("font_color", primary ? Ink : Quiet);
        button.AddThemeColorOverride("font_hover_pressed_color", Ink);

        var plate = new Control { ShowBehindParent = true, MouseFilter = MouseFilterEnum.Ignore };
        button.AddChild(plate);
        plate.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        plate.Draw += () => DrawHomePlate(plate, button, primary);
        button.Draw += plate.QueueRedraw;
        return button;
    }

    private static void DrawHomePlate(Control plate, Button button, bool primary)
    {
        bool pressed = button.GetDrawMode() is BaseButton.DrawMode.Pressed or BaseButton.DrawMode.HoverPressed;
        bool highlighted = button.HasFocus() || button.IsHovered();
        float width = plate.Size.X, height = plate.Size.Y;
        if (width < 60 || height < 25) return;

        Color indicator = primary || highlighted ? Accent : new Color("#708994");
        if (highlighted)
            plate.DrawRect(new Rect2(0, 1, width, height - 2), new Color("#273941") { A = pressed ? 0.28f : 0.52f });
        plate.DrawLine(new Vector2(17, height - 1), new Vector2(width - 9, height - 1),
            new Color(highlighted ? Accent : Quiet, highlighted ? 0.45f : 0.24f), 1, true);
        if (highlighted || primary)
            plate.DrawLine(new Vector2(1, height * 0.5f - 8), new Vector2(1, height * 0.5f + 8), indicator, 2, true);

        Vector2 arrow = new(width - 19 + (highlighted && !pressed ? 2 : 0), height * 0.5f);
        plate.DrawPolyline([arrow + new Vector2(-2, -5), arrow + new Vector2(3, 0), arrow + new Vector2(-2, 5)],
            indicator, 1.5f, antialiased: true);
    }

    private CheckButton AddToggle(VBoxContainer parent, string title)
    {
        var button = new CheckButton
        {
            Text = title, MouseDefaultCursorShape = CursorShape.PointingHand, CustomMinimumSize = new Vector2(0, 39)
        };
        StyleControl(button, body, 20);
        parent.AddChild(button);
        return button;
    }

    private static void StyleControl(Button button, Font font, int size)
    {
        button.AddThemeFontOverride("font", font);
        button.AddThemeFontSizeOverride("font_size", size);
        button.AddThemeColorOverride("font_color", Ink);
        button.AddThemeColorOverride("font_focus_color", Accent);
        button.AddThemeColorOverride("font_hover_color", Accent);
        button.AddThemeColorOverride("font_pressed_color", Ink);
        button.AddThemeStyleboxOverride("normal", Box(new Color("#111d25"), new Color("#31464f"), 1));
        button.AddThemeStyleboxOverride("hover", Box(new Color("#202e35"), Accent, 3));
        button.AddThemeStyleboxOverride("pressed", Box(new Color("#3c372d"), Accent, 3));
        button.AddThemeStyleboxOverride("focus", Box(Colors.Transparent, Accent, 3));

        static StyleBoxFlat Box(Color fill, Color edge, int left) => new()
        {
            BgColor = fill, BorderColor = edge, BorderWidthLeft = left, BorderWidthBottom = 1,
            ContentMarginLeft = 15, ContentMarginRight = 14, ContentMarginTop = 7, ContentMarginBottom = 7
        };
    }

    private HSlider AddSlider(VBoxContainer parent, string title, double min, double max, double step, string unit, Action<double> onChange)
    {
        var row = new HBoxContainer();
        parent.AddChild(row);
        Label label = Text(title, body, 20, Ink);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(label);
        Label amount = Text("", mono, 16, Accent);
        row.AddChild(amount);
        var slider = new HSlider { MinValue = min, MaxValue = max, Step = step, CustomMinimumSize = new Vector2(0, 22) };
        parent.AddChild(slider);
        slider.ValueChanged += value =>
        {
            amount.Text = unit == "%" ? $"{value:0}%" : $"{value:0.00}×";
            if (settingsReady) onChange(value);
        };
        slider.Value = unit == "%" ? 100 : 1;
        return slider;
    }

    private static void ApplyFullscreen(bool enabled) => DisplayServer.WindowSetMode(
        enabled ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);

    private void Save(string key, Variant value)
    {
        preferences.SetValue("settings", key, value);
        Error result = preferences.Save(PreferencesPath);
        if (result != Error.Ok) GD.PushWarning($"Could not save Breakwater settings ({result}).");
    }
}
