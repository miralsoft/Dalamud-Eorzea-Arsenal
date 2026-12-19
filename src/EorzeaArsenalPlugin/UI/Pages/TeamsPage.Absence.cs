using System.Globalization;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>The absence tab: the form to add or change one, and the player's absences in this team.</summary>
public sealed partial class TeamsPage
{
    private void DrawAbsence(ArFrame ar)
    {
        var team = CurrentTeam();
        if (team is null)
        {
            NoTeams(ar);
            return;
        }

        Ensure(_absenceSlot, team.Id.ToString(), ct => _teams.GetAbsencesAsync(team.Id, ct));

        // Add / edit form.
        using (ar.Card(_editingAbsenceId != 0 ? T(LocKeys.TeamsAbsenceEditing) : T(LocKeys.TeamsAbsenceNew)))
        {
            DrawAbsenceForm(ar, team.Id);
        }

        ar.Gap();

        if (_absenceSlot.Loading)
        {
            Loading(ar);
            return;
        }

        if (_absenceSlot.Error is { } err)
        {
            Error(ar, err);
            return;
        }

        var absences = _absenceSlot.Value?.Items ?? [];
        if (absences.Count == 0)
        {
            ar.EmptyState(T(LocKeys.TeamsTabAbsence), T(LocKeys.TeamsNoAbsences), FontAwesomeIcon.CalendarTimes);
            return;
        }

        ar.Heading(T(LocKeys.TeamsAbsenceCurrent));

        // The main window's content scrolls; the list draws no scroll region of its own.
        foreach (var absence in absences.OrderBy(a => a.FromDate, StringComparer.Ordinal))
        {
            ImGui.PushID($"abs_{absence.Id}");
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(absence.FromDate == absence.ToDate
                ? LocalDate(absence.FromDate)
                : $"{LocalDate(absence.FromDate)}  →  {LocalDate(absence.ToDate)}");
            if (!string.IsNullOrEmpty(absence.FromTime) && !string.IsNullOrEmpty(absence.ToTime))
            {
                ImGui.SameLine();
                ImGui.TextUnformatted(AbsenceRules.RunsPastMidnight(absence.FromTime, absence.ToTime)
                    ? $"{absence.FromTime}-{absence.ToTime} ({T(LocKeys.TeamsAbsenceNextDay)})"
                    : $"{absence.FromTime}-{absence.ToTime}");
            }

            // An older server sends no level, and every absence there is "not there", which needs no label.
            if (absence.Level is { } level && !AbsenceRules.CountsAsAway(level))
            {
                ImGui.SameLine();
                ar.Badge(LevelLabel(level), BadgeState.Neutral, compact: true);
            }

            if (absence.TeamId == 0)
            {
                ImGui.SameLine();
                ar.Badge(T(LocKeys.TeamsAbsenceAllTeams), BadgeState.Neutral, compact: true);
            }

            if (!string.IsNullOrEmpty(absence.Note))
            {
                ImGui.SameLine();
                ar.Caption($"({absence.Note})");
            }

            // One for every team belongs to the player's own times, not to this team: editing it here
            // would turn it into an absence for this team alone. It is managed under the times instead.
            if (absence.TeamId != 0)
            {
                ImGui.SameLine();
                if (ar.Button(T(LocKeys.TeamsAbsenceEdit), ButtonKind.Text))
                {
                    _editingAbsenceId = absence.Id;
                    _absFrom = absence.FromDate ?? _absFrom;
                    _absTo = absence.ToDate ?? _absTo;
                    _absNote = absence.Note ?? string.Empty;
                    _absWholeDay = string.IsNullOrEmpty(absence.FromTime) || string.IsNullOrEmpty(absence.ToTime);
                    _absFromTime = absence.FromTime ?? _absFromTime;
                    _absToTime = absence.ToTime ?? _absToTime;
                    _absLevel = absence.Level ?? AbsenceRules.LevelAway;
                    _absenceError = null;
                }

                ImGui.SameLine();
                if (ar.Button(T(LocKeys.TeamsAbsenceDelete), ButtonKind.Text))
                {
                    DeleteAbsence(team.Id, absence.Id);
                }
            }

            ImGui.PopID();
        }
    }

    private void DrawAbsenceForm(ArFrame ar, long teamId)
    {
        using (var grid = ar.Grid("##absDates", 200f))
        {
            grid.Cell();
            DateField(ar, T(LocKeys.TeamsAbsenceFrom) + "##absFrom", ref _absFrom);
            grid.Cell();
            DateField(ar, T(LocKeys.TeamsAbsenceTo) + "##absTo", ref _absTo);
        }

        // Hours and levels arrived with server 1.5; before it the form is the one of Phase D.
        if (AbsenceTimesOffered)
        {
            ar.Checkbox(T(LocKeys.TeamsAbsenceWholeDay), ref _absWholeDay);
            if (!_absWholeDay)
            {
                using var grid = ar.Grid("##absHours", 200f);
                grid.Cell();
                HalfHourCombo(ar, T(LocKeys.TeamsAbsenceFrom) + "##hhfrom", ref _absFromTime, asEnd: false);
                grid.Cell();
                HalfHourCombo(ar, T(LocKeys.TeamsAbsenceTo) + "##hhto", ref _absToTime, asEnd: true);
            }

            ar.Caption(T(LocKeys.TeamsAbsenceLevel));
            var levels = AbsenceRules.Levels;
            var levelIndex = Math.Max(0, IndexOf(levels, _absLevel));
            if (ar.RadioGroup("##absLevel", ref levelIndex, [.. levels.Select(LevelLabel)], horizontal: true))
            {
                _absLevel = levels[levelIndex];
            }

            ar.Caption(T(LocKeys.TeamsAbsenceLevelHint));
        }

        // Pushed rather than set for the next item: the label above the field is an item of its own.
        ImGui.PushItemWidth(ar.Px(280f));
        ar.TextField(T(LocKeys.TeamsAbsenceNote), ref _absNote, AbsenceRules.MaxNote);
        ImGui.PopItemWidth();

        if (ar.Button(_editingAbsenceId != 0 ? T(LocKeys.TeamsAbsenceUpdate) : T(LocKeys.TeamsAbsenceAdd)))
        {
            SubmitAbsence(teamId);
        }

        if (_editingAbsenceId != 0)
        {
            ImGui.SameLine();
            if (ar.Button(T(LocKeys.TeamsAbsenceCancel), ButtonKind.Text))
            {
                ResetAbsenceForm();
            }
        }

        if (_absenceError is { } inputError)
        {
            Error(ar, inputError);
        }
    }

    /// <summary>A date field over the form's ISO date. Clearing it keeps the date it had: a range needs both ends.</summary>
    private static void DateField(ArFrame ar, string label, ref string isoValue)
    {
        DateOnly? value = DateOnly.TryParseExact(isoValue, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed
            : DateOnly.FromDateTime(DateTime.Now);
        if (ar.DateField(label, ref value) && value is { } picked)
        {
            isoValue = picked.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>A dropdown of the day's half hours; an end also offers 24:00.</summary>
    private static void HalfHourCombo(ArFrame ar, string label, ref string value, bool asEnd)
    {
        var times = AbsenceRules.HalfHours(asEnd);
        var index = Math.Max(0, IndexOf(times, value));
        if (ar.Combo(label, ref index, times))
        {
            value = times[index];
        }
    }

    private static int IndexOf(IReadOnlyList<string> items, string value)
    {
        for (var i = 0; i < items.Count; i++)
        {
            if (string.Equals(items[i], value, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private void ResetAbsenceForm()
    {
        _editingAbsenceId = 0;
        _absNote = string.Empty;
        _absWholeDay = true;
        _absLevel = AbsenceRules.LevelAway;
        _absenceError = null;
    }

    /// <summary>Whether the server takes hours and levels on an absence (server 1.5).</summary>
    private bool AbsenceTimesOffered => _hasFeature(FeatureNames.TeamAvailability);

    private string LevelLabel(string level) => level switch
    {
        AbsenceRules.LevelCan => T(LocKeys.TeamsAbsenceLevelCan),
        AbsenceRules.LevelIfNeeded => T(LocKeys.TeamsAbsenceLevelIfNeeded),
        _ => T(LocKeys.TeamsAbsenceLevelAway),
    };

    private void SubmitAbsence(long teamId)
    {
        // The server's checks, made here first so the player reads the plugin's sentence, not a 400 (R18).
        var timed = AbsenceTimesOffered && !_absWholeDay;
        var level = AbsenceTimesOffered ? _absLevel : AbsenceRules.LevelAway;
        var fromTime = timed ? _absFromTime : null;
        var toTime = timed ? _absToTime : null;
        var problem = AbsenceRules.Validate(_absFrom, _absTo, fromTime, toTime, level, DateOnly.FromDateTime(DateTime.Now));
        if (problem is { } p)
        {
            _absenceError = p switch
            {
                AbsenceInputError.RangeInvalid => T(LocKeys.TeamsAbsenceRangeInvalid),
                AbsenceInputError.OutOfWindow => T(LocKeys.TeamsAbsenceOutOfWindow),
                AbsenceInputError.InvalidTimes => T(LocKeys.TeamsAbsenceTimesInvalid),
                _ => T(LocKeys.TeamsAbsenceInvalid),
            };
            return;
        }

        _absenceError = null;
        _actionMessage = T(LocKeys.TeamsWorking);
        var oldId = _editingAbsenceId;
        var req = AbsenceRules.BuildRequest(_absFrom, _absTo, fromTime, toTime, level, _absNote, AbsenceTimesOffered);
        _ = Task.Run(async () =>
        {
            try
            {
                var res = await _teams.CreateAbsenceAsync(teamId, req, CancellationToken.None).ConfigureAwait(false);
                if (!res.IsSuccess)
                {
                    _actionMessage = Describe(res.Error);
                    return;
                }

                // "Edit" = create the new range, then remove the old one (there is no update endpoint).
                if (oldId != 0)
                {
                    await _teams.DeleteAbsenceAsync(teamId, oldId, CancellationToken.None).ConfigureAwait(false);
                }

                _actionMessage = T(LocKeys.TeamsSaved);
                ResetAbsenceForm();
                _absenceSlot.Reset();
            }
            catch (Exception ex)
            {
                _log.Error($"Absence submit failed: {ex.GetType().Name}.");
                _actionMessage = T(LocKeys.TeamsErrorGeneric);
            }
        });
    }

    private void DeleteAbsence(long teamId, long absenceId)
    {
        _actionMessage = T(LocKeys.TeamsWorking);
        _ = Task.Run(async () =>
        {
            try
            {
                var res = await _teams.DeleteAbsenceAsync(teamId, absenceId, CancellationToken.None).ConfigureAwait(false);
                _actionMessage = res.IsSuccess ? T(LocKeys.TeamsSaved) : Describe(res.Error);
                if (res.IsSuccess)
                {
                    _absenceSlot.Reset();
                }
            }
            catch (Exception ex)
            {
                _log.Error($"Absence delete failed: {ex.GetType().Name}.");
                _actionMessage = T(LocKeys.TeamsErrorGeneric);
            }
        });
    }
}
