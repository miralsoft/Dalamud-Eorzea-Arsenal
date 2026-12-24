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
    /// <summary>The answers to a date in the order of the choice: yes, maybe, no.</summary>
    private static readonly string[] RsvpStatuses = ["yes", "maybe", "no"];

    // The width of the answer choice as last drawn, so a past date (which shows its answer as text) keeps the
    // columns after it in line with the dates still to come. Measured, not computed, after the first one.
    private float _rsvpWidth;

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
            // One-off events first: they are the special ones, and a series brings many dates that would push them
            // to the bottom (operator, 2026-12-24).
            foreach (var group in all.GroupBy(o => o.EventId).OrderBy(g => IsRecurring(g.First())).ThenBy(g => g.Min(o => o.Date)))
            {
                DrawEventGroup(ar, group.ToList(), today, scale);
            }
        }
        finally
        {
            ImGui.SetWindowFontScale(1f);
        }
    }

    /// <summary>Whether a date belongs to a series rather than to a one-off event.</summary>
    private static bool IsRecurring(CalendarOccurrence occ) => string.Equals(occ.Kind, "recurring", StringComparison.OrdinalIgnoreCase);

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
        var kind = IsRecurring(first) ? T(LocKeys.TeamsRecurring) : T(LocKeys.TeamsSingle);
        var content = first.Contents is { Count: > 0 } ? string.Join(", ", first.Contents.Select(c => c.Name)) : first.ContentName;
        ar.Heading(first.Title ?? string.Empty);
        ar.RowText(kind + (string.IsNullOrEmpty(content) ? string.Empty : $" · {content}"), ar.Style.TextMuted);

        // One link per event rather than one per date: a link on every row ran past the window's edge.
        ar.GroupGap();
        if (ar.Link($"{T(LocKeys.TeamsOpenWeb)}##web", LinkKind.External))
        {
            OpenApp($"/teams/{first.TeamId}/termine?event={first.EventId}");
        }

        // Columns by position: the date and time, the state's one mark, then the answer; the coverage switch and
        // the counts follow it. An unfolded date's coverage sits directly under its row with the whole width.
        var columns = OccurrenceColumns(ar, occs);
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

    /// <summary>
    /// Where the state's mark, the answer and what follows it start, measured in the list's text scale. The mark
    /// stands in a column of its own after the widest date and time (at least a full one), so the marks line up
    /// whatever each row's text is (2.0 review, round 2).
    /// </summary>
    private (float Mark, float Answer, float After) OccurrenceColumns(ArFrame ar, List<CalendarOccurrence> occs)
    {
        var left = ImGui.GetCursorPosX();
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var text = occs.Count == 0 ? 0f : occs.Max(o => ImGui.CalcTextSize(OccurrenceText(o)).X);
        var mark = left + Math.Max(text, ImGui.CalcTextSize("00.00.0000  00:00-00:00").X) + spacing;

        // The mark's column holds either the bare state mark or "Away" with its mark, never both: room for the
        // wider one, without which the marker was cut short.
        var answer = mark + Math.Max(BadgeWidth(ar, string.Empty), BadgeWidth(ar, T(LocKeys.TeamsAwayHere))) + spacing;
        if (_rsvpWidth <= 0f)
        {
            // Until one choice was drawn: the library's segment width (text plus padding on both sides, three
            // segments and a small inset).
            var pad = ar.Px(ar.Style.SpaceUnit * 4f);
            var segment = RsvpLabels().Max(l => ImGui.CalcTextSize(l).X) + (pad * 2f);
            _rsvpWidth = (segment * RsvpStatuses.Length) + ar.Px(6f);
        }

        return (mark, answer, answer + _rsvpWidth + spacing);
    }

    /// <summary>A date's text on the list: its date, then its hours.</summary>
    private string OccurrenceText(CalendarOccurrence occ) => $"{LocalDate(occ.Date)}  {EventHours(occ)}";

    /// <summary>The width of a compact marker as the library draws it: padding, the state's mark, a gap and the text.</summary>
    private static float BadgeWidth(ArFrame ar, string text) =>
        ImGui.CalcTextSize(text).X + (ImGui.GetTextLineHeight() * 0.85f) + ar.Px(ar.Style.SpaceUnit * 5.5f);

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
                    ar.RowText($"{who}{jobs}");
                    if (s.Matches)
                    {
                        ImGui.SameLine();
                        ar.Badge(T(LocKeys.TeamsCoverageMatches), BadgeState.Ok, compact: true);
                    }
                }
            }

            // Putting somebody in stays on the website, and the link says so.
            if (open.Count > 0 && ar.Link($"{T(LocKeys.TeamsCoverageSetSubstitute)}##sub", LinkKind.External))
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

    /// <summary>
    /// One date on one line: its date and time, its state, the player's answer as one choice of three, the coverage
    /// switch and the counts that are not zero (all of them on hover). Rather trimmed than wrapped (operator).
    /// </summary>
    /// <remarks>
    /// The date comes first: it is as tall as the row's controls, and the markers after it take its centre line.
    /// </remarks>
    private void DrawOccurrenceRow(ArFrame ar, CalendarOccurrence occ, bool past, (float Mark, float Answer, float After) columns)
    {
        var signedOff = string.Equals(occ.OwnStatus, "no", StringComparison.OrdinalIgnoreCase);
        EventText(ar, OccurrenceText(occ), muted: past || signedOff, struck: signedOff);
        ImGui.SameLine(columns.Mark);

        // Where the player's own absence is why the status reads "no", "Away" with its cross takes the mark's
        // place: the date's state is a cross then anyway (the player is missing), and two crosses in a row said
        // it twice. Only on a "no": since the server's rule of 2026-11-22 what the player said last counts, so an
        // answer given after the absence wins and the row then shows that answer, with nothing to explain.
        _timesView.EnsureTimes();
        if (signedOff && _timesView.Times is { } times &&
            AbsenceCoverage.AwayAt(times.Absences, occ.TeamId, occ.Date, occ.Time, occ.EndTime) is not null)
        {
            ar.Badge(T(LocKeys.TeamsAwayHere), BadgeState.Miss, compact: true);
            ar.Tooltip(T(LocKeys.TeamsAwayHereHint));
        }
        else
        {
            EventStatusMark(ar, _localizer, occ);
        }

        ImGui.SameLine(columns.Answer);
        if (RsvpChoice(ar, _localizer, occ, past) is { } answer && occ.Date is { } date)
        {
            SetRsvp(occ.TeamId, occ.EventId, date, answer);
        }

        if (!past)
        {
            _rsvpWidth = ImGui.GetItemRectSize().X;
        }

        // Who is in and who is missing, for dates still to come. A second press folds it again; pressing it
        // on another date moves the one unfolded panel there. Only where the server serves the line-up, for
        // the same reason as the tab: before 1.4 the coverage read answers 404.
        ImGui.SameLine(columns.After);
        if (!past && ServesLineup(CurrentTeam()))
        {
            var key = CoverageKey(occ);
            var unfolded = _coverageOpen == key;

            // Filled while unfolded, so the open one reads by its shape, and its chevron points the way it folds.
            if (ar.Button($"{T(LocKeys.TeamsCoverageToggle)}##cov", unfolded ? FontAwesomeIcon.ChevronUp : FontAwesomeIcon.ChevronDown, unfolded ? ButtonKind.Fill : ButtonKind.Text))
            {
                _coverageOpen = unfolded ? null : key;
            }

            ImGui.SameLine();
        }

        AttendCounts(ar, _localizer, occ, past);
    }

    /// <summary>The texts of the three answers, in the order of <see cref="RsvpStatuses"/>.</summary>
    private string[] RsvpLabels() => [T(LocKeys.TeamsRsvpYes), T(LocKeys.TeamsRsvpMaybe), T(LocKeys.TeamsRsvpNo)];

    /// <summary>
    /// The player's answer to a date as one choice of three (operator decision 7), none chosen while there is no
    /// answer yet. A past date shows its answer as text and takes none.
    /// </summary>
    /// <returns>The answer picked this frame, or <see langword="null"/>.</returns>
    internal static string? RsvpChoice(ArFrame ar, Localizer loc, CalendarOccurrence occ, bool past)
    {
        string[] labels = [loc.Get(LocKeys.TeamsRsvpYes), loc.Get(LocKeys.TeamsRsvpMaybe), loc.Get(LocKeys.TeamsRsvpNo)];
        var index = Array.FindIndex(RsvpStatuses, s => string.Equals(s, occ.OwnStatus, StringComparison.OrdinalIgnoreCase));
        if (past)
        {
            // A past date says so, and what the player answered (2.0 review, round 4): a bare "Ja" read like a
            // count, and nothing said why the choice was gone.
            ar.Badge(loc.Get(LocKeys.TeamsPastBadge), BadgeState.Neutral, compact: true);
            ImGui.SameLine();
            ar.RowText(index >= 0 ? loc.Get(LocKeys.TeamsYourAnswer, labels[index]) : loc.Get(LocKeys.TeamsNoAnswer), ar.Style.TextMuted);
            return null;
        }

        var chosen = index;
        return ar.SegmentedControl("##rsvp", ref chosen, labels) && chosen >= 0 ? RsvpStatuses[chosen] : null;
    }

    /// <summary>
    /// The counts of a date that are not zero, the whole breakdown on hover of the counts and of the "?" after
    /// them, which shows there is more to read (2.0 review, round 2: nothing said the counts could be hovered);
    /// nothing while nobody is asked.
    /// </summary>
    /// <param name="ar">The frame.</param>
    /// <param name="loc">The localizer.</param>
    /// <param name="occ">The date.</param>
    /// <param name="past">Whether the date is over: then only the "?" with the breakdown.</param>
    internal static void AttendCounts(ArFrame ar, Localizer loc, CalendarOccurrence occ, bool past = false)
    {
        var open = Math.Max(0, occ.Total - occ.Yes - occ.Maybe - occ.No);
        if (CountsText.Answers(occ.Yes, occ.Maybe, occ.No, open, loc) is not { } counts)
        {
            ImGui.NewLine();
            return;
        }

        var breakdown = loc.Get(LocKeys.TeamsAttendCounts, occ.Yes, occ.Maybe, occ.No, occ.Total);

        // A past date shows the player's answer; how the others answered is behind the "?" (2.0 review, round 4).
        if (past)
        {
            ar.HelpMarker(breakdown);
            return;
        }

        ar.RowText(counts, ar.Style.TextMuted);
        ar.Tooltip(breakdown);
        ImGui.SameLine();
        ar.HelpMarker(breakdown);
    }

    /// <summary>An event's hours, "20:00-23:00", or the start alone.</summary>
    internal static string EventHours(CalendarOccurrence occ) =>
        string.IsNullOrEmpty(occ.EndTime) ? occ.Time ?? string.Empty : $"{occ.Time}-{occ.EndTime}";

    private void SetRsvp(long teamId, long eventId, string date, string status)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                var req = new AttendanceRequest { OccurrenceDate = date, Status = status };
                var res = await _teams.SetAttendanceAsync(teamId, eventId, req, CancellationToken.None).ConfigureAwait(false);
                Notify(res.IsSuccess ? T(LocKeys.TeamsSaved) : Describe(res.Error), res.IsSuccess);
                if (res.IsSuccess)
                {
                    _teams.RequestPoll(force: true);
                    _waiting.Expire();
                }
            }
            catch (Exception ex)
            {
                _log.Error($"RSVP failed: {ex.GetType().Name}.");
                Notify(T(LocKeys.TeamsErrorGeneric), false);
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
