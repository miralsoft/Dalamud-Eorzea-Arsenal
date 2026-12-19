using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>The content hub (bosses, drops, resources) and the FFLogs tab.</summary>
public sealed partial class TeamsPage
{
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
            if (ar.Section($"{content.Name}##c{content.Id}", defaultOpen: false))
            {
                _activeQuery = $"?content={content.Id}";
                if (ar.Button($"{T(LocKeys.TeamsOpenWeb)}##web{content.Id}", ButtonKind.Text))
                {
                    OpenApp($"/teams/{team.Id}/inhalte?content={content.Id}");
                }

                DrawBosses(ar, content.Bosses);
                DrawResources(ar, team.Id, content.Resources);
            }

            ImGui.PopID();
        }
    }

    private void DrawBosses(ArFrame ar, List<BossEntry>? bosses)
    {
        if (bosses is not { Count: > 0 })
        {
            return;
        }

        ar.Caption(T(LocKeys.TeamsBosses));
        foreach (var boss in bosses)
        {
            var floor = boss.Floor is { } f ? $"[{f}] " : string.Empty;
            ImGui.TextUnformatted($"{floor}{boss.Name}");
            if (boss.Drops is { Count: > 0 })
            {
                var german = _localizer.Language == Localizer.German;
                var drops = string.Join(", ", boss.Drops.Select(d => d.Text(german)));
                ImGui.SameLine();
                ar.Caption($"· {drops}");
            }
        }

        ar.Gap();
    }

    private void DrawResources(ArFrame ar, long teamId, List<ResourceEntry>? resources)
    {
        if (resources is not { Count: > 0 })
        {
            return;
        }

        ar.Caption(T(LocKeys.TeamsResources));
        foreach (var res in resources.OrderBy(r => r.Sort))
        {
            ImGui.PushID($"res_{res.Id}");
            ImGui.AlignTextToFramePadding();
            DrawResourceTag(ar, res);
            ImGui.SameLine();

            if (res.Kind == "note")
            {
                ImGui.TextUnformatted(res.Title ?? string.Empty);
                if (_config.TeamsShowNotes && !string.IsNullOrEmpty(res.Body))
                {
                    ar.Paragraph(res.Body, ar.Style.TextMuted);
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
                if (ar.Button($"{res.Title ?? res.FileName}##file{res.Id}", ButtonKind.Tonal))
                {
                    OpenApp($"/api/v1/teams/{teamId}/resources/{res.Id}/file");
                }
            }
            else if (!string.IsNullOrEmpty(res.Url))
            {
                if (ar.Button($"{res.Title}##link{res.Id}", ButtonKind.Tonal))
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
                ar.Caption($"[{T(labelKey)}]");
                break;

            // 0 = icon and text.
            default:
                ar.IconLabel($"[{T(labelKey)}]", icon);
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

        if (ar.Button($"{connection.Label ?? "FFLogs"}##conn", ButtonKind.Tonal) && !string.IsNullOrEmpty(connection.Url))
        {
            OpenExternal(connection.Url);
        }

        var reports = logs?.Reports ?? [];
        if (reports.Count == 0)
        {
            ar.Caption(T(LocKeys.TeamsNoReports));
            return;
        }

        ar.Divider();

        // The main window's content scrolls; the list draws no scroll region of its own.
        foreach (var report in reports)
        {
            ImGui.PushID($"rep_{report.Code}");
            ImGui.TextUnformatted(report.Title ?? report.Zone ?? report.Code ?? "?");
            ImGui.SameLine();
            ar.Caption(UnixDate(report.StartTime));

            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(_localizer.Get(LocKeys.TeamsKillsWipes, report.Kills, report.Wipes));
            ImGui.SameLine();
            if (ar.Button($"{T(LocKeys.TeamsFflogsReport)}##r{report.Code}", ButtonKind.Text) && !string.IsNullOrEmpty(report.Code))
            {
                OpenExternal($"https://www.fflogs.com/reports/{report.Code}");
            }

            if (report.Bosses is { Count: > 0 })
            {
                using var indent = ImRaii.PushIndent();
                foreach (var boss in report.Bosses)
                {
                    ar.Caption($"{boss.Name}  ·  {_localizer.Get(LocKeys.TeamsKillsWipes, boss.Kills, boss.Wipes)}");
                }
            }

            ar.Divider();
            ImGui.PopID();
        }
    }
}
