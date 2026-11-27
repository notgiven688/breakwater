using Godot;

namespace FaultlineDemo;

internal static class DepotTypography
{
    internal static readonly Font Display = GD.Load<FontFile>("res://assets/fonts/BarlowCondensed-Bold.ttf");
    internal static readonly Font Body = GD.Load<FontFile>("res://assets/fonts/Barlow-SemiBold.ttf");
    internal static readonly Font Mono = GD.Load<FontFile>("res://assets/fonts/IBMPlexMono-Medium.ttf");
}
