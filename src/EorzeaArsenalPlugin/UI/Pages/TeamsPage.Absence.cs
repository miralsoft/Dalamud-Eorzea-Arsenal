using System.Globalization;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// The absence tab: the form to add or change one, and the player's absences in this team. An absence made here
/// holds for this team (<c>POST /teams/{id}/absences</c>); one for every team (<c>team_id</c> 0) belongs to the
/// player's own times, is listed here as such and is changed there.
/// </summary>
public sealed partial class TeamsPage
{
    private const string AbsenceDeleteConfirm = "##deleteAbsence";

    // The widths of the form's fields, in unscaled pixels: a date (the library widens the field where the
    // language's longest date needs more) and the note (a short sentence). The hours take their widest entry.
    private const float AbsenceDateWidth = 160f;
    private const float AbsenceNoteWidth = 360f;

    private int _absenceSort = -1;
    private bool _absenceAscending = true;

    // The absence whose deletion waits for its confirmation, its dates for the question, and the outcome of the
    // last write, shown at the form rather than under the team header.
    private long _absenceDeleteId;
    private string _absenceDeleteText = string.Empty;
    private volatile string? _absenceMessage;

    // One write at a time: a second click on "add" made a second entry.
    private volatile bool _absenceBusy;

    // Counts the times the form was left, so a late reply neither empties nor labels the form of another team.
    private volatile int _absenceEpoch;

    // An absence was written on the times tab: read them again when this tab is drawn.
    private volatile bool _absencesChanged;

    // The day the form proposes, so an untouched form follows midnight.
    private string _absDefault = string.Empty;

    private void DrawAbsence(ArFrame ar)
    {
        var team = CurrentTeam();
        if (team is null)
        {
            NoTeams(ar);
            return;
        }

        if (_absencesChanged)
        {
            _absencesChanged = false;
            _absenceSlot.Reset();
        }

        KeepAbsenceDefaults();
        Ensure(_absenceSlot, team.Id.ToString(), ct => _teams.GetAbsencesAsync(team.Id, ct));

        // Add / edit form, and for which teams it holds.
        using (ar.Card(_editingAbsenceId != 0 ? T(LocKeys.TeamsAbsenceEditing) : T(LocKeys.TeamsAbsenceNew)))
        {
            ar.Caption(_localizer.Get(LocKeys.TeamsAbsenceThisTeamOnly, team.Name ?? $"#{team.Id}"));
            ImGui.SameLine();
            ar.HelpMarker(T(LocKeys.TeamsAbsenceScopeHint));
            ar.Space(Spacing.Item);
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
        DrawAbsenceTable(ar, team.Id, absences);
    }

    /// <summary>
    /// The player's absences as a table: the dates, the hours, the level, which teams it holds for, the note
    /// beside the dates, and "Bearbeiten" / "Löschen" as buttons (deleting asks first). One for every team has no
    /// buttons here: changing it here would turn it into one for this team alone.
    /// </summary>
    private void DrawAbsenceTable(ArFrame ar, long teamId, List<Absence> absences)
    {
        // The dates, hours, level, teams and the two buttons as wide as they are drawn; the note takes the room
        // left. By weight the button columns took room the dates and "Dieses Team" then lacked (2.0 review, round 4).
        TableColumn[] columns =
        [
            new(T(LocKeys.TeamsAbsenceColDates)) { Sortable = false, Fit = true },
            new(T(LocKeys.TeamsAbsenceColHours)) { Sortable = false, Fit = true },
            new(T(LocKeys.TeamsAbsenceColLevel)) { Sortable = false, Fit = true },
            new(T(LocKeys.TeamsAbsenceColFor)) { Sortable = false, Fit = true },
            new(T(LocKeys.TeamsAbsenceNote)) { Sortable = false },
            new(string.Empty) { Sortable = false, Fit = true },
            new(string.Empty) { Sortable = false, Fit = true },
        ];

        Absence? edit = null;
        Absence? delete = null;
        using (var table = ar.Table("##absences", columns, ref _absenceSort, ref _absenceAscending))
        {
            // The main window's content scrolls; the list draws no scroll region of its own.
            foreach (var absence in absences.OrderBy(a => a.FromDate, StringComparer.Ordinal))
            {
                table.Row();
                table.Cell(AbsenceDates(absence));
                table.Cell(AbsenceHours(absence));

                // An older server sends no level, and every absence there is "not there".
                table.Cell(LevelLabel(absence.Level ?? AbsenceRules.LevelAway));
                var forAll = absence.TeamId == 0;
                table.Cell(T(forAll ? LocKeys.TeamsAbsenceAllTeams : LocKeys.TeamsAbsenceThisTeam), forAll ? ar.Style.TextMuted : null);
                table.CellMuted(absence.Note ?? string.Empty);
                if (forAll)
                {
                    table.Cell(string.Empty);
                    table.Cell(string.Empty);
                    continue;
                }

                // Full buttons with their icons, the size "Löschen" has on the times tab (2.0 review, round 2).
                using (table.CellContent())
                {
                    if (ar.Button($"{T(LocKeys.TeamsAbsenceEdit)}##edit{absence.Id}", FontAwesomeIcon.Edit, ButtonKind.Tonal, enabled: !_absenceBusy))
                    {
                        edit = absence;
                    }
                }

                using (table.CellContent())
                {
                    if (ar.Button($"{T(LocKeys.TeamsAbsenceDelete)}##delete{absence.Id}", FontAwesomeIcon.Trash, ButtonKind.Tonal, enabled: !_absenceBusy))
                    {
                        delete = absence;
                    }
                }
            }
        }

        if (edit is not null)
        {
            StartEditing(edit);
        }

        if (delete is not null)
        {
            _absenceDeleteId = delete.Id;
            _absenceDeleteText = AbsenceDates(delete);
            ar.OpenConfirm(AbsenceDeleteConfirm);
        }

        if (ar.ConfirmDialog(AbsenceDeleteConfirm, T(LocKeys.TeamsAbsenceDelete), _localizer.Get(LocKeys.TeamsAbsenceDeleteAsk, _absenceDeleteText), T(LocKeys.TeamsAbsenceDelete), destructive: true) == ConfirmResult.Confirmed
            && _absenceDeleteId != 0)
        {
            DeleteAbsence(teamId, _absenceDeleteId);
            _absenceDeleteId = 0;
        }
    }

    /// <summary>An absence's dates, "30.12.2026 - 02.01.2027" or the one day.</summary>
    private string AbsenceDates(Absence absence) =>
        absence.FromDate == absence.ToDate ? LocalDate(absence.FromDate) : $"{LocalDate(absence.FromDate)} - {LocalDate(absence.ToDate)}";

    /// <summary>An absence's hours, "Ganzer Tag" without any; an end on the next day says so.</summary>
    private string AbsenceHours(Absence absence)
    {
        if (string.IsNullOrEmpty(absence.FromTime) || string.IsNullOrEmpty(absence.ToTime))
        {
            return T(LocKeys.TeamsAbsenceWholeDay);
        }

        return AbsenceRules.RunsPastMidnight(absence.FromTime, absence.ToTime)
            ? $"{absence.FromTime}-{absence.ToTime} ({T(LocKeys.TeamsAbsenceNextDay)})"
            : $"{absence.FromTime}-{absence.ToTime}";
    }

    /// <summary>Puts an absence of this team into the form to be changed.</summary>
    private void StartEditing(Absence absence)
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
        _absenceMessage = null;
    }

    /// <summary>
    /// The absence form: its groups (dates, note, hours, level) an item step apart and the button a section step
    /// below them, from the library's spacing scale (2.0 review, round 2: the button followed the radio row
    /// without a step).
    /// </summary>
    private void DrawAbsenceForm(ArFrame ar, long teamId)
    {
        // The two dates and the note on one line, each under its label, the note as wide as a short sentence; on a
        // narrow window the note (then the second date) moves to the next line.
        using (ar.Flow())
        {
            using (ar.FlowBlock(T(LocKeys.TeamsAbsenceFrom)))
            {
                DateField(ar, "##absFrom", ref _absFrom);
            }

            using (ar.FlowBlock(T(LocKeys.TeamsAbsenceTo)))
            {
                DateField(ar, "##absTo", ref _absTo);
            }

            using (ar.FlowBlock(T(LocKeys.TeamsAbsenceNote), AbsenceNoteWidth))
            {
                ar.TextField("##absNote", ref _absNote, AbsenceRules.MaxNote);
            }
        }

        // Hours and levels arrived with server 1.5; before it the form is the one of Phase D.
        if (AbsenceTimesOffered)
        {
            ar.Space(Spacing.Item);
            ar.Checkbox(T(LocKeys.TeamsAbsenceWholeDay), ref _absWholeDay);
            if (!_absWholeDay)
            {
                // The two hours side by side, under each other on a narrow window; each combo as wide as its
                // widest entry (ArsenalUI 1.3).
                using (ar.Flow())
                {
                    using (ar.FlowBlock(T(LocKeys.TeamsAbsenceFrom)))
                    {
                        HalfHourCombo(ar, "##hhfrom", ref _absFromTime, asEnd: false);
                    }

                    using (ar.FlowBlock(T(LocKeys.TeamsAbsenceTo)))
                    {
                        HalfHourCombo(ar, "##hhto", ref _absToTime, asEnd: true);
                    }
                }
            }

            ar.Space(Spacing.Item);
            ar.Caption(T(LocKeys.TeamsAbsenceLevel));
            ImGui.SameLine();
            ar.HelpMarker(T(LocKeys.TeamsAbsenceLevelHint));
            var levels = AbsenceRules.Levels;
            var levelIndex = Math.Max(0, IndexOf(levels, _absLevel));
            if (ar.RadioGroup("##absLevel", ref levelIndex, [.. levels.Select(LevelLabel)], horizontal: true))
            {
                _absLevel = levels[levelIndex];
            }
        }

        ar.Space(Spacing.Section);
        if (ar.Button(_editingAbsenceId != 0 ? T(LocKeys.TeamsAbsenceUpdate) : T(LocKeys.TeamsAbsenceAdd), _editingAbsenceId != 0 ? FontAwesomeIcon.Save : FontAwesomeIcon.Plus, enabled: !_absenceBusy))
        {
            SubmitAbsence(teamId);
        }

        if (_editingAbsenceId != 0)
        {
            ImGui.SameLine();
            if (ar.Button(T(LocKeys.TeamsAbsenceCancel), ButtonKind.Text, enabled: !_absenceBusy))
            {
                ResetAbsenceForm();
            }
        }

        // What the last write answered, beside the button that sent it.
        if (_absenceMessage is { } message)
        {
            ImGui.SameLine();
            ar.RowText(message, ar.Style.TextMuted);
        }

        if (_absenceError is { } inputError)
        {
            Error(ar, inputError);
        }
    }

    /// <summary>
    /// A date field over the form's ISO date, at the width of a written-out date (the library widens it where the
    /// language's longest date needs more). Clearing it keeps the date it had: a range needs both ends.
    /// </summary>
    private static void DateField(ArFrame ar, string label, ref string isoValue)
    {
        DateOnly? value = DateOnly.TryParseExact(isoValue, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed
            : DateOnly.FromDateTime(DateTime.Now);
        if (ar.DateField(label, ref value, AbsenceDateWidth) && value is { } picked)
        {
            isoValue = picked.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>A dropdown of the day's half hours; an end also offers 24:00.</summary>
    private static void HalfHourCombo(ArFrame ar, string label, ref string value, bool asEnd)
    {
        var times = AbsenceRules.HalfHours(asEnd, value);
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

    /// <summary>Today as the day proposed, also after midnight, while nobody chose another.</summary>
    private void KeepAbsenceDefaults()
    {
        var today = DateOnly.FromDateTime(DateTime.Now).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (_absDefault == today)
        {
            return;
        }

        if (_editingAbsenceId == 0 && _absFrom == _absDefault && _absTo == _absDefault)
        {
            _absFrom = today;
            _absTo = today;
        }

        _absDefault = today;
    }

    /// <summary>The team changed: an entry being changed is let go, and what was said about the last write with it.</summary>
    private void LeaveAbsenceForm()
    {
        _absenceEpoch++;
        _absenceMessage = null;
        _absenceError = null;
        _absenceDeleteId = 0;
        if (_editingAbsenceId != 0)
        {
            ResetAbsenceForm();
        }
    }

    /// <summary>The absences changed: every view that counts with them reads again.</summary>
    private void AbsencesWritten()
    {
        _absencesChanged = true;
        _timesView.AbsencesWritten();
        _teams.RequestPoll(force: true);
        _waiting.Expire();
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
        if (_absenceBusy)
        {
            return;
        }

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
        _absenceMessage = T(LocKeys.TeamsWorking);
        _absenceBusy = true;
        var epoch = _absenceEpoch;
        var oldId = _editingAbsenceId;
        var req = AbsenceRules.BuildRequest(_absFrom, _absTo, fromTime, toTime, level, _absNote, AbsenceTimesOffered);
        _ = Task.Run(async () =>
        {
            try
            {
                var res = await _teams.CreateAbsenceAsync(teamId, req, CancellationToken.None).ConfigureAwait(false);
                if (!res.IsSuccess)
                {
                    AbsenceFailed(epoch, Describe(res.Error));
                    return;
                }

                // "Edit" = create the new range, then remove the old one (there is no update endpoint).
                var replaced = oldId == 0 ||
                    (await _teams.DeleteAbsenceAsync(teamId, oldId, CancellationToken.None).ConfigureAwait(false)).IsSuccess;
                Notify(T(replaced ? LocKeys.TeamsSaved : LocKeys.TeamsAbsenceOldKept), replaced);
                if (epoch == _absenceEpoch)
                {
                    _absenceMessage = replaced ? null : T(LocKeys.TeamsAbsenceOldKept);
                    ResetAbsenceForm();
                }

                AbsencesWritten();
            }
            catch (Exception ex)
            {
                _log.Error($"Absence submit failed: {ex.GetType().Name}.");
                AbsenceFailed(epoch, T(LocKeys.TeamsErrorGeneric));
            }
            finally
            {
                _absenceBusy = false;
            }
        });
    }

    /// <summary>Says why a write failed: at the form it came from, or as a toast when that team is no longer shown.</summary>
    private void AbsenceFailed(int epoch, string why)
    {
        if (epoch == _absenceEpoch)
        {
            _absenceMessage = why;
        }
        else
        {
            Notify(why, false);
        }
    }

    private void DeleteAbsence(long teamId, long absenceId)
    {
        if (_absenceBusy)
        {
            return;
        }

        _absenceBusy = true;
        var epoch = _absenceEpoch;
        _absenceMessage = T(LocKeys.TeamsWorking);
        _ = Task.Run(async () =>
        {
            try
            {
                var res = await _teams.DeleteAbsenceAsync(teamId, absenceId, CancellationToken.None).ConfigureAwait(false);
                if (!res.IsSuccess)
                {
                    AbsenceFailed(epoch, Describe(res.Error));
                    return;
                }

                Notify(T(LocKeys.TeamsSaved), true);
                if (epoch == _absenceEpoch)
                {
                    _absenceMessage = null;

                    // The entry in the form is the one just deleted: saving it would only bring it back.
                    if (_editingAbsenceId == absenceId)
                    {
                        ResetAbsenceForm();
                    }
                }

                AbsencesWritten();
            }
            catch (Exception ex)
            {
                _log.Error($"Absence delete failed: {ex.GetType().Name}.");
                AbsenceFailed(epoch, T(LocKeys.TeamsErrorGeneric));
            }
            finally
            {
                _absenceBusy = false;
            }
        });
    }
}
