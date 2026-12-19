using System.Globalization;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// What the goals page and the team's goals tab share for goals of a team (<c>team-goals</c>): the answer buttons
/// ("Habe ich schon", "Kein Interesse", "Zurücknehmen"), the line where a goal comes from, the state of a character
/// and the lock for hidden numbers. "Habe ich schon" on a goal to learn asks for a second click (agreed with the
/// operator, 2026-11-29). One answer at a time; the outcome of a failed one stays as a message.
/// </summary>
internal sealed class TeamGoalParts : IDisposable
{
    private readonly Localizer _localizer;
    private readonly GoalsService _goals;
    private readonly Func<string> _webAppBase;
    private readonly Action<string> _openLink;
    private readonly ILog _log;
    private readonly CancellationTokenSource _cts = new();
    private volatile bool _writing;
    private volatile string? _message;

    /// <summary>Creates the shared parts.</summary>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="goals">The goals service, which sends the answers.</param>
    /// <param name="webAppBase">The website's base address, for the links.</param>
    /// <param name="openLink">Opens an http(s) address in the browser.</param>
    /// <param name="log">Diagnostics sink.</param>
    public TeamGoalParts(Localizer localizer, GoalsService goals, Func<string> webAppBase, Action<string> openLink, ILog log)
    {
        _localizer = localizer;
        _goals = goals;
        _webAppBase = webAppBase;
        _openLink = openLink;
        _log = log;
    }

    /// <summary>The outcome of the last answer that failed, or <see langword="null"/>.</summary>
    public string? Message => _message;

    private string Language => _localizer.Language == Localizer.German ? Localizer.German : Localizer.English;

    /// <summary>Forgets the message, when the view opens again. A second click waiting for its confirmation runs out by itself.</summary>
    public void Reset() => _message = null;

    /// <summary>The state of a character as a marker with its own icon, and who gave the answer.</summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="participant">The character or placeholder.</param>
    public void DrawState(ArFrame ar, TeamGoalParticipant participant)
    {
        var (text, state, by) = StateOf(participant);
        ar.Badge(text, state, compact: true);
        if (by is not null)
        {
            ImGui.SameLine();
            ar.Caption($"({by})");
        }
    }

    /// <summary>The state of a character as the marker shows it, and who gave the answer, for a table cell.</summary>
    /// <param name="participant">The character or placeholder.</param>
    /// <returns>The marker's text and state, and "gesetzt von ..." or <see langword="null"/>.</returns>
    public (string Text, BadgeState State, string? By) StateOf(TeamGoalParticipant participant)
    {
        var (text, tone) = TeamGoalText.State(participant, _localizer);
        var state = tone switch { GoalHintTone.Good => BadgeState.Ok, GoalHintTone.Missing => BadgeState.Wait, _ => BadgeState.Neutral };
        return (text, state, TeamGoalText.MarkedBy(participant, _localizer));
    }

    /// <summary>A lock for numbers the player keeps to themselves, with the reason on hover: never a 0.</summary>
    /// <param name="ar">The frame scope.</param>
    public void DrawHidden(ArFrame ar)
    {
        ar.IconLabel(string.Empty, FontAwesomeIcon.Lock);
        ar.Tooltip(_localizer.Get(LocKeys.TeamGoalHidden));
    }

    /// <summary>"Aus: duty", which opens the duty's page, and the team's content of it.</summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="goal">The goal of the team.</param>
    public void DrawWhere(ArFrame ar, TeamGoal goal)
    {
        if (goal.Where?.Duty is not { Id: > 0 } duty || string.IsNullOrEmpty(duty.Name))
        {
            return;
        }

        Link(ar, _localizer.Get(LocKeys.TeamGoalFrom, duty.Name), GoalLinks.Duty(duty.Id));
        if (goal.Where.Content is { Name.Length: > 0 } content)
        {
            ar.Caption(_localizer.Get(LocKeys.TeamGoalContent, content.Name));
        }
    }

    /// <summary>
    /// Where the item comes from, as the server words it (<c>goals-source</c>): a link to the duty's page where it
    /// names one, plain text otherwise. Nothing for <see langword="null"/>.
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="source">The line to show, from <see cref="GoalSourceRules"/>.</param>
    public void DrawSource(ArFrame ar, GoalSource? source)
    {
        if (source?.Text is not { Length: > 0 } text)
        {
            return;
        }

        if (source.DutyId is not > 0)
        {
            ar.Paragraph(text, ar.Style.TextMuted);
            return;
        }

        Link(ar, text, GoalLinks.Duty(source.DutyId.Value));
    }

    /// <summary>A line in the link colour that opens a page of the website, with the hand on hover.</summary>
    private void Link(ArFrame ar, string text, string path)
    {
        ar.Paragraph(text, ar.Style.AccentText);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        }

        if (ImGui.IsItemClicked())
        {
            _openLink(_webAppBase() + path);
        }
    }

    /// <summary>The answer buttons on one line, as <see cref="TeamGoalRules.Answers"/> allows them.</summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="teamId">The team.</param>
    /// <param name="goal">The goal of the team.</param>
    /// <param name="participant">Whom the answer is for.</param>
    /// <param name="mayAnswer">Whether the reader may answer for them.</param>
    /// <param name="itemName">The item's name, for a message.</param>
    /// <param name="answered">Called with the team's goals after an answer went through, or with <see langword="null"/> when they are to be read again (409, 403).</param>
    /// <param name="sameLine">
    /// Whether the first button continues the line before it (the goals page) or starts where the cursor is (a
    /// table cell of its own).
    /// </param>
    /// <remarks>
    /// Every answer is the same kind of button, so a column of them reads as one column (2.0 review: "Habe ich
    /// schon" filled and "Kein Interesse" as a bare link did not line up).
    /// </remarks>
    public void DrawAnswers(ArFrame ar, long teamId, TeamGoal goal, TeamGoalParticipant participant, bool mayAnswer, string itemName, Action<TeamGoalBoard?> answered, bool sameLine = true)
    {
        var answers = TeamGoalRules.Answers(goal, participant, mayAnswer);
        if (answers.Count == 0)
        {
            return;
        }

        ImGui.PushID(string.Create(CultureInfo.InvariantCulture, $"{teamId}|{goal.Id}|{participant.CharacterId}|{participant.RosterEntryId}"));
        var first = true;
        foreach (var answer in answers)
        {
            if (sameLine || !first)
            {
                ImGui.SameLine();
            }

            first = false;
            const ButtonKind kind = ButtonKind.Tonal;
            var key = answer switch
            {
                TeamGoalAnswer.Have => LocKeys.TeamGoalAnswerHave,
                TeamGoalAnswer.NoInterest => LocKeys.TeamGoalAnswerNoInterest,
                _ => LocKeys.TeamGoalAnswerTakeBack,
            };
            var label = $"{_localizer.Get(key)}##{answer}";
            var asksTwice = TeamGoalRules.AsksTwice(goal, answer);

            // One answer at a time: while one is on its way, every button waits greyed.
            var clicked = _writing
                ? ar.Button(label, kind, enabled: false)
                : asksTwice ? ar.ArmButton(label, 4f, kind) : ar.Button(label, kind);
            if (asksTwice && ar.BeginRichTooltip())
            {
                ar.Paragraph(_localizer.Get(LocKeys.TeamGoalHaveHint));
                ar.EndRichTooltip();
            }

            if (clicked)
            {
                Send(teamId, goal, participant, answer, itemName, answered);
            }
        }

        ImGui.PopID();
    }

    private void Send(long teamId, TeamGoal goal, TeamGoalParticipant participant, TeamGoalAnswer answer, string itemName, Action<TeamGoalBoard?> answered)
    {
        _writing = true;
        _message = null;
        var language = Language;
        var mark = TeamGoalRules.MarkOf(answer);
        _ = Task.Run(async () =>
        {
            try
            {
                var result = await _goals.MarkTeamGoalAsync(teamId, goal.Id, participant, mark, language, _cts.Token).ConfigureAwait(false);
                if (result.IsSuccess)
                {
                    answered(result.Value?.Data);
                }
                else
                {
                    _message = TeamGoalMessages.Describe(_localizer, result.Error, itemName);

                    // A goal closed meanwhile, or a right taken away: what is shown is out of date, read it again.
                    if (result.Error?.Kind is ApiErrorKind.Conflict or ApiErrorKind.Forbidden)
                    {
                        answered(null);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // closing down
            }
            catch (Exception ex)
            {
                _log.Error($"Team goal answer failed: {ex.GetType().Name}.");
            }
            finally
            {
                _writing = false;
            }
        });
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
    }
}
