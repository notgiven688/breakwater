using Godot;

namespace FaultlineDemo;

internal static class GameControls
{
    internal static readonly StringName MoveLeft = "move_left", MoveRight = "move_right",
        MoveForward = "move_forward", MoveBack = "move_back", LookLeft = "look_left", LookRight = "look_right",
        LookUp = "look_up", LookDown = "look_down", Sprint = "sprint", JumpBrake = "jump_brake",
        Fire = "fire", MouseFocus = "focus_mouse", PadFocus = "focus_pad", ToggleFocus = "toggle_focus",
        Reload = "reload", Interact = "interact", Grenade = "grenade",
        Accelerate = "accelerate", Reverse = "reverse",
        Survey = "survey", Rebuild = "rebuild", ToggleTimings = "toggle_timings", SwitchTimings = "switch_timings",
        ToggleFps = "toggle_fps", Pause = "pause", MenuBack = "ui_cancel";

    internal static Vector2 Movement() => Input.GetVector(MoveLeft, MoveRight, MoveForward, MoveBack);

    internal static Vector2 LookStick() => Input.GetVector(LookLeft, LookRight, LookUp, LookDown);

    internal static string KeyboardBinding(StringName action)
    {
        foreach (InputEvent input in InputMap.ActionGetEvents(action))
        {
            if (input is InputEventKey key)
            {
                Key code = key.Keycode != Key.None ? key.Keycode : key.PhysicalKeycode;
                return (key.ShiftPressed ? "Shift + " : "") + OS.GetKeycodeString(code);
            }
            if (input is InputEventMouseButton mouse)
                return mouse.ButtonIndex switch { MouseButton.Left => "LMB", MouseButton.Right => "RMB", _ => mouse.AsText() };
        }
        return "—";
    }

    internal static string PadBinding(StringName action)
    {
        foreach (InputEvent input in InputMap.ActionGetEvents(action))
        {
            if (input is InputEventJoypadButton button)
            {
                return button.ButtonIndex switch
                {
                    JoyButton.A => "A / Cross",
                    JoyButton.B => "B / Circle",
                    JoyButton.X => "X / Square",
                    JoyButton.Y => "Y / Triangle",
                    JoyButton.LeftShoulder => "LB / L1",
                    JoyButton.RightShoulder => "RB / R1",
                    JoyButton.LeftStick => "L3",
                    JoyButton.RightStick => "R3",
                    JoyButton.Back => "View / Create",
                    JoyButton.Start => "Menu / Options",
                    JoyButton.DpadUp => "D-pad Up",
                    JoyButton.DpadDown => "D-pad Down",
                    JoyButton.DpadLeft => "D-pad Left",
                    JoyButton.DpadRight => "D-pad Right",
                    _ => button.AsText()
                };
            }
            if (input is InputEventJoypadMotion motion)
            {
                return motion.Axis switch
                {
                    JoyAxis.LeftX or JoyAxis.LeftY => "Left stick",
                    JoyAxis.RightX or JoyAxis.RightY => "Right stick",
                    JoyAxis.TriggerLeft => "LT / L2",
                    JoyAxis.TriggerRight => "RT / R2",
                    _ => motion.AsText()
                };
            }
        }
        return "—";
    }
}

public partial class Faultline
{
    private bool padPrompts;

    private bool GameplayInputAvailable => !smoke && capturePath == null && !quitting && !bossWhiteout.Visible && GetWindow().HasFocus() &&
        welcome is not { Visible: true } && (Input.MouseMode == Input.MouseModeEnum.Captured || padPrompts);

    public override void _Input(InputEvent input)
    {
        if (smoke || capturePath != null) return;
        bool wasUsingPad = padPrompts;
        if (input is InputEventJoypadButton { Pressed: true } || input is InputEventJoypadMotion motion && Mathf.Abs(motion.AxisValue) > 0.30f)
            padPrompts = true;
        else if (input is InputEventKey { Pressed: true } or InputEventMouseButton { Pressed: true } ||
                 input is InputEventMouseMotion mouse && mouse.Relative.LengthSquared() >= 9)
            padPrompts = false;
        if (padPrompts != wasUsingPad) timingGraph?.SetGamepadPrompts(padPrompts);
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (smoke || capturePath != null || quitting || input.IsEcho() || welcome is { Visible: true }) return;
        if (input.IsActionPressed(GameControls.Pause))
        {
            ShowWelcome();
            return;
        }
        if (bossWhiteout.Visible) return;
        if (Input.MouseMode != Input.MouseModeEnum.Captured && input is InputEventMouseButton &&
            (input.IsActionPressed(GameControls.Fire) || input.IsActionPressed(GameControls.MouseFocus)))
        {
            Input.MouseMode = Input.MouseModeEnum.Captured;
            return;
        }
        if (!GameplayInputAvailable) return;

        if (!cinematic && input is InputEventMouseMotion mouse && Input.MouseMode == Input.MouseModeEnum.Captured)
            ApplyLook(mouse.Relative * (0.0026f * (welcome?.LookSensitivity ?? 1)));
        else if (input.IsActionPressed(GameControls.Reload)) BeginReload();
        else if (input.IsActionPressed(GameControls.ToggleTimings))
        {
            if (welcome != null) welcome.SetPhysicsTimings(!showPhysicsTimings);
            else SetPhysicsTimings(!showPhysicsTimings);
        }
        else if (input.IsActionPressed(GameControls.SwitchTimings))
        {
            if (showPhysicsTimings) timingGraph?.ToggleView();
        }
        else if (input.IsActionPressed(GameControls.ToggleFps)) hud?.ToggleFrameRate();
        else if (input.IsActionPressed(GameControls.Interact)) ToggleTruck();
        else if (input.IsActionPressed(GameControls.Grenade)) ThrowGrenade();
        else if (input.IsActionPressed(GameControls.Rebuild)) ResetArena();
        else if (input.IsActionPressed(GameControls.Survey) && driving == null)
        {
            cinematic = !cinematic;
            yardSurvey = cinematic;
            orbit = 0;
            if (!cinematic) PresentPlayer(0);
        }
        else if (input.IsActionPressed(GameControls.ToggleFocus)) slow = !slow;
        else if (input.IsActionPressed(GameControls.JumpBrake) && driving == null) jumpRequested = true;
        else if (input.IsActionPressed(GameControls.Fire) &&
                 (input is not InputEventJoypadMotion || Input.IsActionJustPressedByEvent(GameControls.Fire, input))) RequestShot();
    }

    private void UpdateGamepadLook(float delta)
    {
        if (!GameplayInputAvailable || cinematic) return;
        Vector2 stick = GameControls.LookStick();
        if (stick == Vector2.Zero) return;
        float scale = delta * (welcome?.GamepadLookSensitivity ?? 1) * Mathf.Lerp(0.42f, 1, stick.Length());
        float vertical = welcome?.InvertGamepadLook == true ? -2.75f : 2.75f;
        ApplyLook(stick * new Vector2(3.40f, vertical) * scale);
    }

    private void ApplyLook(Vector2 radians)
    {
        if (driving != null)
        {
            truckLook = Mathf.PosMod(truckLook - radians.X * (0.004f / 0.0026f), Mathf.Tau);
            truckLookHeight = Mathf.Clamp(truckLookHeight - radians.Y * 5, -1.5f, 3.0f);
            return;
        }
        yaw -= radians.X;
        pitch = Mathf.Clamp(pitch - radians.Y, -1.53f, 1.53f);
        cameraPose.Basis = RecoilingAim();
    }
}
