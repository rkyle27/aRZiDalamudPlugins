using Dalamud.Bindings.ImGui;

namespace PartyCooldowns;

/// <summary>
/// (12/06) Keyboard shortcuts (show / hide, lock / unlock): modifier keys + one key, like the ACT version.
/// Read from ImGui's key state, which only gets keys while the game window is the active window.
/// Not while typing in a Dalamud text box, and not while a shortcut box in the settings is waiting for keys.
/// </summary>
public static class Shortcuts
{
    // keyboard keys only (no mouse / gamepad), without the modifier keys themselves
    private const int FirstKey = (int)ImGuiKey.Tab;           // 512
    private const int LastKey = (int)ImGuiKey.KeypadEqual;    // 616

    public static bool IsModifier(ImGuiKey key) => key is ImGuiKey.LeftCtrl or ImGuiKey.RightCtrl or ImGuiKey.LeftShift
        or ImGuiKey.RightShift or ImGuiKey.LeftAlt or ImGuiKey.RightAlt or ImGuiKey.LeftSuper or ImGuiKey.RightSuper;

    /// <summary>True on the frame the combo is pressed.</summary>
    public static bool Pressed(KeyCombo combo)
    {
        if (!combo.IsSet)
            return false;
        var io = ImGui.GetIO();
        if (io.WantTextInput)
            return false;
        return io.KeyCtrl == combo.Ctrl && io.KeyAlt == combo.Alt && io.KeyShift == combo.Shift &&
               ImGui.IsKeyPressed(combo.Key, false);
    }

    /// <summary>The key (not a modifier) pressed this frame, or None.</summary>
    public static ImGuiKey PressedKey()
    {
        for (var k = FirstKey; k <= LastKey; k++)
        {
            var key = (ImGuiKey)k;
            if (IsModifier(key))
                continue;
            if (ImGui.IsKeyPressed(key, false))
                return key;
        }

        return ImGuiKey.None;
    }
}
