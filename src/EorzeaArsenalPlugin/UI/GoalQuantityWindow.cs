using System.Globalization;
using System.Numerics;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;

namespace EorzeaArsenal.Plugin.UI;

/// <summary>
/// "How many do you want?" for a goal on something collected in numbers (totems, dyes, materials), opened from
/// the game's context menu or a page. One unit would be reached at once by what is held, so the player says how
/// many. For a goal of a team it asks how many each character is to have instead, without the bags.
/// </summary>
/// <remarks>
/// A small window of its own in the theme (2.0) rather than a dialog inside the main window: it is opened from
/// the game's context menu, where the main window is usually closed.
/// </remarks>
public sealed class GoalQuantityWindow : ArsenalWindow
{
    private const int MaxQuantity = 999_999;

    private readonly Localizer _localizer;
    private string _name = string.Empty;
    private int _inBags;
    private int _quantity = 1;
    private Action<long>? _confirm;

    // Set while the question is for a goal of a team: the team's name. The bags are then no hint, since the
    // quantity is what every character of the team is to have, and the server holds it to 9999.
    private string? _team;

    // Set while the question changes the quantity of a goal the team has already.
    private bool _change;

    /// <summary>Creates the dialog.</summary>
    /// <param name="ui">The interface library's host.</param>
    /// <param name="localizer">UI string resolver.</param>
    public GoalQuantityWindow(ArsenalUi ui, Localizer localizer)
        : base(ui, "Eorzea Arsenal", "goalquantity")
    {
        // A one-question dialog: no window menu (2.0 review).
        ShowWindowMenu = false;
        _localizer = localizer;
        AllowCompact = false;
        // Opens as large as its content needs, never cut and without a scrollbar (2.0 review, ArsenalUI 1.3).
        FitToContent = new ContentFit { Width = 380f, MinHeight = 180f, MaxScreenShare = 0.6f };
    }

    private int Max => _team is null ? MaxQuantity : TeamGoalLimits.MaxQty;

    private string T(string key) => _localizer.Get(key);

    /// <summary>Asks for the quantity of one item.</summary>
    /// <param name="name">The item's name.</param>
    /// <param name="inBags">How many the bags hold now, as a hint.</param>
    /// <param name="confirm">Called with the quantity when the player adds the goal.</param>
    public void Ask(string name, int inBags, Action<long> confirm)
    {
        _name = name;
        _team = null;
        _change = false;
        _inBags = Math.Max(0, inBags);
        _quantity = Math.Clamp(_inBags + 1, 1, MaxQuantity);
        _confirm = confirm;
        Show();
    }

    /// <summary>Asks how many each character of a team is to have, for a goal of the team.</summary>
    /// <param name="name">The item's name.</param>
    /// <param name="team">The team's name.</param>
    /// <param name="confirm">Called with the quantity when the player sets the goal.</param>
    public void AskForTeam(string name, string team, Action<long> confirm) => AskForTeam(name, team, 1, confirm);

    /// <summary>Asks how many each character of a team is to have, starting from a given quantity.</summary>
    /// <param name="name">The item's name.</param>
    /// <param name="team">The team's name.</param>
    /// <param name="start">The quantity to start from, as a closed goal of the team asked for it.</param>
    /// <param name="confirm">Called with the quantity when the player sets the goal.</param>
    public void AskForTeam(string name, string team, long start, Action<long> confirm) =>
        OpenForTeam(name, team, (int)Math.Clamp(start, 1, TeamGoalLimits.MaxQty), change: false, confirm);

    /// <summary>Asks for the new quantity of a goal the team has already, starting from the one it asks for now.</summary>
    /// <param name="name">The item's name.</param>
    /// <param name="team">The team's name.</param>
    /// <param name="current">How many each character is to have now.</param>
    /// <param name="confirm">Called with the new quantity when the player changes it.</param>
    public void AskTeamChange(string name, string team, long current, Action<long> confirm) =>
        OpenForTeam(name, team, (int)Math.Clamp(current, 1, TeamGoalLimits.MaxQty), change: true, confirm);

    private void OpenForTeam(string name, string team, int quantity, bool change, Action<long> confirm)
    {
        _name = name;
        _team = team;
        _change = change;
        _inBags = 0;
        _quantity = quantity;
        _confirm = confirm;
        Show();
    }

    private bool _focus;

    private void Show()
    {
        Title = _team is null ? T(LocKeys.GoalMenuAdd) : T(_change ? LocKeys.TeamGoalQtyChange : LocKeys.GoalMenuTeam);
        IsOpen = true;
        _focus = true;
    }

    /// <inheritdoc />
    protected override void DrawContent(ArFrame ar)
    {
        using (ar.Font(FontRole.Heading))
        {
            ImGui.TextUnformatted(_name);
        }

        if (_team is { } team)
        {
            ar.Caption(_localizer.Get(LocKeys.TeamGoalQtyFor, team));
        }

        ar.Gap();
        if (_focus)
        {
            // The number can be typed at once.
            _focus = false;
            ImGui.SetKeyboardFocusHere();
        }

        if (ar.NumberField(T(_team is null ? LocKeys.GoalQtyQuestion : LocKeys.TeamGoalQtyQuestion), ref _quantity, 1, Max))
        {
            _quantity = Math.Clamp(_quantity, 1, Max);
        }

        if (_team is null)
        {
            ar.Caption(_localizer.Get(LocKeys.GoalQtyInBags, _inBags.ToString("N0", Culture())));
            if (_quantity <= _inBags)
            {
                ar.Callout(T(LocKeys.GoalMenuAdd), T(LocKeys.GoalQtyHeldAlready), CalloutKind.Warning);
            }
        }

        ar.Gap();
        var confirmLabel = _team is null ? LocKeys.GoalQtyAdd : _change ? LocKeys.TeamGoalQtyApply : LocKeys.TeamGoalQtySet;
        // The dialog's two answers as ArsenalUI's pair: the primary filled, cancel as a quiet button beside it.
        switch (ar.DialogButtons(T(confirmLabel), T(LocKeys.GoalQtyCancel)))
        {
            case DialogChoice.Primary:
                var confirm = _confirm;
                _confirm = null;
                IsOpen = false;
                confirm?.Invoke(_quantity);
                break;
            case DialogChoice.Secondary:
                _confirm = null;
                IsOpen = false;
                break;
        }
    }

    private CultureInfo Culture() =>
        _localizer.Language == Localizer.German ? CultureInfo.GetCultureInfo("de-DE") : CultureInfo.GetCultureInfo("en-US");
}
