using System.Globalization;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>The events tab: each event's dates with the attendance, the RSVP and who is in on a date.</summary>
public sealed partial class TeamsPage
{
    private void DrawEvents(ArFrame ar)
    {
        var team = CurrentTeam();
        if (team is null)
        {
            NoTeams(ar);
            return;
        }

        var today = DateOnly.FromDateTime(DateTime.Now);
        var all = _teams.Calendar.Where(o => o.TeamId == team.Id).ToList();
        if (all.Count == 0)
        {
            ar.EmptyState(T(LocKeys.TeamsTabEvents), T(LocKeys.TeamsNoEvents), FontAwesomeIcon.CalendarAlt);
            return;
        }

        var pastCount = all.Count(o => IsPast(o.Date, today));
        if (pastCount > 0)
        {
            var showPast = _config.TeamsShowPastEvents;
            if (ar.Checkbox(_localizer.Get(pastCount == 1 ? LocKeys.TeamsShowPastOne : LocKeys.TeamsShowPast, pastCount), ref showPast))
            {
                _config.TeamsShowPastEvents = showPast;
                _save();
            }
        }

        ar.Divider();

        // The list gets long, so it is drawn at a configurable scale (R31). The main window's content scrolls;
        // the list draws no scroll region of its own.
        var scale = Math.Clamp(_config.TeamsEventTextScale, 1f, 1.6f);
        ImGui.SetWindowFontScale(scale);
        try
        {
            foreach (var group in all.GroupBy(o => o.EventId).OrderBy(g => g.Min(o => o.Date)))
            {
                DrawEventGroup(ar, group.ToList(), today, scale);
            }
        }
        finally
        {
            ImGui.SetWindowFontScale(1f);
        }
    }

    private void DrawEventGroup(ArFrame ar, List<CalendarOccurrence> group, DateOnly today, float scale)
    {
        var occs = group
            .Where(o => _config.TeamsShowPastEvents || !IsPast(o.Date, today))
            .OrderBy(o => o.Date)
            .ThenBy(o => o.Time)
            .ToList();
        if (occs.Count == 0)
        {
            return;
        }

        var first = group[0];
        ImGui.PushID($"evgrp_{first.EventId}");
        var kind = string.Equals(first.Kind, "recurring", StringComparison.OrdinalIgnoreCase) ? T(LocKeys.TeamsRecurring) : T(LocKeys.TeamsSingle);
        var content = first.Contents is { Count: > 0 } ? string.Join(", ", first.Contents.Select(c => c.Name)) : first.ContentName;
        ar.Heading(first.Title ?? string.Empty);
        ar.Caption(kind + (string.IsNullOrEmpty(content) ? string.Empty : $" · {content}"));

        // Three columns by position before the buttons: the state, the date and time, the counts. An unfolded
        // date's coverage sits directly under its row with the whole width to itself.
        var columns = OccurrenceColumns();
        foreach (var occ in occs)
        {
            ImGui.PushID($"occ_{occ.Date}");
            DrawOccurrenceRow(ar, occ, IsPast(occ.Date, today), columns);
            ImGui.PopID();

            if (_coverageOpen is { } open && open == CoverageKey(occ))
            {
                DrawCoveragePanel(ar, occ, scale);
            }
        }

        ImGui.PopID();
        ar.Gap();
    }

    /// <summary>Where the date, the counts and the buttons start, measured in the list's text scale.</summary>
    private (float Left, float When, float Counts, float Buttons) OccurrenceColumns()
    {
        var left = ImGui.GetCursorPosX();
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var when = left + ImGui.GetTextLineHeight() + spacing;

        // Room for "Away" beside the time too: without it the marker was cut short.
        var awayWidth = ImGui.CalcTextSize(T(LocKeys.TeamsAwayHere)).X + (spacing * 4f);
        var counts = when + ImGui.CalcTextSize("Mo., 00.00.0000    00:00-00:00").X + awayWidth;
        var buttons = counts + ImGui.CalcTextSize(_localizer.Get(LocKeys.TeamsAttendCounts, 88, 88, 88, 88)).X + spacing;
        return (left, when, counts, buttons);
    }

    private static string CoverageKey(CalendarOccurrence occ) => $"{occ.TeamId}|{occ.EventId}|{occ.Date}";

    /// <summary>
    /// Who is in and who is missing on one date: the open positions, the unsure, the covered, and who could
    /// step in. Read when unfolded, all of it the server's.
    /// </summary>
    private void DrawCoveragePanel(ArFrame ar, CalendarOccurrence occ, float scale)
    {
        if (occ.Date is not { } date)
        {
            return;
        }

        Ensure(_coverageSlot, CoverageKey(occ), ct => _teams.GetCoverageAsync(occ.TeamId, occ.EventId, date, ct));

        using var indent = ImRaii.PushIndent(ar.Px(24f) * scale);
        if (_coverageSlot.Loading)
        {
            ar.Caption(T(LocKeys.TeamsLoading));
            return;
        }

        if (_coverageSlot.Error is { } err)
        {
            Error(ar, err);
            return;
        }

        if (_coverageSlot.Value?.Data is not { } coverage)
        {
            return;
        }

        using (ar.Card())
        {
            var open = coverage.Open ?? [];
            var unsure = coverage.Unsure ?? [];
            var covered = coverage.Covered ?? [];
            if (open.Count == 0 && unsure.Count == 0 && covered.Count == 0)
            {
                ar.Badge(T(LocKeys.TeamsCoverageAllFilled), BadgeState.Ok, compact: true);
                return;
            }

            DrawCoverageSection(ar, LocKeys.TeamsCoverageOpen, open, BadgeState.Miss);
            DrawCoverageSection(ar, LocKeys.TeamsCoverageUnsure, unsure, BadgeState.Wait);
            DrawCoverageSection(ar, LocKeys.TeamsCoverageCovered, covered, BadgeState.Ok);

            // In the server's order, which puts the ones who fit the role of an open position first. It is not
            // re-sorted here: the website shows the same list in the same order.
            if (coverage.Suggestions is { Count: > 0 } suggestions)
            {
                ar.Caption(T(LocKeys.TeamsCoverageSuggestions));
                using var inner = ImRaii.PushIndent();
                foreach (var s in suggestions)
                {
                    var who = string.IsNullOrWhiteSpace(s.Member) ? s.Name : $"{s.Name} ({s.Member})";
                    var jobs = s.Jobs is { Count: > 0 } j ? $" · {string.Join(", ", j)}" : string.Empty;
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextUnformatted($"{who}{jobs}");
                    if (s.Matches)
                    {
                        ImGui.SameLine();
                        ar.Badge(T(LocKeys.TeamsCoverageMatches), BadgeState.Ok, compact: true);
                    }
                }
            }

            // Putting somebody in stays on the website, and the button says so.
            if (open.Count > 0 && ar.Button($"{T(LocKeys.TeamsCoverageSetSubstitute)}##sub", ButtonKind.Tonal))
            {
                OpenApp($"/teams/{occ.TeamId}/termine?event={occ.EventId}&date={date}");
            }
        }

        ar.Gap();
    }

    private void DrawCoverageSection(ArFrame ar, string headingKey, List<CoverageEntry> entries, BadgeState state)
    {
        if (entries.Count == 0)
        {
            return;
        }

        ar.Badge(T(headingKey), state, compact: true);
        using var indent = ImRaii.PushIndent();
        foreach (var entry in entries)
        {
            DrawCoverageEntry(ar, entry);
        }
    }

    private void DrawOccurrenceRow(ArFrame ar, CalendarOccurrence occ, bool past, (float Left, float When, float Counts, float Buttons) columns)
    {
        var (status, statusKey) = EventStatus(occ);
        ImGui.AlignTextToFramePadding();
        ar.StatusDot(status);
        ar.Tooltip(T(statusKey));

        ImGui.SameLine(columns.When);
        var time = $"{occ.Time}" + (string.IsNullOrEmpty(occ.EndTime) ? string.Empty : $"–{occ.EndTime}");
        var signedOff = string.Equals(occ.OwnStatus, "no", StringComparison.OrdinalIgnoreCase);
        EventText(ar, $"{LocalDate(occ.Date)}    {time}", muted: past || signedOff, struck: signedOff);

        // Where the player's own absence is why the status reads "no", say so. Only on a "no": since the
        // server's rule of 2026-11-22 what the player said last counts, so an answer given after the absence
        // wins and the row then shows that answer, with nothing to explain.
        _timesView.EnsureTimes();
        if (signedOff && _timesView.Times is { } times &&
            AbsenceCoverage.AwayAt(times.Absences, occ.TeamId, occ.Date, occ.Time, occ.EndTime) is not null)
        {
            ImGui.SameLine();
            ar.Badge(T(LocKeys.TeamsAwayHere), BadgeState.Miss, compact: true);
            ar.Tooltip(T(LocKeys.TeamsAwayHereHint));
        }

        ImGui.SameLine(columns.Counts);
        ImGui.AlignTextToFramePadding();
        ar.Caption(_localizer.Get(LocKeys.TeamsAttendCounts, occ.Yes, occ.Maybe, occ.No, occ.Total));

        ImGui.SameLine(columns.Buttons);
        Rsvp(ar, occ, "yes", LocKeys.TeamsRsvpYes, past);
        ImGui.SameLine();
        Rsvp(ar, occ, "maybe", LocKeys.TeamsRsvpMaybe, past);
        ImGui.SameLine();
        Rsvp(ar, occ, "no", LocKeys.TeamsRsvpNo, past);

        // Past occurrences stay linkable: the web page reveals them for a direct link.
        ImGui.SameLine();
        if (ar.Button($"{T(LocKeys.TeamsOpenWeb)}##web", ButtonKind.Text) && occ.Date is { } date)
        {
            OpenApp($"/teams/{occ.TeamId}/termine?event={occ.EventId}&date={date}");
        }

        // Who is in and who is missing, for dates still to come. A second press folds it again; pressing it
        // on another date moves the one unfolded panel there. Only where the server serves the line-up, for
        // the same reason as the tab: before 1.4 the coverage read answers 404.
        if (!past && ServesLineup(CurrentTeam()))
        {
            ImGui.SameLine();
            var key = CoverageKey(occ);
            var unfolded = _coverageOpen == key;

            // Filled while unfolded, so the open one reads by its shape. No arrow glyph: the game font does not
            // reliably carry one, and a box where an arrow was meant is worse.
            if (ar.Button($"{T(LocKeys.TeamsCoverageToggle)}##cov", unfolded ? ButtonKind.Fill : ButtonKind.Text))
            {
                _coverageOpen = unfolded ? null : key;
            }
        }
    }

    /// <summary>One RSVP button: the player's own answer filled and marked with a dot; greyed for a past date.</summary>
    private void Rsvp(ArFrame ar, CalendarOccurrence occ, string status, string labelKey, bool past)
    {
        var isOwn = string.Equals(occ.OwnStatus, status, StringComparison.OrdinalIgnoreCase);
        var label = (isOwn ? "● " : string.Empty) + T(labelKey);
        if (ar.Button($"{label}##rsvp_{status}", isOwn ? ButtonKind.Fill : ButtonKind.Tonal, enabled: !past) && occ.Date is { } date)
        {
            SetRsvp(occ.TeamId, occ.EventId, date, status);
        }
    }

    private void SetRsvp(long teamId, long eventId, string date, string status)
    {
        _actionMessage = T(LocKeys.TeamsWorking);
        _ = Task.Run(async () =>
        {
            try
            {
                var req = new AttendanceRequest { OccurrenceDate = date, Status = status };
                var res = await _teams.SetAttendanceAsync(teamId, eventId, req, CancellationToken.None).ConfigureAwait(false);
                _actionMessage = res.IsSuccess ? T(LocKeys.TeamsSaved) : Describe(res.Error);
                if (res.IsSuccess)
                {
                    _teams.RequestPoll(force: true);
                }
            }
            catch (Exception ex)
            {
                _log.Error($"RSVP failed: {ex.GetType().Name}.");
                _actionMessage = T(LocKeys.TeamsErrorGeneric);
            }
        });
    }

    private static bool IsPast(string? isoDate, DateOnly today) =>
        DateOnly.TryParseExact(isoDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) && d < today;

    /// <summary>
    /// One position of a coverage list: the position (or the name where there is none), who it is, and why
    /// it is open. The note only where the server sent it, which it does only for callers who may see it.
    /// </summary>
    private void DrawCoverageEntry(ArFrame ar, CoverageEntry entry)
    {
        var who = string.IsNullOrWhiteSpace(entry.Member) ? entry.Name : $"{entry.Name} ({entry.Member})";
        var head = string.IsNullOrWhiteSpace(entry.Position) ? who : $"{entry.Position} · {who}";

        var tail = new List<string>(2);
        if (Reason(entry.Reason) is { } reason)
        {
            tail.Add(reason);
        }

        if (!string.IsNullOrWhiteSpace(entry.Substitute))
        {
            tail.Add(_localizer.Get(LocKeys.TeamsCoverageBy, entry.Substitute));
        }

        ImGui.TextUnformatted(head ?? string.Empty);
        if (tail.Count > 0)
        {
            ImGui.SameLine();
            ar.Caption(string.Join(", ", tail));
        }

        if (!string.IsNullOrWhiteSpace(entry.Note))
        {
            using var indent = ImRaii.PushIndent();
            ar.Paragraph($"\"{entry.Note}\"", ar.Style.TextMuted);
        }
    }

    /// <summary>The reason in words; an unknown value is shown as sent rather than dropped.</summary>
    private string? Reason(string? reason) => reason switch
    {
        null or "" => null,
        "declined" => T(LocKeys.TeamsCoverageReasonDeclined),
        "absent" => T(LocKeys.TeamsCoverageReasonAbsent),
        "away" => T(LocKeys.TeamsCoverageReasonAway),
        _ => reason,
    };
}
