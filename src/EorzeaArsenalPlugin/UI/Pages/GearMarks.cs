using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using EorzeaArsenal.Localization;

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
    /// <summary>
    /// The icon of a state where a line is drawn as an icon and a text on one line (the hover overlay, which
    /// sizes itself to its content). Owned is a filled square, the symbol the legend can show for it.
    /// </summary>
    public static FontAwesomeIcon Icon(GearMark mark) => mark switch
    {
        GearMark.Done => FontAwesomeIcon.Check,
        GearMark.Partly => FontAwesomeIcon.ExclamationTriangle,
        GearMark.Short => FontAwesomeIcon.Clock,
        GearMark.Wrong => FontAwesomeIcon.Times,
        GearMark.Owned => FontAwesomeIcon.Square,
        _ => FontAwesomeIcon.Minus,
    };

    /// <summary>
    /// The library's state for a mark, so a line carries the same tick, clock, cross and diamonds as every other
    /// state in the window and in the legend; null for owned, which the library has no state for.
    /// </summary>
    public static BadgeState? State(GearMark mark) => mark switch
    {
        GearMark.Done => BadgeState.Ok,
        GearMark.Partly => BadgeState.Partly,
        GearMark.Short => BadgeState.Wait,
        GearMark.Wrong => BadgeState.Miss,
        GearMark.Settled => BadgeState.Neutral,
        _ => null,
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
    /// A line led by the state's icon. In a page it is the library's state line: the icon in the state's
    /// colour, the text in the body colour, wrapping beneath itself. Where the window sizes itself to its
    /// content (the hover overlay) it stays on one line in the state's colour, because wrapped text there would
    /// never let the window grow.
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="mark">The state.</param>
    /// <param name="text">The text.</param>
    /// <param name="wrap">Whether the text wraps.</param>
    public static void Line(ArFrame ar, GearMark mark, string text, bool wrap = true)
    {
        if (!wrap)
        {
            ar.IconLabel(text, Icon(mark), color: Color(ar, mark));
            return;
        }

        if (State(mark) is { } state)
        {
            ar.StateLine(state, text);
            return;
        }

        // Owned has no state of its own in the library: its icon, then the text beside it, wrapping under itself.
        ar.IconLabel(string.Empty, Icon(mark), color: Color(ar, mark));
        ImGui.SameLine(0f, 0f);
        ar.Paragraph(text, ar.Style.Text);
    }
}

/// <summary>The game icon of a job, for the rows and pickers that name a gearset by its job.</summary>
internal static class JobIcons
{
    /// <summary>The job's game icon for a job code ("PLD"), or null for a code the library does not know.</summary>
    /// <param name="code">The job's abbreviation.</param>
    /// <returns>The icon id, or null.</returns>
    public static uint? Of(string code) =>
        ArsenalUI.Core.Game.Jobs.All.FirstOrDefault(j => string.Equals(j.Abbreviation, code, StringComparison.OrdinalIgnoreCase))?.IconId;
}

/// <summary>
/// The one way the Gear pages write a count (the in-game review of 2.0 found "3/1", "0/2", "(0/1)", "x3" and
/// "1×" side by side): have against need as "1 of 3", a count held as "3 owned", a count wanted as "3 needed".
/// </summary>
internal static class GearCounts
{
    /// <summary>
    /// Have against need. The have is capped at the need: "3 of 1" read as nonsense, and what is held beyond the
    /// need is not the question a have/need count answers (the stock list shows the full number).
    /// </summary>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="have">How many are held.</param>
    /// <param name="need">How many are needed.</param>
    /// <returns>The count as text.</returns>
    public static string Of(Localizer localizer, int have, int need) =>
        localizer.Get(LocKeys.BisCountOf, Math.Clamp(have, 0, Math.Max(0, need)), need);

    /// <summary>A count held, with no need to measure it against.</summary>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="count">How many are held.</param>
    /// <returns>The count as text.</returns>
    public static string Owned(Localizer localizer, int count) => localizer.Get(LocKeys.BisCountOwned, count);

    /// <summary>A count wanted, with nothing held against it.</summary>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="count">How many are needed.</param>
    /// <returns>The count as text.</returns>
    public static string Needed(Localizer localizer, int count) => localizer.Get(LocKeys.BisCountNeeded, count);
}
