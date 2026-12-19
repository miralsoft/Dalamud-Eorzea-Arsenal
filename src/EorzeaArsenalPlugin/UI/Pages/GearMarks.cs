using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// The state of a gear line in the Gear page, the advisor and the hover overlay. Each has its own icon as
/// well as its colour, so a state is never told by colour alone.
/// </summary>
internal enum GearMark
{
    /// <summary>Reached: on BiS, enough held, doable now.</summary>
    Done,

    /// <summary>The item is right, something on it is not (materia, high quality).</summary>
    Partly,

    /// <summary>Not enough yet: a count short, a purchase still ahead.</summary>
    Short,

    /// <summary>The wrong item, an empty slot, something not held.</summary>
    Wrong,

    /// <summary>Held and only waiting to be put on.</summary>
    Owned,

    /// <summary>Nothing left that can be planned for it.</summary>
    Settled,
}

/// <summary>Draws a <see cref="GearMark"/> with the theme's state colours and an icon per state.</summary>
internal static class GearMarks
{
    /// <summary>The icon of a state.</summary>
    public static FontAwesomeIcon Icon(GearMark mark) => mark switch
    {
        GearMark.Done => FontAwesomeIcon.Check,
        GearMark.Partly => FontAwesomeIcon.ExclamationTriangle,
        GearMark.Short => FontAwesomeIcon.Clock,
        GearMark.Wrong => FontAwesomeIcon.Times,
        GearMark.Owned => FontAwesomeIcon.BoxOpen,
        _ => FontAwesomeIcon.Minus,
    };

    /// <summary>The theme's colour of a state.</summary>
    public static uint Color(ArFrame ar, GearMark mark) => mark switch
    {
        GearMark.Done => ar.Style.Ok.Text,
        GearMark.Partly or GearMark.Short => ar.Style.Wait.Text,
        GearMark.Wrong => ar.Style.Miss.Text,
        GearMark.Owned => ar.Style.AccentText,
        _ => ar.Style.TextMuted,
    };

    /// <summary>
    /// A line with the state's icon and the text in the state's colour. Wrapped at the available width in a
    /// page; on one line where the window sizes itself to its content (the hover overlay), because wrapped
    /// text there would never let the window grow.
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="mark">The state.</param>
    /// <param name="text">The text.</param>
    /// <param name="wrap">Whether the text wraps.</param>
    public static void Line(ArFrame ar, GearMark mark, string text, bool wrap = true)
    {
        var color = Color(ar, mark);
        if (!wrap)
        {
            ar.IconLabel(text, Icon(mark), color: color);
            return;
        }

        // The icon alone, then the text beside it, so a long line wraps under itself and not under the icon.
        ar.IconLabel(string.Empty, Icon(mark), color: color);
        ImGui.SameLine(0f, 0f);
        ar.Paragraph(text, color);
    }
}
