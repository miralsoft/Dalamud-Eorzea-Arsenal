using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;

namespace EorzeaArsenal.Plugin.UI;

/// <summary>
/// "How many do you want?" for a goal on something collected in numbers (totems, dyes, materials), opened from
/// the game's context menu. One unit would be reached at once by what is held, so the player says how many.
/// For a goal of a team it asks how many each character is to have instead, without the bags.
/// </summary>
public sealed class GoalQuantityWindow : Window
{
    private const int MaxQuantity = 999_999;
    private static readonly Vector4 Yellow = new(0.9f, 0.8f, 0.3f, 1f);
    private static readonly Vector4 Dim = new(0.65f, 0.65f, 0.65f, 1f);

    private readonly Localizer _localizer;
    private string _name = string.Empty;
    private int _inBags;
    private int _quantity = 1;
    private Action<long>? _confirm;
    private bool _focus;

    // Set while the question is for a goal of a team: the team's name. The bags are then no hint, since the
    // quantity is what every character of the team is to have, and the server holds it to 9999.
    private string? _team;

    // Set while the question changes the quantity of a goal the team has already.
    private bool _change;

    private int Max => _team is null ? MaxQuantity : TeamGoalLimits.MaxQty;

    /// <summary>Creates the dialog.</summary>
    /// <param name="localizer">UI string resolver.</param>
    public GoalQuantityWindow(Localizer localizer)
        : base("Eorzea Arsenal###EorzeaArsenalGoalQuantity", ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoCollapse)
    {
        _localizer = localizer;
    }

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
        _focus = true;
        IsOpen = true;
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
        _focus = true;
        IsOpen = true;
    }

    /// <inheritdoc />
    public override void PreDraw()
    {
        var title = _team is null ? T(LocKeys.GoalMenuAdd) : T(_change ? LocKeys.TeamGoalQtyChange : LocKeys.GoalMenuTeam);
        WindowName = $"Eorzea Arsenal · {title}###EorzeaArsenalGoalQuantity";
    }

    /// <inheritdoc />
    public override void Draw()
    {
        ImGui.TextUnformatted(_name);
        if (_team is { } team)
        {
            ImGui.TextColored(Dim, _localizer.Get(LocKeys.TeamGoalQtyFor, team));
        }

        ImGui.Spacing();
        ImGui.TextUnformatted(T(_team is null ? LocKeys.GoalQtyQuestion : LocKeys.TeamGoalQtyQuestion));
        ImGui.SetNextItemWidth(160f * ImGui.GetIO().FontGlobalScale);
        if (_focus)
        {
            ImGui.SetKeyboardFocusHere();
            _focus = false;
        }

        if (ImGui.InputInt("##goalQty", ref _quantity))
        {
            _quantity = Math.Clamp(_quantity, 1, Max);
        }

        if (_team is null)
        {
            ImGui.TextColored(Dim, _localizer.Get(LocKeys.GoalQtyInBags, _inBags.ToString("N0", Culture())));
            if (_quantity <= _inBags)
            {
                ImGui.PushTextWrapPos(ImGui.GetFontSize() * 22f);
                ImGui.TextColored(Yellow, T(LocKeys.GoalQtyHeldAlready));
                ImGui.PopTextWrapPos();
            }
        }

        ImGui.Spacing();
        var confirmLabel = _team is null ? LocKeys.GoalQtyAdd : _change ? LocKeys.TeamGoalQtyApply : LocKeys.TeamGoalQtySet;
        if (ImGui.Button(T(confirmLabel)))
        {
            var confirm = _confirm;
            _confirm = null;
            IsOpen = false;
            confirm?.Invoke(_quantity);
        }

        ImGui.SameLine();
        if (ImGui.Button(T(LocKeys.GoalQtyCancel)))
        {
            _confirm = null;
            IsOpen = false;
        }
    }

    private CultureInfo Culture() =>
        _localizer.Language == Localizer.German ? CultureInfo.GetCultureInfo("de-DE") : CultureInfo.GetCultureInfo("en-US");
}
