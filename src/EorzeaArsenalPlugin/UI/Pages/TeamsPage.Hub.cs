using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>The content hub (bosses, drops, resources) and the FFLogs tab.</summary>
public sealed partial class TeamsPage
{
    // Notes whose text was unfolded or folded by hand, against the setting's default for every note.
    private readonly HashSet<long> _notesToggled = [];

    private int _logsSort = -1;
    private bool _logsAscending = true;

    // --- Content hub ------------------------------------------------------------------------------

    private void DrawContent(ArFrame ar)
    {
        var team = CurrentTeam();
        if (team is null)
        {
            NoTeams(ar);
            return;
        }

        Ensure(_contentSlot, team.Id.ToString(), ct => _teams.GetContentSheetAsync(team.Id, ct));
        if (_contentSlot.Loading)
        {
            Loading(ar);
            return;
        }

        if (_contentSlot.Error is { } err)
        {
            Error(ar, err);
            return;
        }

        var contents = _contentSlot.Value?.Data ?? [];
        if (contents.Count == 0)
        {
            ar.EmptyState(T(LocKeys.TeamsTabContent), T(LocKeys.TeamsNoContent), FontAwesomeIcon.BookOpen);
            return;
        }

        // The main window's content scrolls; the hub draws no scroll region of its own.
        foreach (var content in contents)
        {
            ImGui.PushID($"content_{content.Id}");
            if (ar.Section(content.Name ?? string.Empty, defaultOpen: false))
            {
                _activeQuery = $"?content={content.Id}";
                if (ar.Link($"{T(LocKeys.TeamsOpenWeb)}##web{content.Id}", LinkKind.External))
                {
                    OpenApp($"/teams/{team.Id}/inhalte?content={content.Id}");
                }

                DrawBosses(ar, content.Bosses);
                DrawResources(ar, team.Id, content.Resources);
            }

            ImGui.PopID();
        }
    }

    /// <summary>
    /// The bosses as a table, one row per boss and one column per drop, so the drops stand in columns whatever the
    /// length of a name before them (2.0 review, round 3). Every drop with an icon: an upgrade material with its
    /// item's icon where the server names the item, any other drop with the game's own generic icon of its kind
    /// (the slot's category, the orchestrion roll's, the mount guide's). In the order of the floors.
    /// </summary>
    private void DrawBosses(ArFrame ar, List<BossEntry>? bosses)
    {
        if (bosses is not { Count: > 0 })
        {
            return;
        }

        var german = _localizer.Language == Localizer.German;
        var dropColumns = Math.Clamp(bosses.Max(b => b.Drops?.Count ?? 0), 1, 15);
        var columns = new List<TableColumn> { new(T(LocKeys.TeamsBosses), 1.4f) { Sortable = false } };
        for (var i = 0; i < dropColumns; i++)
        {
            columns.Add(new TableColumn(string.Empty, 1f) { Sortable = false });
        }

        var sort = -1;
        var ascending = true;
        using (var table = ar.Table("##bosses", columns, ref sort, ref ascending))
        {
            foreach (var boss in bosses.OrderBy(b => b.Floor ?? int.MaxValue))
            {
                table.Row();
                table.Cell(boss.Name ?? string.Empty);
                var drops = boss.Drops ?? [];
                for (var i = 0; i < dropColumns; i++)
                {
                    if (i >= drops.Count)
                    {
                        table.Cell(string.Empty);
                        continue;
                    }

                    var drop = drops[i];
                    var text = drop.Text(german);
                    var icon = drop.ItemId is { } itemId && ItemIcon(itemId) is > 0 and var itemIcon
                        ? itemIcon
                        : SheetIcon(DropIconRules.ForDrop(drop.Kind, drop.Value));
                    using (table.CellContent())
                    {
                        if (icon > 0)
                        {
                            ar.IconLabel(text, gameIcon: icon, color: ar.Style.TextSecondary);
                        }
                        else
                        {
                            ImGui.TextColored(ImGui.ColorConvertU32ToFloat4(ar.Style.TextSecondary), text);
                        }
                    }
                }
            }
        }

        ar.Gap();
    }

    /// <summary>
    /// The resources, each a button of the same kind (a note too, which unfolds its text below it, indented to
    /// the buttons), its type in front as the setting asks: icon, text or both, never as a bracketed tag. A
    /// button that opens a website carries the external-link icon; the image and the note open in the plugin and
    /// carry none.
    /// </summary>
    private void DrawResources(ArFrame ar, long teamId, List<ResourceEntry>? resources)
    {
        if (resources is not { Count: > 0 })
        {
            return;
        }

        ar.Caption(T(LocKeys.TeamsResources));
        var left = ImGui.GetCursorPosX();
        var tagWidth = resources.Max(r => TagWidth(ar, r)) + ar.Px(ar.Style.SpaceUnit * 3f);
        foreach (var res in resources.OrderBy(r => r.Sort))
        {
            ImGui.PushID($"res_{res.Id}");
            ImGui.AlignTextToFramePadding();
            DrawResourceTag(ar, res);
            ImGui.SameLine(left + tagWidth);

            if (res.Kind == "note")
            {
                // Shown by default as the setting says; a click folds or unfolds it.
                var open = _config.TeamsShowNotes != _notesToggled.Contains(res.Id);
                if (ar.Button($"{res.Title}##note{res.Id}", open ? ButtonKind.Fill : ButtonKind.Tonal) && !_notesToggled.Add(res.Id))
                {
                    _notesToggled.Remove(res.Id);
                }

                if (open && !string.IsNullOrEmpty(res.Body))
                {
                    using var indent = ImRaii.PushIndent(tagWidth);
                    ar.Paragraph(res.Body, ar.Style.TextSecondary);
                }
            }
            else if (res.IsImage)
            {
                if (ar.Button($"{res.Title}##img{res.Id}", ButtonKind.Tonal))
                {
                    _openImage(teamId, res.Id, res.Title);
                }
            }
            else if (res.Kind == "file")
            {
                // Opens in the browser: the external-link icon says so, as on every button that leaves the game.
                if (ar.Button($"{res.Title ?? res.FileName}##file{res.Id}", FontAwesomeIcon.ExternalLinkAlt, ButtonKind.Tonal))
                {
                    OpenApp($"/api/v1/teams/{teamId}/resources/{res.Id}/file");
                }
            }
            else if (!string.IsNullOrEmpty(res.Url))
            {
                // The address on hover, so where it leads can be read before it opens.
                if (ar.Button($"{res.Title}##link{res.Id}", FontAwesomeIcon.ExternalLinkAlt, ButtonKind.Tonal, description: res.Url))
                {
                    OpenExternal(res.Url);
                }
            }
            else
            {
                ImGui.TextUnformatted(res.Title ?? string.Empty);
            }

            ImGui.PopID();
        }
    }

    /// <summary>The width a resource's type takes in front of it, per the display setting.</summary>
    private float TagWidth(ArFrame ar, ResourceEntry res)
    {
        var icon = ImGui.GetTextLineHeight() + ar.Px(ar.Style.SpaceUnit * 2f);
        var label = ImGui.CalcTextSize(T(ResourceKind(res).LabelKey)).X;
        return _config.TeamsResourceDisplay switch
        {
            1 => icon,
            2 => label,
            _ => icon + label,
        };
    }

    /// <summary>Renders a resource's type as an icon and/or text label, per the display setting.</summary>
    private void DrawResourceTag(ArFrame ar, ResourceEntry res)
    {
        var (icon, labelKey) = ResourceKind(res);
        switch (_config.TeamsResourceDisplay)
        {
            // 1 = icon only, with the type on hover so it is still said in words.
            case 1:
                ar.IconLabel(string.Empty, icon);
                ar.Tooltip(T(labelKey));
                break;

            // 2 = text only.
            case 2:
                ar.Caption(T(labelKey));
                break;

            // 0 = icon and text.
            default:
                ar.IconLabel(T(labelKey), icon, color: ar.Style.TextMuted);
                break;
        }
    }

    private static (FontAwesomeIcon Icon, string LabelKey) ResourceKind(ResourceEntry res) => res.Kind switch
    {
        "link" => (FontAwesomeIcon.Link, LocKeys.TeamsResLink),
        "video" => (FontAwesomeIcon.Video, LocKeys.TeamsResVideo),
        "plan" => (FontAwesomeIcon.ProjectDiagram, LocKeys.TeamsResPlan),
        "note" => (FontAwesomeIcon.StickyNote, LocKeys.TeamsResNote),
        "file" when res.IsImage => (FontAwesomeIcon.Image, LocKeys.TeamsResImage),
        "file" when res.Mime == "application/pdf" => (FontAwesomeIcon.FilePdf, LocKeys.TeamsResPdf),
        _ => (FontAwesomeIcon.File, LocKeys.TeamsResFile),
    };

    // --- FFLogs -----------------------------------------------------------------------------------

    private void DrawLogs(ArFrame ar)
    {
        var team = CurrentTeam();
        if (team is null)
        {
            NoTeams(ar);
            return;
        }

        Ensure(_logsSlot, team.Id.ToString(), ct => _teams.GetLogsAsync(team.Id, ct));
        if (_logsSlot.Loading)
        {
            Loading(ar);
            return;
        }

        if (_logsSlot.Error is { } err)
        {
            Error(ar, err);
            return;
        }

        var logs = _logsSlot.Value?.Data;
        var connection = logs?.Connection;
        if (connection is not { Connected: true })
        {
            ar.EmptyState(T(LocKeys.TeamsTabLogs), T(LocKeys.TeamsLogsNotConnected), FontAwesomeIcon.ChartLine);
            return;
        }

        // The server's label for what is linked. For a guild linked by its id it carries no name ("Guild #…");
        // the name would have to come from the server, the plugin does not look it up.
        if (ar.Link($"{connection.Label ?? "FFLogs"}##conn", LinkKind.External) && !string.IsNullOrEmpty(connection.Url))
        {
            OpenExternal(connection.Url);
        }

        var reports = logs?.Reports ?? [];
        if (reports.Count == 0)
        {
            ar.Caption(T(LocKeys.TeamsNoReports));
            return;
        }

        ar.Gap();
        DrawReports(ar, reports);
    }

    /// <summary>
    /// One compact row per report: the date in its own column, the kills in green and the wipes in red (each in
    /// the singular or the plural, a zero left out), every fight as a small marker (a tick once it died, a cross
    /// while it only wiped, the counts on hover), and the report on FFLogs. In the server's order: no sorting.
    /// </summary>
    private void DrawReports(ArFrame ar, List<LogReport> reports)
    {
        TableColumn[] columns =
        [
            new(T(LocKeys.TeamsLogsColDate), 0.8f) { Sortable = false },
            new(T(LocKeys.TeamsFflogsReport), 1.6f) { Sortable = false },
            new(T(LocKeys.TeamsLogsColKills), 0.7f) { Sortable = false },
            new(T(LocKeys.TeamsLogsColWipes), 0.7f) { Sortable = false },
            new(string.Empty, 0.7f) { Sortable = false },
            new(T(LocKeys.TeamsLogsColFights), 2.6f) { Sortable = false },
        ];

        string? open = null;
        using (var table = ar.Table("##fflogs", columns, ref _logsSort, ref _logsAscending))
        {
            foreach (var report in reports)
            {
                table.Row();
                table.Cell(UnixDate(report.StartTime));
                table.Cell(report.Title ?? report.Zone ?? report.Code ?? "?");
                table.Cell(report.Kills > 0 ? Kills(report.Kills) : string.Empty, ar.Style.Ok.Text);
                table.Cell(report.Wipes > 0 ? Wipes(report.Wipes) : string.Empty, ar.Style.Miss.Text);
                // The report on FFLogs as the link's icon in the link colour, the site's name on hover.
                if (table.CellIcon(FontAwesomeIcon.ExternalLinkAlt, "FFLogs", ar.Style.AccentText) && !string.IsNullOrEmpty(report.Code))
                {
                    open = report.Code;
                }

                if (report.Bosses is not { Count: > 0 } bosses)
                {
                    table.Cell(string.Empty);
                    continue;
                }

                using (table.CellContent())
                {
                    var first = true;
                    foreach (var boss in bosses)
                    {
                        if (!first)
                        {
                            ImGui.SameLine();
                        }

                        first = false;
                        ar.Badge(boss.Name ?? "?", boss.Kills > 0 ? BadgeState.Ok : BadgeState.Miss, compact: true);
                        ar.Tooltip(KillsWipes(boss.Kills, boss.Wipes));
                    }
                }
            }
        }

        if (open is not null)
        {
            OpenExternal($"https://www.fflogs.com/reports/{open}");
        }
    }

    private string Kills(int kills) => kills == 1 ? T(LocKeys.TeamsKillsOne) : _localizer.Get(LocKeys.TeamsKillsMany, kills);

    private string Wipes(int wipes) => wipes == 1 ? T(LocKeys.TeamsWipesOne) : _localizer.Get(LocKeys.TeamsWipesMany, wipes);
}
