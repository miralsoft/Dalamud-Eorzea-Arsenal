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
    /// <remarks>
    /// Each column is as wide as its content (operator): the boss column as its widest name, each drop column as
    /// its widest drop at that place across the bosses, so "M9S" takes little room and a long drop is not cut. The
    /// library's table shares its width by weight, so the measured widths are the weights, and what is left over
    /// goes to an empty last column rather than being spread over the others. On a window too narrow for all of
    /// it the columns shrink together.
    /// </remarks>
    private void DrawBosses(ArFrame ar, List<BossEntry>? bosses)
    {
        if (bosses is not { Count: > 0 })
        {
            return;
        }

        var german = _localizer.Language == Localizer.German;
        var ordered = bosses.OrderBy(b => b.Floor ?? int.MaxValue).ToList();
        var dropColumns = Math.Clamp(ordered.Max(b => b.Drops?.Count ?? 0), 1, TableMaxDropColumns);

        // Every drop's text and icon once, measured as the library draws them: the cell's padding on both sides,
        // a game icon a little taller than the text and the gap after it.
        var cells = ordered.Select(b => (b.Drops ?? []).Take(dropColumns).Select(d => DropCell(d, german)).ToList()).ToList();
        var pad = (ar.Px(ar.Style.SpaceUnit * 3f) * 2f) + ar.Px(2f);
        var iconWidth = ImGui.GetTextLineHeight() + ar.Px(ar.Style.SpaceUnit) + ar.Px(ar.Style.SpaceUnit * 2f);
        var widths = new float[dropColumns + 1];
        widths[0] = Math.Max(ImGui.CalcTextSize(T(LocKeys.TeamsBosses)).X, ordered.Max(b => ImGui.CalcTextSize(b.Name ?? string.Empty).X)) + pad;
        foreach (var row in cells)
        {
            for (var i = 0; i < row.Count; i++)
            {
                var (text, icon) = row[i];
                widths[i + 1] = Math.Max(widths[i + 1], ImGui.CalcTextSize(text).X + (icon > 0 ? iconWidth : 0f) + pad);
            }
        }

        var columns = new List<TableColumn>(dropColumns + 2) { new(T(LocKeys.TeamsBosses), widths[0]) { Sortable = false } };
        for (var i = 1; i <= dropColumns; i++)
        {
            columns.Add(new TableColumn(string.Empty, Math.Max(widths[i], pad)) { Sortable = false });
        }

        var leftover = ImGui.CalcItemWidth() - widths.Sum();
        var filler = leftover > 1f;
        if (filler)
        {
            columns.Add(new TableColumn(string.Empty, leftover) { Sortable = false });
        }

        var sort = -1;
        var ascending = true;
        using (var table = ar.Table("##bosses", columns, ref sort, ref ascending))
        {
            for (var b = 0; b < ordered.Count; b++)
            {
                table.Row();
                table.Cell(ordered[b].Name ?? string.Empty);
                var row = cells[b];
                for (var i = 0; i < dropColumns; i++)
                {
                    if (i >= row.Count)
                    {
                        table.Cell(string.Empty);
                        continue;
                    }

                    var (text, icon) = row[i];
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

                if (filler)
                {
                    table.Cell(string.Empty);
                }
            }
        }

        ar.Gap();
    }

    // The most drop columns a boss table shows: the library's table takes at most 16 columns, the boss column and
    // the empty last one included.
    private const int TableMaxDropColumns = 14;

    /// <summary>A drop's text and icon: its item's where the server names one, else the game's generic icon of its kind.</summary>
    private (string Text, uint Icon) DropCell(DropEntry drop, bool german)
    {
        var icon = drop.ItemId is { } itemId && ItemIcon(itemId) is > 0 and var itemIcon
            ? itemIcon
            : SheetIcon(DropIconRules.ForDrop(drop.Kind, drop.Value));
        return (drop.Text(german), icon);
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
