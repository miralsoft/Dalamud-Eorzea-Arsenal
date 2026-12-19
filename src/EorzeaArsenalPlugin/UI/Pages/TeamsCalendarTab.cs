using System.Globalization;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;
using EorzeaArsenal.Plugin.Configuration;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// The calendar tab of the Teams page: every team's events (from the shared <see cref="TeamsService"/> poll) in a
/// month, one coloured mark per event in its team's colour. Clicking a day lists its events with RSVP and an "open
/// in web" link. Purely renders the server-expanded occurrences (R8/R9: no recurrence or time zone maths; dates
/// are grouped by the verbatim date string).
/// </summary>
public sealed class TeamsCalendarTab
{
    private readonly TeamsService _teams;
    private readonly PluginConfig _config;
    private readonly ConfigStore _store;
    private readonly Localizer _localizer;
    private readonly ILog _log;
    private readonly Action<string> _openApp;

    // The library keeps the month shown per id; a new id starts again at the current month.
    private int _generation;
    private bool _fresh = true;
    private DateOnly? _selected;
    private volatile string? _actionMessage;

    // The marks per day, worked out again only when the poll brought a new list or the theme changed.
    private IReadOnlyList<CalendarOccurrence>? _marksSource;
    private uint _marksTheme;
    private Dictionary<DateOnly, uint[]> _marks = [];

    /// <summary>Creates the tab.</summary>
    /// <param name="teams">Teams service (calendar cache and RSVP write).</param>
    /// <param name="config">Live config.</param>
    /// <param name="store">Key store.</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="log">Diagnostics sink.</param>
    /// <param name="openApp">Opens a path of the website (starting with <c>/</c>).</param>
    public TeamsCalendarTab(TeamsService teams, PluginConfig config, ConfigStore store, Localizer localizer, ILog log, Action<string> openApp)
    {
        _teams = teams;
        _config = config;
        _store = store;
        _localizer = localizer;
        _log = log;
        _openApp = openApp;
    }

    private string T(string key) => _localizer.Get(key);

    private CultureInfo Culture => _localizer.Language == Localizer.German ? new CultureInfo("de-DE") : CultureInfo.InvariantCulture;

    /// <summary>
    /// What opening the calendar did as a window of its own: back to the current month, and a fresh poll
    /// requested. Called when the calendar tab is selected from outside.
    /// </summary>
    public void Reset()
    {
        _generation++;
        _fresh = true;
        if (_config is { Enabled: true, TosAccepted: true, SyncTeams: true } && _store.HasKey)
        {
            _teams.RequestPoll();
        }
    }

    /// <summary>Draws the tab.</summary>
    /// <param name="ar">The frame scope.</param>
    public void Draw(ArFrame ar)
    {
        DrawHeader(ar);
        ar.Gap();
        DrawMonth(ar);
        DrawLegends(ar);
        ar.Divider();
        DrawSelectedDay(ar);
    }

    private void DrawHeader(ArFrame ar)
    {
        if (ar.Button(T(LocKeys.TeamsRefresh), ButtonKind.Tonal))
        {
            _teams.RequestPoll(force: true);
        }

        ImGui.SameLine();
        var webTeam = WebTeamId();
        if (ar.Button(T(LocKeys.TeamsCalendarOpenWeb), ButtonKind.Text, enabled: webTeam is not null) && webTeam is { } teamId)
        {
            var date = (_selected ?? DateOnly.FromDateTime(DateTime.Now)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            _openApp($"/teams/{teamId}/kalender?date={date}");
        }

        if (_actionMessage is { } msg)
        {
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ar.Caption(msg);
        }
    }

    private void DrawMonth(ArFrame ar)
    {
        RefreshMarks(ar);

        // On a fresh start the month shown is the current one, even when the day still selected lies elsewhere:
        // the library starts a new id at the selected day, so it is held back for that one frame.
        var today = DateOnly.FromDateTime(DateTime.Now);
        var selected = _fresh && _selected is { } held && (held.Year != today.Year || held.Month != today.Month) ? null : _selected;
        _fresh = false;
        var marks = _marks;
        if (ar.Calendar(string.Create(CultureInfo.InvariantCulture, $"##teamsCalendar{_generation}"), ref selected, date => marks.TryGetValue(date, out var colours) ? colours : []))
        {
            _selected = selected;
        }
    }

    /// <summary>One mark per event in its team's colour, by day, from the poll's list.</summary>
    private void RefreshMarks(ArFrame ar)
    {
        var calendar = _teams.Calendar;
        if (ReferenceEquals(calendar, _marksSource) && _marksTheme == ar.Style.Accent.Fill)
        {
            return;
        }

        _marksSource = calendar;
        _marksTheme = ar.Style.Accent.Fill;
        _marks = calendar
            .Where(o => o.Date is not null)
            .GroupBy(o => o.Date!, StringComparer.Ordinal)
            .Select(g => (Ok: DateOnly.TryParseExact(g.Key, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day), Day: day, Events: g))
            .Where(x => x.Ok)
            .ToDictionary(x => x.Day, x => x.Events.OrderBy(o => o.Time, StringComparer.Ordinal).Select(o => TeamColor(ar, o.TeamId)).ToArray());
    }

    /// <summary>
    /// A team's colour, from the theme's own fills in the order the library's charts use for their series, so
    /// events are attributable at a glance. The attendance state is not told by this colour: the day's list
    /// shows it with a shape and words.
    /// </summary>
    private static uint TeamColor(ArFrame ar, long teamId) => (int)((ulong)teamId % 8UL) switch
    {
        0 => ar.Style.Accent.Fill,
        1 => ar.Style.House.Fill,
        2 => ar.Style.Ok.Fill,
        3 => ar.Style.Wait.Fill,
        4 => ar.Style.Miss.Fill,
        5 => ar.Style.AccentLine,
        6 => ar.Style.Danger.Fill,
        _ => ar.Style.HouseText,
    };

    private void DrawLegends(ArFrame ar)
    {
        var teams = _teams.Calendar
            .GroupBy(o => o.TeamId)
            .Select(g => (g.First().TeamName ?? $"#{g.Key}", TeamColor(ar, g.Key)))
            .ToList();
        if (teams.Count > 0)
        {
            ar.CalendarLegend(teams);
        }

        // The attendance of an event, as the day's list marks it: each state has its own shape.
        ar.StatusDot(StatusKind.Online, T(LocKeys.TeamsCalAllPresent));
        ImGui.SameLine();
        ar.StatusDot(StatusKind.Busy, T(LocKeys.TeamsCalUnclear));
        ImGui.SameLine();
        ar.StatusDot(StatusKind.Error, T(LocKeys.TeamsCalMissing));
    }

    private void DrawSelectedDay(ArFrame ar)
    {
        if (_selected is not { } date)
        {
            ar.Caption(T(LocKeys.TeamsCalendarPickDay));
            return;
        }

        var today = DateOnly.FromDateTime(DateTime.Now);
        var key = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        ar.Heading(date.ToDateTime(TimeOnly.MinValue).ToString("D", Culture));

        var events = _teams.Calendar.Where(o => o.Date == key).OrderBy(o => o.Time).ToList();
        if (events.Count == 0)
        {
            ar.Caption(T(LocKeys.TeamsNoEvents));
            return;
        }

        var past = date < today;

        // The main window's content scrolls; the list draws no scroll region of its own.
        foreach (var teamGroup in events.GroupBy(o => o.TeamId).OrderBy(g => g.First().TeamName, StringComparer.OrdinalIgnoreCase))
        {
            var teamName = teamGroup.First().TeamName ?? $"#{teamGroup.Key}";
            ar.CalendarLegend([(teamName, TeamColor(ar, teamGroup.Key))]);

            foreach (var occ in teamGroup.OrderBy(o => o.Time))
            {
                ImGui.PushID($"ev_{occ.EventId}_{occ.Date}");
                DrawEvent(ar, occ, key, past);
                ImGui.PopID();
            }

            ar.Divider();
        }
    }

    private void DrawEvent(ArFrame ar, CalendarOccurrence occ, string key, bool past)
    {
        var (status, statusKey) = TeamsPage.EventStatus(occ);
        ar.StatusDot(status);
        ar.Tooltip(T(statusKey));
        ImGui.SameLine();

        var time = $"{occ.Time}" + (string.IsNullOrEmpty(occ.EndTime) ? string.Empty : $"–{occ.EndTime}");
        var signedOff = string.Equals(occ.OwnStatus, "no", StringComparison.OrdinalIgnoreCase);
        TeamsPage.EventText(ar, $"{time}  {occ.Title}", muted: past || signedOff, struck: signedOff);

        ImGui.SameLine();
        var kind = string.Equals(occ.Kind, "recurring", StringComparison.OrdinalIgnoreCase) ? LocKeys.TeamsRecurring : LocKeys.TeamsSingle;
        ar.Caption($"({T(kind)})");

        ar.Caption(_localizer.Get(LocKeys.TeamsAttendCounts, occ.Yes, occ.Maybe, occ.No, occ.Total));

        Rsvp(ar, occ, "yes", LocKeys.TeamsRsvpYes, past);
        ImGui.SameLine();
        Rsvp(ar, occ, "maybe", LocKeys.TeamsRsvpMaybe, past);
        ImGui.SameLine();
        Rsvp(ar, occ, "no", LocKeys.TeamsRsvpNo, past);

        ImGui.SameLine();
        if (ar.Button(T(LocKeys.TeamsCalendarOpenWeb), ButtonKind.Text))
        {
            _openApp($"/teams/{occ.TeamId}/termine?event={occ.EventId}&date={key}");
        }
    }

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
                _actionMessage = res.IsSuccess ? T(LocKeys.TeamsSaved) : T(LocKeys.TeamsErrorGeneric);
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

    /// <summary>
    /// This calendar spans every team, but the web calendar is per team, so the header link uses the team of
    /// the selected day, falling back to any team that has an occurrence at all.
    /// </summary>
    private long? WebTeamId()
    {
        if (_selected is { } day)
        {
            var key = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var hit = _teams.Calendar.FirstOrDefault(o => o.Date == key);
            if (hit is not null)
            {
                return hit.TeamId;
            }
        }

        return _teams.Calendar.Select(o => (long?)o.TeamId).FirstOrDefault();
    }
}
