using System.Globalization;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Api;
using EorzeaArsenal.Core;
using EorzeaArsenal.Gear;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// Where a person answers the questions a sync could not answer, and clears the rows that no gearset in
/// game occupies any more. A page of the main window; it replaces the 1.x reconciliation window.
/// </summary>
/// <remarks>
/// <para>
/// One question at a time, because each answer changes the candidates for the next one. The bulk door is
/// there for the one morning it is the right shape: somebody who kept sets on the website and installs the
/// plugin gets asked once per row before they have done anything, and twenty carousel views is where people
/// leave the page.
/// </para>
/// <para>
/// It offers exactly what the server said it would accept and nothing else. No free picker over the
/// unattached rows, because that would put a decision in front of somebody that the server then has to
/// refuse, and they did nothing wrong.
/// </para>
/// <para>
/// Almost everything this page draws contains a name somebody else chose: a gearset name, a team name. It
/// goes only through ArsenalUI components that draw it unformatted (paragraphs, tooltips, table cells,
/// callouts, combo entries), so a percent sign in a team name stays a percent sign. Names never go into a
/// button label or a caption, which read "##" as the start of an identifier.
/// </para>
/// </remarks>
public sealed class ReviewPage : IMainPage
{
    /// <summary>Icon edge length on a card. The strip has to read as gear at a glance, not as a toolbar.</summary>
    private const float IconSize = 32f;

    /// <summary>
    /// Edge length of a comparison tile. The same size the gear page uses, so the two read as one thing.
    /// </summary>
    private const float TileSize = 48f;

    /// <summary>A tile with nothing on it: no tooltip, no marks, the placeholder only.</summary>
    private static readonly GameTileMarks NoMarks = new();

    // The character-screen layout, the same one the gear page uses: each row holds a left and a right
    // slot at the same height. Two pages showing the same gear in two arrangements would be two things
    // to learn instead of one.
    private static readonly (string Left, string Right)[] GridRows =
    [
        ("Weapon", "OffHand"),
        ("Head", "Ears"),
        ("Body", "Neck"),
        ("Hands", "Wrists"),
        ("Legs", "RingLeft"),
        ("Feet", "RingRight"),
    ];

    /// <summary>
    /// Slots a job may legitimately not have at all, as opposed to have and leave empty.
    /// </summary>
    /// <remarks>
    /// Only the off hand. A Paladin carries a shield there and a crafter or gatherer a second tool, so on
    /// those sets the slot is filled and never reaches the placeholder; on a Dragoon nothing in the game
    /// can ever go there, and a placeholder there invites the reader to look for what is missing.
    /// </remarks>
    private static readonly IReadOnlySet<string> OptionalSlots =
        new HashSet<string>(["OffHand"], StringComparer.Ordinal);

    private readonly ReviewService _review;
    private readonly KeyScopeService _keyScopes;
    private readonly Localizer _localizer;
    private readonly Func<string?> _currentCharacter;
    private readonly Action _afterDecision;
    private readonly Func<int, string> _itemName;
    private readonly Func<int, uint> _itemIcon;
    private readonly Action<string> _openLink;

    /// <summary>Which number a gearset carries in game, by identity, or null where that is not known.</summary>
    private readonly Func<string, int?> _liveNumber;
    private readonly ILog _log;

    private int _alsoSettled;

    // Set on a background thread, acted on in Draw. The sets below are touched by the drawing thread only,
    // and that is the whole safety argument: a Clear() from a task while Draw is asking Contains() is a
    // race on a HashSet, and an exception on the framework thread breaks the page rather than logging.
    private volatile bool _resetAfterDecision;

    // Which cards currently show the other set instead of their own. Drawing state only, so it lives on
    // the drawing thread like the rest and is never touched from a task.
    private readonly HashSet<string> _showOther = new(StringComparer.Ordinal);

    /// <summary>Inventory rows whose gear grid the reader has opened.</summary>
    private readonly HashSet<string> _showGear = new(StringComparer.Ordinal);

    // Which candidate of the current question has its comparison open. Two full grids under one another
    // is the wall this page keeps growing back into, so only one is drawn at a time.
    private string? _openCandidate;

    /// <summary>The token of the reading these per-card choices were made against.</summary>
    private string? _shownToken;

    /// <summary>Since when there has been nothing left to decide, or nothing while something waits.</summary>
    private DateTime? _settledSince;

    /// <summary>Whether this showing was to answer something, and may therefore end by finishing itself.</summary>
    private bool _closeWhenDone;

    /// <summary>When the character-changed guard last asked for a fresh read.</summary>
    private DateTime _guardRefreshedAt = DateTime.MinValue;

    private readonly HashSet<string> _struckOut = new(StringComparer.Ordinal);

    /// <summary>Which decision is on screen: questions first, then the rows no gearset occupies.</summary>
    private int _card;
    private bool _showAside;
    private bool _staleNotice;

    /// <summary>
    /// Why the last click was refused, or <see langword="null"/>. Set on the task that ran the call and read
    /// by the drawing thread, like <see cref="_staleNotice"/>; a boxed enum is written in one step.
    /// </summary>
    private ReviewRefusal? _refusal;

    /// <summary>Whether the page is in view, between <see cref="OnShow"/> and <see cref="OnHide"/>.</summary>
    private bool _visible;

    /// <summary>Something asked for the page while it was not in view.</summary>
    private bool _requested;

    /// <summary>Nothing is left to decide and the page has said so long enough: the window may go back.</summary>
    private bool _finished;

    private Pending? _pending;

    /// <summary>Creates the page.</summary>
    /// <param name="review">The service that holds the questions.</param>
    /// <param name="keyScopes">What the stored key may do, so a delete it may not do is shown locked.</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="currentCharacter">The character on screen.</param>
    /// <param name="afterDecision">
    /// Called after a decision landed, so the sync path can drop its unchanged guard and re-learn the
    /// mapping on the next push.
    /// </param>
    /// <param name="itemName">Resolves an item id to its name in the player language.</param>
    /// <param name="itemIcon">Resolves an item id to its game icon id, or zero when it has none.</param>
    /// <param name="openLink">Opens an http(s) url, already guarded against other schemes.</param>
    /// <param name="liveNumber">Which number a gearset carries in game, by identity, or null when unknown.</param>
    /// <param name="log">Diagnostics sink, so an escaped exception is not simply lost.</param>
    public ReviewPage(
        ReviewService review,
        KeyScopeService keyScopes,
        Localizer localizer,
        Func<string?> currentCharacter,
        Action afterDecision,
        Func<int, string> itemName,
        Func<int, uint> itemIcon,
        Action<string> openLink,
        Func<string, int?> liveNumber,
        ILog log)
    {
        _review = review;
        _keyScopes = keyScopes;
        _localizer = localizer;
        _currentCharacter = currentCharacter;
        _afterDecision = afterDecision;
        _itemName = itemName;
        _itemIcon = itemIcon;
        _openLink = openLink;
        _liveNumber = liveNumber;
        _log = log;
    }

    /// <inheritdoc />
    public bool Finished => _finished;

    /// <inheritdoc />
    public bool Requested => _requested;

    /// <summary>
    /// Whether anything is clickable right now: a call in flight, or a rate limit being waited out.
    /// </summary>
    /// <remarks>
    /// The second half matters as much as the first. While the service is holding off, a click would be
    /// swallowed silently, and a button that looks alive and does nothing is worse feedback than one that
    /// is plainly greyed out.
    /// </remarks>
    private bool Blocked => _review.IsBusy || _review.BackoffRemaining is not null;

    private string T(string key) => _localizer.Get(key);

    private string T(string key, params object[] args) => _localizer.Get(key, args);

    /// <summary>
    /// Asks the main window for this page, which also holds automatic pushes back and re-reads the
    /// questions once it is shown. Where the plugin opened the 1.x window, it calls this.
    /// </summary>
    /// <remarks>
    /// Only while the page is not in view. A request taken while it is shown would outlive the showing and
    /// pull the reader back to this page the moment they go to another one.
    /// </remarks>
    public void Request()
    {
        if (!_visible)
        {
            _requested = true;
        }
    }

    /// <inheritdoc />
    public void ClearRequest() => _requested = false;

    /// <inheritdoc />
    public void OnShow()
    {
        _visible = true;
        _requested = false;
        _finished = false;
        _review.IsOpen = true;
        _staleNotice = false;
        _refusal = null;
        _settledSince = null;

        // Once per key, so a delete the key may not do is drawn locked before anybody presses it, and again
        // on each showing while it is locked, because allowing it on the website keeps the same key. Nothing
        // waits on it: until it answers, and on a server that cannot answer, the button stays live and a
        // 403 decides.
        _ = _keyScopes.RecheckAsync(ScopeUtil.GearDelete, CancellationToken.None);

        // Whether finishing by itself is the right thing at all, decided once, here. The page finishes when
        // the last decision is answered, which is what somebody who came to answer them wants. Somebody who
        // opened it with nothing waiting came for the archive of put-aside rows, and sending them back to the
        // overview two seconds later would be the page undoing their click.
        _closeWhenDone = _review.Current is { } state && (state.Held.Count > 0 || state.OpenOrphans.Any());

        Refresh();
    }

    /// <inheritdoc />
    public void OnHide()
    {
        _visible = false;
        _requested = false;
        _review.IsOpen = false;
    }

    /// <summary>
    /// Runs a call off the drawing thread and swallows nothing silently.
    /// </summary>
    /// <param name="work">The call.</param>
    /// <remarks>
    /// A bare fire-and-forget task turns any escaped exception into an unobserved one, which in a plugin
    /// means it disappears. Cancellation is the ordinary way this ends, since the service cancels everything in
    /// flight when the plugin unloads, so that one is not worth a line in the log.
    /// </remarks>
    private void Run(Func<Task> work) => _ = Task.Run(async () =>
    {
        try
        {
            await work().ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // The plugin is going away, or the page was left. Nothing to say.
        }
        catch (Exception ex)
        {
            _log.Error($"Review call threw: {ex.GetType().Name}.");
        }
    });

    private void Refresh()
    {
        if (_currentCharacter() is { Length: > 0 } cid)
        {
            Run(() => _review.RefreshAsync(cid, CancellationToken.None));
        }
    }

    /// <inheritdoc />
    public void Draw(ArFrame ar)
    {
        // The 1.x window ran at a larger text scale with wider spacing, because everything here is read
        // once and read carefully before pressing something irreversible. As a page it draws in the main
        // window's theme: ArsenalUI spaces its cards, callouts and buttons for that, and a scale or a style
        // pushed here would restyle the whole window around the page.
        if (_resetAfterDecision)
        {
            // The question that was on screen may be gone and the rest have shifted up, so walking back to
            // the first is the honest thing: the list is re-sorted most likely first, and it is not the same
            // carousel any more.
            _resetAfterDecision = false;
            _card = 0;
        }

        DrawHeader(ar);
        ar.Gap();

        // The questions belong to one character. Switching in game while this is open would leave somebody
        // answering about a character they are no longer playing: the answers would still be right for that
        // character, which is precisely what makes it confusing rather than harmless.
        var onScreen = _currentCharacter();
        if (onScreen is { Length: > 0 } &&
            _review.CurrentCidHash is { Length: > 0 } shown &&
            !string.Equals(onScreen, shown, StringComparison.Ordinal) &&
            !Blocked)
        {
            // Once every couple of seconds, not once per frame. This ran inside Draw with nothing holding
            // it back: the service has a lock, so the calls could not overlap, but they queued rather
            // than being dropped, and every one of them eventually became a request. Switching character
            // would fire them as fast as the server answered until the rate limiter closed the door,
            // which is precisely when the new character needs its questions read. Still on a timer rather
            // than once ever, so a refresh that fails is tried again.
            if (DateTime.UtcNow - _guardRefreshedAt > TimeSpan.FromSeconds(2))
            {
                _guardRefreshedAt = DateTime.UtcNow;
                Refresh();
            }

            ar.Callout(T(LocKeys.ReviewTitle), T(LocKeys.ReviewCharacterChanged), CalloutKind.Info);
            return;
        }

        // Nothing else is reachable while a second click is waiting: the point of asking is lost if the
        // rest of the page is still live behind it.
        if (DrawPending(ar))
        {
            return;
        }

        if (_review.LastOutcome == ReviewOutcome.Unavailable)
        {
            ar.EmptyState(T(LocKeys.ReviewTitle), T(LocKeys.ReviewUnavailable), FontAwesomeIcon.Ban);
            return;
        }

        if (_review.Current is not { } state)
        {
            ar.EmptyState(T(LocKeys.ReviewTitle), T(LocKeys.ReviewNothing), FontAwesomeIcon.CheckCircle);
            return;
        }

        // Every choice made on these cards belongs to one reading of the state and dies with it. The picked
        // candidate, the flipped comparisons and the struck-out pairings were all made against the mapping
        // in front of the player, and the token is exactly the name of that mapping: a new one means the
        // server recomputed, and a selection made against the old one is a leftover pretending to be an
        // answer. This was visible: after a bulk accept, a candidate picked minutes earlier was still in
        // the box while every sentence around it described the server's fresh proposal. Clearing on the
        // token covers every way the state can change, a decision, the shortcut, "read again", a push
        // finishing in the background, rather than one clear per path with the next path forgotten.
        if (state.StateToken is { Length: > 0 } token &&
            !string.Equals(token, _shownToken, StringComparison.Ordinal))
        {
            _shownToken = token;
            _openCandidate = null;
            _showOther.Clear();
            _showGear.Clear();
            _struckOut.Clear();
        }

        DrawNotices(ar, state);
        ar.Divider();

        // Nothing left to decide finishes the page by itself, and the main window goes back to the
        // overview. It is only ever reached from the rail entry and the overview's notice, and both are
        // shown only while something waits, so once the last answer is given there is nothing here to come
        // back for: staying makes the player leave a page whose whole content is the word "done".
        //
        // After a moment rather than at once. The answer that emptied it has just been applied and the
        // line saying so, including the count of questions that settled themselves with it, would
        // otherwise be gone in the same frame it appeared. A page that vanishes on a press reads as a
        // mis-click; one that says it is finished and then goes reads as finished.
        //
        // Not while a call is in flight, and not while the archive of put-aside rows is open: those are
        // decided rather than waiting, so they do not hold the page on their own, but somebody who
        // unfolded them is looking at something.
        var decided = state.Held.Count == 0 && !state.OpenOrphans.Any();
        if (decided && _closeWhenDone && !Blocked && !_showAside)
        {
            _settledSince ??= DateTime.UtcNow;
            if (DateTime.UtcNow - _settledSince > TimeSpan.FromSeconds(2.5))
            {
                _finished = true;
            }
        }
        else
        {
            _settledSince = null;
        }

        // Said whenever nothing is open, archive or no archive. It used to hang on a condition that counted
        // put-aside rows as well, so a player who had ever set anything aside got no line at all: the last
        // answer landed, the cards vanished and the page went two seconds later with nothing having said
        // it was finished. Rows in the archive are decided, and "nothing open" is true beside them.
        if (decided)
        {
            ar.EmptyState(T(LocKeys.ReviewTitle), T(LocKeys.ReviewNothing), FontAwesomeIcon.CheckCircle);
        }

        var anything = state.Held.Count > 0 || state.Orphans.Count > 0;
        if (!anything)
        {
            return;
        }

        // Above the carousel, not under it. The bulk door is about every question at once and has nothing
        // to do with the card in front of you, so it belongs where a shortcut belongs: offered before the
        // work, not discovered after scrolling past all of it.
        DrawBulk(ar, state);

        // One decision on screen, whatever kind it is. Questions and inventory rows each had their own
        // carousel and both were drawn, one under the other, so the window was two card stacks deep and
        // the thing you were answering depended on how far you had scrolled. They are one list now:
        // questions first because a push can invalidate them, then the rows no gearset occupies. Both
        // kinds already draw the same comparison from the same method; walking them from one set of arrows
        // is the other half of that.
        var inventory = ReviewRules.InventoryToOffer(state);
        var decisions = state.Held.Count + inventory.Count;

        if (decisions > 0)
        {
            _card = Math.Clamp(_card, 0, decisions - 1);
            DrawPosition(ar, ref _card, decisions);

            if (_card < state.Held.Count)
            {
                DrawQuestion(ar, state, state.Held[_card]);
            }
            else
            {
                DrawInventoryCard(ar, inventory[_card - state.Held.Count]);
            }
        }

        DrawAside(ar, state);
    }

    /// <summary>
    /// What happened since the last look, each as a notice with its own mark: a wait, a stale state, a
    /// refusal, what settled itself, and what a website-first start is asking.
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="state">The reconciliation state as last read.</param>
    private void DrawNotices(ArFrame ar, ReviewState state)
    {
        var title = T(LocKeys.ReviewTitle);
        if (_review.BackoffRemaining is { } waiting)
        {
            ar.Callout(title, T(LocKeys.ReviewWaiting, (int)Math.Ceiling(waiting.TotalSeconds)), CalloutKind.Warning);
        }

        if (_staleNotice)
        {
            ar.Callout(title, T(LocKeys.ReviewStale), CalloutKind.Warning);
        }

        if (_refusal is { } refusal)
        {
            ar.Callout(title, Refusal(refusal), CalloutKind.Error);
        }

        if (_alsoSettled > 0)
        {
            ar.Callout(
                title,
                _alsoSettled == 1 ? T(LocKeys.ReviewAlsoSettledOne) : T(LocKeys.ReviewAlsoSettledMany, _alsoSettled),
                CalloutKind.Success);
        }

        // The first sync after a website-first start asks once per hand-made row, before the player has
        // done anything. Saying what is being asked is what keeps a wall of questions from reading as a
        // fault, and it is why the bulk door exists at all.
        if (state.Held.Count >= 3 && state.Held.TrueForAll(EveryCandidateIsHandMade))
        {
            ar.Callout(title, T(LocKeys.ReviewWebsiteFirst, state.Held.Count), CalloutKind.Info);
        }
    }

    /// <summary>
    /// Whether every answer offered for a question is a row somebody made on the website. True for the
    /// website-first morning and false as soon as one ordinary plugin row is in the mix.
    /// </summary>
    /// <param name="held">The question.</param>
    /// <returns><see langword="true"/> when all its candidates are hand-made.</returns>
    private static bool EveryCandidateIsHandMade(HeldGearset held) =>
        held.Candidates.Count > 0 && held.Candidates.TrueForAll(ReviewRules.IsAdoption);

    /// <summary>"Read again" and what is waiting, as markers on one line.</summary>
    /// <param name="ar">The frame scope.</param>
    private void DrawHeader(ArFrame ar)
    {
        if (ar.Button(T(LocKeys.ReviewRefresh), ButtonKind.Tonal, enabled: !Blocked))
        {
            _staleNotice = false;
            Refresh();
        }

        if (_review.Current is not { } state)
        {
            return;
        }

        var open = state.OpenOrphans.Count();
        var aside = state.Orphans.Count - open;

        // Only what there is: "0 questions" beside a row that waits for a decision read as if nothing did.
        // Each count is a marker with its own sign, so what waits (a clock) and what is only kept (a hollow
        // diamond) differ by shape as well as by colour.
        var any = false;
        if (state.Held.Count > 0)
        {
            HeaderBadge(ar, state.Held.Count == 1 ? T(LocKeys.ReviewQuestionsOne) : T(LocKeys.ReviewQuestionsMany, state.Held.Count), BadgeState.Wait);
            any = true;
        }

        if (open > 0)
        {
            HeaderBadge(ar, open == 1 ? T(LocKeys.ReviewOrphansOpenOne) : T(LocKeys.ReviewOrphansOpenMany, open), BadgeState.Wait);
            any = true;
        }

        if (aside > 0)
        {
            HeaderBadge(ar, T(LocKeys.ReviewOrphansAside, aside), BadgeState.Neutral);
            any = true;
        }

        if (!any)
        {
            HeaderBadge(ar, T(LocKeys.ReviewNothing), BadgeState.Ok);
        }
    }

    private static void HeaderBadge(ArFrame ar, string text, BadgeState state)
    {
        ImGui.SameLine();
        ar.Badge(text, state, compact: true);
    }

    /// <summary>
    /// One question, with the answer the server proposes already selected. The carousel walks them in the
    /// order they arrived, which the server sorted most likely first.
    /// </summary>
    private void DrawQuestion(ArFrame ar, ReviewState state, HeldGearset held)
    {
        var preselected = ReviewRules.Preselected(held);
        var name = Named(string.IsNullOrWhiteSpace(held.Name) ? "-" : held.Name!, held.SetUid);

        using var card = ar.Card();

        // What this is and what to do, in two sentences, before any button. The inventory card has had
        // them since the day it stopped being a wall of evidence; the question card kept the comparison,
        // the percentages and four icons and never got the part that says which of them is yours.
        ar.Paragraph(T(LocKeys.ReviewQuestionWhat, name), ar.Style.AccentText);

        // Worked out before the sentence that describes it, because the sentence has to describe the row
        // that is actually selected. It named the server's proposal unconditionally, so picking the other
        // candidate left the card saying "it might be Web DRG C" over a comparison with Web DRG A and two
        // buttons that would have written Web DRG A. Two lines on one card naming two different rows, with
        // the lower one winning on the press.
        var open = held.Candidates.FirstOrDefault(c => c.SetUid == _openCandidate)
            ?? preselected
            ?? held.Candidates.FirstOrDefault();

        var ownPick = open is not null && preselected is not null && !ReferenceEquals(open, preselected);

        ar.Paragraph(
            ownPick
                ? T(LocKeys.ReviewQuestionOwnPick, Named(NameOfCandidate(open), open?.SetUid), Named(NameOfCandidate(preselected), preselected?.SetUid))
                : QuestionAdvice(held, preselected),
            !ownPick && QuestionAdvisor.MayRecommend(held) ? ar.Style.Ok.Text : null);

        ar.Gap();

        // The two real answers, as words rather than as glyphs, because this is the decision somebody came
        // here to make. "That is the one" belongs to whichever row is picked below, so it stays down there
        // and only the answers that need no candidate at all are up here.
        //
        // Every answer that is about the question rather than about one candidate, in one row. "Take it
        // out of the plugin" is one of them: the contract calls it a valid answer to a question, and it
        // used to sit at the very bottom under the last candidate's grid, where it read as belonging to
        // that candidate. It never did.
        using (ImRaii.PushId($"q{held.SetUid}"))
        {
            if (ar.Button(T(LocKeys.ReviewItIsNew), ButtonKind.Tonal, enabled: !Blocked))
            {
                Decide(new ReviewDecision { SetUid = held.SetUid!, Action = ReviewAction.New });
            }

            ar.Tooltip(T(LocKeys.ReviewItIsNewMeans));

            ImGui.SameLine();
            if (ar.Button(T(LocKeys.ReviewTakeOut), ButtonKind.Tonal, enabled: !Blocked))
            {
                Gate(
                    new ReviewDecision { SetUid = held.SetUid!, Action = ReviewAction.Release },
                    [T(LocKeys.ReviewReleaseHeld)]);
            }

            ar.Tooltip(T(LocKeys.ReviewReleaseHeld));

            // No link to the website for the row behind the question. The rule this page states on the
            // inventory card applies here with more force than anywhere else: the set being asked about
            // came out of the game a moment ago and the player can open it in the gearset list. A second
            // website button, identical to the one under the comparison, only asked the reader to work out
            // which of two identical buttons went where.
        }

        // A rule under the answers that need no candidate, because everything below belongs to one stored
        // row and everything above does not. Without it the card was one flat column of controls.
        ar.Divider();

        // One candidate on screen, chosen from a box. The earlier shape drew every candidate under one
        // another, each with its own "that is the one" and "stop asking": four identical buttons on one
        // card, and no way to tell from the button which row it would answer for. A picker collapses that
        // to one comparison and one pair of buttons, and it can do so because a single decision goes to
        // POST /gear/review, where every candidate is a valid target rather than only the proposed one.
        if (open is null)
        {
            return;
        }

        if (held.Candidates.Count > 1)
        {
            DrawCandidatePicker(ar, held, ref open, preselected);
        }

        DrawCandidate(ar, state, held, open, ReferenceEquals(open, preselected));
    }

    /// <summary>
    /// The box that says which stored row is being weighed, where more than one is in the running.
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="held">The question.</param>
    /// <param name="open">The one on screen, replaced when the reader picks another.</param>
    /// <param name="preselected">What the server proposes, marked in the list so the pick has a default.</param>
    /// <remarks>
    /// This box exists on the card and cannot exist in the bulk accept, and the difference is the endpoint
    /// rather than the layout: <c>/gear/review/accept</c> takes only pairs the server itself proposed for
    /// this token, in one transaction, so an entry naming any other row would fail the whole batch.
    /// </remarks>
    private void DrawCandidatePicker(ArFrame ar, HeldGearset held, ref ReviewCandidate open, ReviewCandidate? preselected)
    {
        var labels = new string[held.Candidates.Count];
        var index = 0;
        for (var i = 0; i < held.Candidates.Count; i++)
        {
            var c = held.Candidates[i];
            var name = string.IsNullOrWhiteSpace(c.Name) ? "-" : c.Name;
            labels[i] = T(
                ReferenceEquals(c, preselected) ? LocKeys.ReviewPickOptionProposed : LocKeys.ReviewPickOption,
                name,
                c.Probability);

            if (ReferenceEquals(c, open))
            {
                index = i;
            }
        }

        // The label stands above the box, so it is read before the value, not after it.
        ImGui.PushItemWidth(ImGui.GetContentRegionAvail().X * 0.6f);
        if (ar.Combo($"{T(LocKeys.ReviewPickLabel)}##pickcand", ref index, labels))
        {
            open = held.Candidates[index];
            _openCandidate = open.SetUid;
        }

        ImGui.PopItemWidth();
        ar.Gap();
    }

    /// <summary>
    /// What to call a row the server listed as resembling this one: its name, and where it sits in game
    /// when it sits there.
    /// </summary>
    /// <param name="similar">The row.</param>
    /// <returns>The name, with the live position appended where one is known.</returns>
    /// <remarks>
    /// <para>
    /// Two things at once, and both came from one screenshot. The card listed "Barde" twice with the same
    /// score, because the player genuinely has two gearsets by that name; nothing on screen told them
    /// apart and it read like the same row drawn twice.
    /// </para>
    /// <para>
    /// And the position carries the argument the card is making. A parked row that is nearly identical to
    /// a set still sitting in the list is a row nobody needs, and saying "in game, #15" lets the reader see
    /// that rather than being told it. The plugin's live mapping is the first source for that number and
    /// the only one that is current; since 2026-09-12 the payload carries a state, a date and a position
    /// too, so where the live list cannot place a row the server's last record fills in, marked as what it
    /// is.
    /// </para>
    /// </remarks>
    private static string NameOfSimilar(SimilarSet similar) =>
        string.IsNullOrWhiteSpace(similar.Name) ? "-" : similar.Name!;

    /// <summary>The same, with whatever position can be had for it.</summary>
    /// <param name="similar">The row it resembles.</param>
    /// <returns>Text to drop into a sentence, quotes included.</returns>
    /// <remarks>
    /// The live number where the live list has one, because that is where the set is now. Otherwise the
    /// server's last record, which by the contract of this list belongs to a row that is in game: the only
    /// entry here without a position is a hand-made one, and there a number would be a claim about a list
    /// it was never in. The fallback is worth having for exactly the case this whole label exists for, two
    /// sets of one job with one name: that is where the live table withdraws both claims and answers
    /// nothing at all.
    /// </remarks>
    private string NamedSimilar(SimilarSet similar)
    {
        var name = NameOfSimilar(similar);
        var live = similar.SetUid is { Length: > 0 } uid ? _liveNumber(uid) : null;
        if (live is { } number)
        {
            return $"\"{name}\" (#{number})";
        }

        return similar.GearIndex is { } stored
            ? $"\"{name}\" ({T(LocKeys.ReviewSimilarLastAt, stored + 1)})"
            : $"\"{name}\"";
    }

    /// <summary>Where a row an orphan resembles came from, where that explains something.</summary>
    /// <param name="similar">The row it resembles.</param>
    /// <returns>The phrase, or nothing.</returns>
    /// <remarks>
    /// Only the hand-made case, and only because it explains a set with a link and no position. No date:
    /// every row in this list is one the player still has, so "last reported" about it is the date of the
    /// last push and says nothing about the pair. Drawn anyway it was worse than useless, since the
    /// orphan's own "last reported" is the second line of the card and the same sentence with the same
    /// date then appeared twice, three lines apart, about two different sets.
    /// </remarks>
    private string SimilarOrigin(SimilarSet similar) =>
        ReviewRules.OriginOf(similar) == OrphanOrigin.MadeOnSite ? T(LocKeys.ReviewMadeOnSite) : string.Empty;

    /// <summary>
    /// A gearset for a sentence: its name in quotes, and the number it carries in game when that is known.
    /// </summary>
    /// <param name="name">The name, already reduced to a dash where there is none.</param>
    /// <param name="setUid">Its identity, or <see langword="null"/>.</param>
    /// <returns>Text to drop into a sentence, quotes included.</returns>
    /// <remarks>
    /// <para>
    /// The name alone is not an identification, which is the whole subject of this feature: the game
    /// writes a new gearset's name from its job and never asks, so two sets of one job are called the same
    /// thing from the moment they exist. A card would then read "this is a copy of X" and, two lines
    /// below, "also resembles X", naming two different sets identically with nothing to tell them apart.
    /// </para>
    /// <para>
    /// The number was tried once before and taken back out, because the lookup behind it resolved the
    /// wrong one of two same-named sets: a label whose purpose is to separate them, wrong in exactly that
    /// case. It works now because the table it reads withdraws every claim it cannot be sure of, so a
    /// number is either right or absent. Absent is a real outcome here and not a failure: the set may be
    /// one the game no longer holds, which is why the row is on this card in the first place.
    /// </para>
    /// </remarks>
    private string Named(string name, string? setUid)
    {
        var number = setUid is { Length: > 0 } uid ? _liveNumber(uid) : null;
        return number is { } n ? $"\"{name}\" (#{n})" : $"\"{name}\"";
    }

    /// <summary>Team names for a sentence: each in quotes, so a name like "Test" reads as one.</summary>
    /// <param name="teams">The teams following the row.</param>
    /// <returns>The list, ready to drop into a sentence that already says whether it is one or several.</returns>
    private static string TeamList(IReadOnlyList<string> teams) =>
        string.Join(", ", teams.Select(t => $"\"{t}\""));

    /// <summary>A candidate name, or a dash, so a sentence never carries an empty pair of quotes.</summary>
    /// <param name="candidate">The candidate.</param>
    /// <returns>Its name.</returns>
    private static string NameOfCandidate(ReviewCandidate? candidate) =>
        candidate?.Name is { Length: > 0 } name && !string.IsNullOrWhiteSpace(name) ? name : "-";

    /// <summary>
    /// What the question is, in the sentence that names the way out of it. Only for the case where the
    /// selected candidate is the proposed one; a reader who picked another gets a sentence about that.
    /// </summary>
    /// <param name="held">The question.</param>
    /// <param name="preselected">What the server proposes, when it proposes a row.</param>
    /// <returns>The sentence.</returns>
    private string QuestionAdvice(HeldGearset held, ReviewCandidate? preselected)
    {
        var target = Named(preselected?.Name is { Length: > 0 } n ? n : "-", preselected?.SetUid);
        return QuestionAdvisor.VerdictOf(held) switch
        {
            QuestionVerdict.ConfidentLink => T(LocKeys.ReviewQuestionSure, target),
            QuestionVerdict.UncertainLink => T(LocKeys.ReviewQuestionUnsure, target),
            QuestionVerdict.ProposesNew => T(LocKeys.ReviewQuestionNew),
            _ => T(LocKeys.ReviewQuestionNone),
        };
    }

    /// <summary>
    /// One candidate: what it is, how well it matches, and what answering it away would leave behind.
    /// </summary>
    /// <remarks>
    /// The proposed one is marked, and it is marked by <c>proposed</c> rather than by the score. A higher
    /// score that is not proposed says so, with the reason, so the player is not left wondering why the
    /// better-looking one is not the suggestion.
    /// </remarks>
    private void DrawCandidate(ArFrame ar, ReviewState state, HeldGearset held, ReviewCandidate candidate, bool proposed)
    {
        using var id = ImRaii.PushId(candidate.SetUid ?? string.Empty);

        var name = Named(string.IsNullOrWhiteSpace(candidate.Name) ? "-" : candidate.Name!, candidate.SetUid);
        var key = candidate.SetUid ?? string.Empty;

        // The shared head. With a picker directly above it, the name and the score are already on screen
        // and the headline drops them; without one there is nothing else on the card carrying them.
        var pairs = DrawComparisonHead(
            ar,
            key,
            held.Items,
            candidate.Items,
            name,
            candidate.Probability,
            candidate.MatchedSlots,
            candidate.TotalSlots,
            candidate.Hidden
                ? $"{CandidateOrigin(candidate)}, {T(LocKeys.ReviewHiddenOnSite)}"
                : CandidateOrigin(candidate),

            // Same rule as the inventory card, which had it and this one did not: the website only where
            // the set cannot be looked at in game. A candidate the plugin governs is a gearset somewhere
            // in the player's list; a hand-made one exists nowhere else.
            string.Equals(candidate.Source, GearsetSource.Plugin, StringComparison.Ordinal)
                ? null
                : candidate.Url,
            T(LocKeys.ReviewShowInGame),
            nameInHeadline: held.Candidates.Count <= 1);

        ar.Gap();

        // Both of these belong to the candidate, so they sit under its comparison head rather than up with
        // the question: with only one candidate the question carries nothing for it, and drawing "stop
        // asking" in two places put one button doing one thing twice on the same card.
        //
        // The proposed one is the filled button, the strongest on the card; the server's suggestion is said
        // in words above as well, so the fill is a pointer and never the only sign.
        if (ar.Button(T(LocKeys.ReviewThisIsIt), proposed ? ButtonKind.Fill : ButtonKind.Tonal, enabled: !Blocked))
        {
            Gate(
                new ReviewDecision
                {
                    SetUid = held.SetUid!,
                    Action = ReviewAction.Link,
                    TargetUid = candidate.SetUid,
                },
                [CostOfLinking(candidate)]);
        }

        ar.Tooltip(CostOfLinking(candidate));

        // "Stop asking" names the candidate, not the newcomer, so it belongs under the comparison rather
        // than up with the question: it archives the row that is on screen right now.
        ImGui.SameLine();
        if (ar.Button(T(LocKeys.ReviewStopAsking), ButtonKind.Tonal, enabled: !Blocked))
        {
            Decide(new ReviewDecision { SetUid = candidate.SetUid!, Action = ReviewAction.Ignore });
        }

        ar.Tooltip(T(LocKeys.ReviewStopAskingMeans));

        // Said only when the jobs differ. The rungs require the job to agree anyway, so "same job" is true
        // on almost every candidate there will ever be, and a label that is nearly always there carries no
        // information and reads as a warning about nothing. The interesting case is the other one: a base
        // class offered for the job it becomes, where the row really is stored under a different code than
        // the set that just arrived.
        if (!candidate.SameJob && candidate.Job is { Length: > 0 } job)
        {
            ImGui.SameLine();
            ar.Badge(T(LocKeys.ReviewStoredAs, job), BadgeState.Neutral, compact: true);
        }

        // Named, not vague. The uid comes out of this same answer, so the name is already here.
        if (!proposed && candidate.BlockedBy is { Length: > 0 } blocker)
        {
            ar.Paragraph(T(LocKeys.ReviewBlockedBy, Named(NameOf(state, blocker), blocker)));
        }

        // Only where there is something to say. A line that appears every time teaches people to read past
        // it, including the times it matters.
        if (ReviewRules.IsAdoption(candidate))
        {
            ar.Paragraph(CostOfLinking(candidate), ar.Style.Wait.Text);
        }

        // Named on the row it is about, which the contract asks for outright: what a player is about to
        // answer away with "it is new" is worth a sentence, and here the sentence is reassurance rather
        // than warning, because answering that way leaves this row and everything on it exactly as it is.
        // The rewrite dropped both of these lines and the pin one only came back when a card carrying one
        // was in front of us.
        if (candidate.HasPin)
        {
            ar.Paragraph(T(LocKeys.ReviewKeepsPin, name));
        }

        if (candidate.HasTeamShare && candidate.TeamNames.Count > 0)
        {
            ar.Paragraph(
                T(
                    candidate.TeamNames.Count == 1 ? LocKeys.ReviewKeepsShareOne : LocKeys.ReviewKeepsShareMany,
                    TeamList(candidate.TeamNames),
                    name),
                ar.Style.Wait.Text);
        }

        ar.Gap();
        DrawComparison(ar, pairs, "##cmpcand", caption: null);
    }

    /// <summary>
    /// What answering "this is that one" costs on this particular target, in one sentence.
    /// </summary>
    /// <param name="candidate">The row the newcomer would be linked onto.</param>
    /// <returns>The sentence.</returns>
    /// <remarks>
    /// <para>
    /// The one-way door is not the change of governance, it is the overwrite: the target keeps its uid,
    /// its pinned target, its shares and its hidden flag, and gets name, job, items, food, ilvl and
    /// position from the set that just came out of the game. That is true of every target, so all three
    /// sentences name it and only the price changes.
    /// </para>
    /// <para>
    /// A released row is the case that reads most wrongly without this. Being handed to the website is
    /// reversible, so "that cannot be undone" is the wrong warning; what cannot be undone is that the
    /// frozen contents, the whole reason somebody released it, are replaced by the live ones.
    /// </para>
    /// </remarks>
    private string CostOfLinking(ReviewCandidate candidate)
    {
        var name = Named(string.IsNullOrWhiteSpace(candidate.Name) ? "-" : candidate.Name!, candidate.SetUid);
        return candidate.ReleasedAt is { Length: > 0 } ? T(LocKeys.ReviewLinkReleased, name)
            : ReviewRules.IsAdoption(candidate) ? T(LocKeys.ReviewLinkHandMade, name)
            : T(LocKeys.ReviewLinkParked, name);
    }

    /// <summary>
    /// The bulk door, written out: every pair it would apply, each one strikeable, and the same list again
    /// in the confirmation.
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="state">The reconciliation state as last read.</param>
    /// <remarks>
    /// <para>
    /// It used to be a button and a count. Agreeing to "all four proposals" meant paging through four
    /// carousel cards first and holding them in your head, and the strike-out that makes the door safe was
    /// scattered one per card, so the one screen that should have shown the whole mapping never existed.
    /// A player looking at it could not see what they were about to agree to, which is a bad property for
    /// the only control here that decides more than one thing at once.
    /// </para>
    /// <para>
    /// So the list is the control. One line per pair, the set out of the game on the left and the row it
    /// would become on the right, each with the box that takes it out. Striking is the only lever the
    /// contract allows: a pair may be left out or weakened to "this is new", never re-pointed, because
    /// anything else would be a second mapping beside the one the server checked.
    /// </para>
    /// </remarks>
    private void DrawBulk(ArFrame ar, ReviewState state)
    {
        if (state.Held.Count < 3)
        {
            return;
        }

        // Only the player's own strikes go in. What may never ride along is decided by MappingToAccept,
        // which is also what composes the request, so the list on screen and the list on the wire cannot
        // disagree. Everything the panel needs is read back out of the result rather than worked out a
        // second time: which lines are in, how many could ever be, which are only listed.
        var pairs = ReviewRules.MappingToAccept(state, _struckOut);
        var included = new HashSet<string>(pairs.Select(p => p.SetUid), StringComparer.Ordinal);

        // The denominator is the same rule with nothing struck, not a count of questions that look safe.
        // Those differ: a question with no proposal at all passes SafeForBulk and can never be a pair, so
        // the button read "(2/3)" with nothing struck out and no way to reach three.
        var applicable = new HashSet<string>(
            ReviewRules.MappingToAccept(state).Select(p => p.SetUid),
            StringComparer.Ordinal);

        var backed = state.Held.Where(h => h.SetUid is { Length: > 0 } uid && applicable.Contains(uid)).ToList();
        var unbacked = state.Held.Where(h => h.SetUid is not { Length: > 0 } uid || !applicable.Contains(uid)).ToList();

        // A card, because it is a panel and not a paragraph. Without a frame it was a stretch of text
        // between the toolbar and the first card, and nothing said where the shortcut ended and the
        // question in front of you began.
        using (ar.Card(T(LocKeys.ReviewBulkHeader)))
        {
            if (backed.Count > 0)
            {
                DrawBulkGroup(ar, backed, backed: true);
            }

            // Listed rather than hidden, and read-only. Where several stored rows fit, the pairing is a
            // choice, and this list is the one place on the page that cannot show a choice:
            // /gear/review/accept takes only the pairs the server proposed for this token, in a single
            // transaction, so the alternative could not be offered here even as an option. An opt-in button
            // was the earlier answer and it was wrong, because pressing it meant accepting a pick whose
            // alternative was off screen. These belong on the card, where the picker exists. Naming them
            // keeps the counts honest: without the list, a shortcut that applies two of three questions
            // never says where the third went.
            if (unbacked.Count > 0)
            {
                // The sentence names the reason where one reason covers the whole group, which is the case
                // that happens: several stored rows fit and the shortcut cannot show a choice. A row can also
                // land here for a duller reason, an older server sending no proposal at all, and then the
                // specific sentence would be a claim about a row it does not describe.
                var allContested = unbacked.TrueForAll(h => h.Candidates.Count > 1);

                ar.Gap();
                ar.Paragraph(T(allContested ? LocKeys.ReviewBulkUnbacked : LocKeys.ReviewBulkNotApplicable));
                DrawBulkGroup(ar, unbacked, backed: false);
            }

            ar.Gap();

            if (pairs.Count == 0)
            {
                ar.Paragraph(T(LocKeys.ReviewBulkNothingLeft));
            }
            else
            {
                var adoptions = ReviewRules.AdoptionCount(state, pairs);
                if (adoptions > 0)
                {
                    ar.Paragraph(
                        adoptions == 1
                            ? T(LocKeys.ReviewAcceptAdoptionsOne)
                            : T(LocKeys.ReviewAcceptAdoptionsMany, adoptions),
                        ar.Style.Wait.Text);
                }

                // How many of how many, not a bare count. "Accept all 1 proposals" was both ungrammatical and
                // a lie by omission: the one that had been struck out was still on screen above, and nothing
                // in the button said it was no longer part of what the press would do.
                if (ar.Button(T(LocKeys.ReviewAcceptAll, pairs.Count, backed.Count), ButtonKind.Tonal, enabled: !Blocked))
                {
                    // The confirmation repeats the list rather than a count. One press over eighteen
                    // pairings is exactly where "are you sure" has to say what it is sure about, and it
                    // walks the pairs that will be sent rather than re-deciding which those are.
                    var lines = new List<string>();
                    foreach (var held in state.Held)
                    {
                        if (held.SetUid is { Length: > 0 } uid && included.Contains(uid))
                        {
                            lines.Add($"{GameSide(held)}   {T(LocKeys.ReviewBulkBecomes)}   {ServerSide(held)}");
                        }
                    }

                    if (adoptions > 0)
                    {
                        lines.Add(T(LocKeys.ReviewAdoption));
                    }

                    _pending = new Pending(null, lines);
                }

                ar.Tooltip(T(LocKeys.ReviewBulkMeans));
            }
        }

        ar.Gap();
    }

    /// <summary>One group of the mapping, as a table so the two halves line up.</summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="group">The questions in this group.</param>
    /// <param name="backed">
    /// Whether these are the ones the shortcut can apply. A backed pairing is in until it is struck out;
    /// the rest are listed for the count and cannot be toggled in at all.
    /// </param>
    private void DrawBulkGroup(ArFrame ar, IReadOnlyList<HeldGearset> group, bool backed)
    {
        // The same columns in both groups, the first one reserved even where it stays empty. The two groups
        // are two tables, and the second has no boxes in it; sized to its content that column collapsed to
        // nothing there and every line in the lower half sat one box's width to the left of the upper half.
        // Reserving the room keeps the two readable as one list, which is what they are.
        TableColumn[] columns =
        [
            new(string.Empty, 0.12f) { Sortable = false },
            new(T(LocKeys.ReviewBulkFromGame), 1f) { Sortable = false },
            new(T(LocKeys.ReviewBulkOnServer), 1f) { Sortable = false },
            new(string.Empty, 0.6f) { Sortable = false },
        ];

        // Nothing sorts here: the order is the server's, most likely first.
        var sortColumn = -1;
        var ascending = true;
        using var table = ar.Table($"##bulk{backed}", columns, ref sortColumn, ref ascending);
        foreach (var held in group)
        {
            if (held.SetUid is not { Length: > 0 } uid)
            {
                continue;
            }

            // A line out of the mapping is greyed and its box empty, so in and out differ by the tick and
            // not only by the shade.
            var inMapping = backed && !_struckOut.Contains(uid);
            table.Row(selected: false, progress: null, dimmed: !inMapping);

            if (backed)
            {
                var on = inMapping;
                if (table.CellCheckbox(ref on))
                {
                    if (!_struckOut.Remove(uid))
                    {
                        _struckOut.Add(uid);
                    }
                }

                ar.Tooltip(T(inMapping ? LocKeys.ReviewStrikeOut : LocKeys.ReviewPutBack));
            }
            else
            {
                table.Cell(string.Empty);
            }

            table.Cell(GameSide(held));
            table.Cell(ServerSide(held));

            // Never let the line hide that there was a choice. One pairing on screen where three rows were
            // plausible reads as settled, and it is not: it is the server's assignment, which is a decision
            // and worth saying so.
            table.CellMuted(held.Candidates.Count > 1 ? T(LocKeys.ReviewBulkChoices, held.Candidates.Count) : string.Empty);
        }
    }

    /// <summary>The set as it stands in the game, with the number the player sees in the list.</summary>
    /// <param name="held">The question.</param>
    /// <returns>The line.</returns>
    /// <remarks>
    /// <b>The number is the position plus one.</b> The game numbers its gearset list from 1 and every
    /// interface the player compares this against does the same; the API counts from 0. Printing the raw
    /// index would name a neighbouring set, which on a list of forty is worse than printing no number.
    /// </remarks>
    private string GameSide(HeldGearset held) => T(
        LocKeys.ReviewBulkGameSet,
        held.GearIndex + 1,
        held.Job ?? "?",
        string.IsNullOrWhiteSpace(held.Name) ? "-" : held.Name!);

    /// <summary>What the pairing would write it onto, or that it becomes a row of its own.</summary>
    /// <param name="held">The question.</param>
    /// <returns>The line.</returns>
    private string ServerSide(HeldGearset held) =>
        ReviewRules.Preselected(held) is { } target
            ? T(LocKeys.ReviewBulkServerRow, Named(string.IsNullOrWhiteSpace(target.Name) ? "-" : target.Name!, target.SetUid))
            : T(LocKeys.ReviewBulkServerNew);

    /// <summary>
    /// The inventory half: rows no gearset in game occupies. One card at a time, because the work is a
    /// sequence of decisions and not a list to browse. Eight rows with three buttons each on one page is
    /// twenty four buttons and no order to work through them in, which is what the first version was.
    /// </summary>
    /// <remarks>
    /// Rows already put aside stay a folded list. There the task really is browsing: somebody looking for
    /// one row they set aside by mistake, not somebody working through a queue.
    /// </remarks>
    private void DrawInventoryCard(ArFrame ar, OrphanRow row)
    {
        // The card's title says which kind of card this is, since the arrows above it walk both kinds.
        // Without it a reader stepping from a question into the inventory has no way to tell that the
        // question changed shape rather than the set changing.
        using var card = ar.Card(T(LocKeys.ReviewInventory));

        // Judged before anything is drawn, because the bar of buttons has to mark the recommended one and
        // the bar comes first. Reading it inside the card would mark it one frame late.
        var advice = OrphanAdvisor.For(row, ComparisonFor(row));

        // Deciding is what somebody came here for, so the verbs sit above the evidence. Underneath the
        // card they were the last thing reached and the first thing needed.
        DrawVerbs(ar, row, advice.Recommended);
        DrawOrphanCard(ar, row, advice);
    }

    /// <summary>
    /// The rows already put aside, folded away under a line that says how many.
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="state">The reconciliation state as last read.</param>
    /// <remarks>
    /// Not part of the carousel, and deliberately. These are decided: a carousel is for what is waiting to
    /// be answered, and walking eight archived rows to reach the one question that matters would make the
    /// arrows worth less every time somebody puts something aside.
    /// </remarks>
    private void DrawAside(ArFrame ar, ReviewState state)
    {
        var aside = state.PutAsideOrphans.ToList();
        if (aside.Count == 0)
        {
            return;
        }

        ar.Gap();

        var asideLabel = aside.Count == 1
            ? T(LocKeys.ReviewAsideGroupOne)
            : T(LocKeys.ReviewAsideGroupMany, aside.Count);

        // The section remembers its fold under its title, and the title carries the count. Passing the
        // last known fold as the default keeps it open when the count moves under the reader, for example
        // after bringing one of these rows back.
        _showAside = ar.Section(asideLabel, defaultOpen: _showAside);
        if (!_showAside)
        {
            return;
        }

        foreach (var row in aside)
        {
            using (ar.Card())
            {
                DrawOrphanCard(ar, row, advice: null, compact: true);
            }

            ar.Gap();
        }
    }

    /// <summary>
    /// Position and movement for the carousel. Moving decides nothing, which is what makes it safe to look
    /// around before answering.
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="cursor">The current position, clamped by the caller.</param>
    /// <param name="count">How many there are.</param>
    /// <remarks>
    /// Back and forward with the page numbers between them, and "3 of 8" written out beside it. Not the
    /// library's carousel: that one draws its pages in a frame of fixed height, which a card with a
    /// comparison grid outgrows, and it turns from the last page back to the first, where this walk ends.
    /// </remarks>
    private void DrawPosition(ArFrame ar, ref int cursor, int count)
    {
        if (count <= 1)
        {
            return;
        }

        ar.Pagination("##cards", ref cursor, count);
        ImGui.SameLine();
        ar.Caption(T(LocKeys.ReviewPosition, cursor + 1, count));
        ar.Gap();
    }

    /// <summary>
    /// One row as a card: what it is, where it came from, what it holds, what hangs on it, and the
    /// decision with the consequence beside each verb rather than one sentence under all of them.
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="row">The row to decide about.</param>
    /// <param name="advice">What the row is and what to do, or nothing for the folded list.</param>
    /// <param name="compact">Leaves out the gear, for the folded list of rows already put aside.</param>
    private void DrawOrphanCard(ArFrame ar, OrphanRow row, OrphanAdvice? advice, bool compact = false)
    {
        using var id = ImRaii.PushId(row.SetUid ?? string.Empty);

        // A rule under the verbs, matching the one the question card draws under its own two answers: what
        // follows is the evidence, and what came before it is the decision. A folded row has its own card
        // and its verbs at the bottom, so there is nothing above it to separate.
        if (!compact)
        {
            ar.Divider();
        }

        // The header carries the identity, and the line under it says where the row came from. That used
        // to hide behind a "(?)" beside the name, on the argument that it is wanted once rather than on
        // every card. It is not an aside: a row somebody typed on the website and one a push reported in
        // spring want different answers, and the question card says so in words, so this one does too.
        var name = string.IsNullOrWhiteSpace(row.Name) ? "-" : row.Name;
        ar.Paragraph($"{row.Job}   {name}", ar.Style.Title);

        // This row is the one case where the website earns a button: no gearset in game occupies it, so
        // there is nowhere else to look at it.
        DrawSiteButton(ar, row.Url, "rowsite");

        ar.Caption(row.Hidden ? $"{OriginText(row)}, {T(LocKeys.ReviewHiddenOnSite)}" : OriginText(row));

        // Before the advice, not after the evidence. These two are what a delete would take with it, and
        // the advice ends with "otherwise delete": reading that first and learning four lines further down
        // that other people are following the row is the wrong order to be told things in. They used to
        // sit under the gear grid, where the argument for their position was that they must not hide
        // behind a hover. True, and not enough: in plain sight below the reason to act is still below it.
        if (row.HasPin)
        {
            ar.Badge(T(LocKeys.ReviewCardHasPin), BadgeState.Wait, compact: true);
        }

        if (row.HasTeamShare && row.TeamNames.Count > 0)
        {
            // The fact always, the consequence only where a delete could otherwise have been pressed. On a
            // row already out of the plugin there is nothing to take out and nothing to delete, and the
            // line was telling somebody to do both.
            var shared = T(
                row.TeamNames.Count == 1 ? LocKeys.ReviewCardHasShareOne : LocKeys.ReviewCardHasShareMany,
                TeamList(row.TeamNames));

            ar.Paragraph(
                row.IsFromPlugin ? $"{shared} {T(LocKeys.ReviewCardShareBlocksDelete)}" : shared,
                ar.Style.Wait.Text);
        }

        // What this row is and what to do about it, which is the only thing somebody opening this page
        // actually wants. Everything under it is the evidence.
        if (advice is not null)
        {
            DrawAdvice(ar, row, advice);
        }

        // The gear is what somebody recognises a set by months later, so it is on the card and not behind
        // a toggle. Where the server named a set this one resembles, the two are drawn against each other,
        // because the gear alone says what is in the row and the comparison says whether it is needed.
        if (!compact)
        {
            DrawSimilar(ar, row);
        }

        // The folded list of rows already put aside carries its own verbs, since there is no bar above it.
        if (compact)
        {
            ar.Gap();
            DrawVerbs(ar, row, recommended: null);
        }
    }

    /// <summary>
    /// What may be done to a row, as one bar of buttons that each say what they do, with what that costs
    /// on hover.
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="row">The row.</param>
    /// <param name="recommended">The verb the card names outright, marked here, or nothing.</param>
    /// <remarks>
    /// <para>
    /// The consequences used to stand under the buttons as four grey sentences: four sentences to read
    /// before the first click, on a card that was already asking a lot. On hover they are one gesture away
    /// and the bar is legible at a glance.
    /// </para>
    /// <para>
    /// A row the server sent without an identity gets none of them. Every verb needs a uid to name, so
    /// buttons here could only ever come back as a 422, which is the same mistake as offering a candidate
    /// the server would refuse: the person did nothing wrong and gets an error for it.
    /// </para>
    /// </remarks>
    private void DrawVerbs(ArFrame ar, OrphanRow row, string? recommended)
    {
        if (row.SetUid is not { Length: > 0 })
        {
            return;
        }

        using var id = ImRaii.PushId($"verbs{row.SetUid}");

        // Locked rather than hidden: a delete that vanished would leave the player looking for it, and one
        // left live would answer every press with a 403. The sentence under the bar says how to get it.
        var deleteLocked = false;
        var first = true;
        foreach (var verb in ReviewRules.OfferedVerbs(row))
        {
            if (!first)
            {
                ImGui.SameLine();
            }

            first = false;
            var locked = verb == ReviewAction.Delete && _keyScopes.IsKnownToLack(ScopeUtil.GearDelete);
            deleteLocked |= locked;
            var isRecommended = string.Equals(verb, recommended, StringComparison.Ordinal);

            // In words, like every other answer on this page. These were three bare glyphs at the top of
            // the card, the only actions on it, and one of them removes a row and the target pinned to it
            // for good. An unlabelled icon is a matter of taste anywhere else; over a delete it is a red
            // square somebody is invited to guess at. It read worse still once the two kinds of card
            // shared one carousel, because pressing the arrow took a reader straight from a row of
            // labelled buttons to a row of glyphs doing entirely different things.
            //
            // The delete is the danger button wherever it stands; the one the card names is the filled one.
            var kind = verb == ReviewAction.Delete ? ButtonKind.Danger
                : isRecommended ? ButtonKind.Fill
                : ButtonKind.Tonal;
            if (ar.Button(Label(verb), kind, enabled: !Blocked && !locked))
            {
                Gate(new ReviewDecision { SetUid = row.SetUid!, Action = verb }, WarningsFor(verb, row));
            }

            ar.Tooltip(MeansOf(verb, row));

            // The one the card is about to name, marked in words beside it so the sentence and the button
            // are visibly the same thing. Nothing is preselected and nothing is armed: it is a pointer, not
            // a default.
            if (isRecommended)
            {
                ImGui.SameLine();
                ar.Badge(T(LocKeys.AdvisorIsRecommended), BadgeState.Ok, compact: true);
            }
        }

        if (deleteLocked)
        {
            ar.Paragraph(T(LocKeys.ReviewDeleteLocked));
        }
    }

    /// <summary>
    /// Where a candidate came from, in one phrase, and never further than the data goes. A missing date
    /// used to print "never in game", which is a claim built out of an absence and was the opposite of the
    /// truth for every row a data migration brought in.
    /// </summary>
    /// <param name="candidate">The row being offered.</param>
    /// <returns>The phrase.</returns>
    private string CandidateOrigin(ReviewCandidate candidate) => ReviewRules.OriginOf(candidate) switch
    {
        OrphanOrigin.Released => T(LocKeys.ReviewReleasedOn, FormatWhen(candidate.ReleasedAt!)),
        OrphanOrigin.MadeOnSite => T(LocKeys.ReviewMadeOnSite),
        OrphanOrigin.LastReported => T(LocKeys.ReviewLastSeen, FormatWhen(candidate.LastSeenAt!)),
        _ => T(LocKeys.ReviewLastSeenUnknown),
    };

    /// <summary>The same phrase for a row in the inventory, which carries the same two dates.</summary>
    /// <param name="row">The row.</param>
    /// <returns>The phrase.</returns>
    private string OriginText(OrphanRow row) => ReviewRules.OriginOf(row) switch
    {
        OrphanOrigin.Released => T(LocKeys.ReviewReleasedOn, FormatWhen(row.ReleasedAt!)),
        OrphanOrigin.MadeOnSite => T(LocKeys.ReviewMadeOnSite),
        OrphanOrigin.LastReported => T(LocKeys.ReviewLastSeen, FormatWhen(row.LastSeenAt!)),
        _ => T(LocKeys.ReviewLastSeenUnknown),
    };

    /// <summary>The server's timestamp as a date in the reader's language; the raw value if it will not parse.</summary>
    private string FormatWhen(string iso) =>
        DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.None, out var when)
            ? when.ToLocalTime().ToString("d", _localizer.Language == Localizer.German ? new CultureInfo("de-DE") : CultureInfo.InvariantCulture)
            : iso;

    /// <summary>What a verb does to this row, in one phrase, on the button that does it.</summary>
    private string MeansOf(string verb, OrphanRow row) => verb switch
    {
        ReviewAction.Delete => row.IsFromPlugin && !row.IsPutAside
            ? T(LocKeys.ReviewDeleteComesBack)
            : T(LocKeys.ReviewDeleteMeans),
        ReviewAction.Release => T(LocKeys.ReviewReleaseOrphan),

        // On a released row this button is not the undo of an ignore, it is the undo of the release, and
        // saying "counts as open again" there was the sentence that made a one-way door look harmless.
        ReviewAction.Reopen when row.WasReleased => T(LocKeys.ReviewReopenUndoesRelease),
        ReviewAction.Reopen => T(LocKeys.ReviewReopenMeans),
        _ => T(LocKeys.ReviewIgnoreMeans),
    };

    /// <summary>
    /// The gear of a set as a strip of icons, in the order the game shows a character sheet, with the item
    /// name on hover. A slot the set does not fill is left out rather than drawn empty: this is a
    /// recognition aid, not an inventory of holes.
    /// </summary>
    private void DrawGearStrip(ArFrame ar, Dictionary<string, ItemDto> items)
    {
        if (items.Count == 0)
        {
            ar.Paragraph(T(LocKeys.ReviewNoItems));
            return;
        }

        var drawn = 0;
        foreach (var slot in EquipmentSlots.DisplayOrder)
        {
            if (!items.TryGetValue(slot, out var item) || item.Id <= 0)
            {
                continue;
            }

            if (drawn > 0)
            {
                ImGui.SameLine();
            }

            ar.GameTile(
                $"##strip{slot}",
                Icon(item.Id),
                new GameTileMarks { Tooltip = $"{T(SlotNames.LocKey(slot))}: {_itemName(item.Id)}" },
                IconSize);

            drawn++;
        }

        if (drawn == 0)
        {
            ar.Paragraph(T(LocKeys.ReviewNoItems));
        }
    }

    /// <summary>The game's icon for an item, or nothing where it has none, so the tile shows its placeholder.</summary>
    private uint? Icon(int itemId) => _itemIcon(itemId) is var icon && icon != 0 ? icon : null;

    /// <summary>
    /// Two sets as one grid: this row's gear, each tile with a marker of how that slot relates to the
    /// other set, and the other side named wherever the two disagree.
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="pairs">The comparison, already computed.</param>
    /// <param name="tableId">Something unique, so two comparisons on one card keep their own columns.</param>
    /// <param name="caption">
    /// What the tiles are and what they are held against, or <see langword="null"/> where the line above
    /// the grid already says it. On the inventory card it does, and repeating it there put the same fact
    /// on screen three times.
    /// </param>
    /// <remarks>
    /// <para>
    /// One grid and not two strips. A set that agrees everywhere drawn twice is the same picture twice,
    /// and the reader has to find the difference by scanning back and forth between two rows of small
    /// squares. Here the tiles that agree are quiet and the ones that do not carry a marker and the other
    /// item's name beside them, so the difference is read rather than searched for.
    /// </para>
    /// <para>
    /// The 1.x window bordered each tile in the colour of its state. The page says the state with a marker
    /// that has its own sign (a clock for other materia, a cross for another piece), every deviation is
    /// written out beside its tile, and hovering any tile names the state. That is not only for people who
    /// cannot separate the hues.
    /// </para>
    /// <para>
    /// A stock ImGui table: ArsenalUI's gear slots draw one set without a state per slot, and its compare
    /// view compares lines of text, so neither holds two sets slot by slot.
    /// </para>
    /// </remarks>
    private void DrawComparison(ArFrame ar, IReadOnlyList<SlotPair> pairs, string tableId, string? caption)
    {
        if (pairs.Count == 0)
        {
            ar.Paragraph(T(LocKeys.ReviewNoItems));
            return;
        }

        // Which half of the pair the tiles are, where the surrounding text does not already say it.
        if (caption is { Length: > 0 })
        {
            ar.Caption(caption);
        }

        var bySlot = new Dictionary<string, SlotPair>(StringComparer.Ordinal);
        foreach (var pair in pairs)
        {
            bySlot[pair.Slot] = pair;
        }

        using (var table = ImRaii.Table(tableId, 4, ImGuiTableFlags.PadOuterX))
        {
            if (table)
            {
                ImGui.TableSetupColumn("li", ImGuiTableColumnFlags.WidthFixed, ar.Px(TileSize));
                ImGui.TableSetupColumn("ld", ImGuiTableColumnFlags.WidthStretch);
                ImGui.TableSetupColumn("ri", ImGuiTableColumnFlags.WidthFixed, ar.Px(TileSize));
                ImGui.TableSetupColumn("rd", ImGuiTableColumnFlags.WidthStretch);

                foreach (var (left, right) in GridRows)
                {
                    ImGui.TableNextRow();
                    DrawSlotCells(ar, tableId, left, bySlot);
                    DrawSlotCells(ar, tableId, right, bySlot);
                }
            }
        }

        // Anything the server sends that this build has no place for. Never normally drawn, and better
        // than a slot that quietly is not in the comparison at all.
        foreach (var pair in pairs)
        {
            if (!EquipmentSlots.ValidKeys.Contains(pair.Slot))
            {
                ar.Paragraph($"{pair.Slot}: {WordFor(pair)}");
            }
        }

        // The counts belong to whoever placed the grid: the inventory card carries them in its headline,
        // the question card under the grid, because there the line above is already the server's numbers.
        if (caption is { Length: > 0 })
        {
            var (same, materia, different) = SetComparison.Counts(pairs);
            ar.Paragraph(T(LocKeys.ReviewSimilarCounts, same, materia, different));
        }
    }

    /// <summary>One slot as two cells: the tile, and the name with the other side beside it.</summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="tableId">The grid this belongs to, so ids stay unique.</param>
    /// <param name="slotKey">The slot.</param>
    /// <param name="bySlot">The comparison, keyed by slot.</param>
    private void DrawSlotCells(ArFrame ar, string tableId, string slotKey, Dictionary<string, SlotPair> bySlot)
    {
        var found = bySlot.TryGetValue(slotKey, out var pair);

        ImGui.TableNextColumn();
        DrawCompareTile(ar, tableId, slotKey, found ? pair : null);

        ImGui.TableNextColumn();
        if (found)
        {
            DrawCompareDetail(ar, pair!);
        }
    }

    /// <summary>
    /// The tile: this side's piece, with the slot's state on hover. A slot only the other side fills gets
    /// the empty placeholder, so the two halves of the grid stay in step.
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="tableId">The grid this belongs to.</param>
    /// <param name="slotKey">The slot.</param>
    /// <param name="pair">The comparison for it, or nothing when neither side fills it.</param>
    private void DrawCompareTile(ArFrame ar, string tableId, string slotKey, SlotPair? pair)
    {
        var id = $"##tile{tableId}_{slotKey}";
        if (pair is null)
        {
            // An empty slot and a slot the job does not have are two different things, and only one of
            // them is worth a placeholder. On everything but the off hand, neither side filling it is a
            // finding: the placeholder keeps the two halves of the grid in step and says "nothing here".
            // The off hand is the one slot a job may simply not own, so a placeholder there reads as missing
            // data on a Dragoon. It stays for a Paladin's shield and for a crafter's or gatherer's second
            // tool, because those sets do fill it and the pair is then not null at all. The cell is
            // occupied either way, so the layout does not move.
            if (OptionalSlots.Contains(slotKey))
            {
                ImGui.Dummy(new System.Numerics.Vector2(ar.Px(TileSize)));
            }
            else
            {
                ar.GameTile(id, null, NoMarks, TileSize);
            }

            return;
        }

        ar.GameTile(
            id,
            pair.Mine is { } mine ? Icon(mine.Id) : null,
            new GameTileMarks { Tooltip = SlotTooltip(pair) },
            TileSize);
    }

    /// <summary>
    /// The name beside a tile, and where the two sides disagree, a marker for how and what the other one
    /// has there instead.
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="pair">The slot.</param>
    /// <remarks>
    /// A slot that agrees is only its name, and one that does not carries a marker, so the eye goes to what
    /// differs rather than to a wall of ticks. The other side is named only where it is a difference:
    /// repeating an identical name under every tile is noise dressed as thoroughness.
    /// </remarks>
    private void DrawCompareDetail(ArFrame ar, SlotPair pair)
    {
        var mine = pair.Mine is { } item ? _itemName(item.Id) : T(LocKeys.ReviewCompareNothing);

        // The name stays in the quiet colour whatever the slot does. Four item names in red under a red
        // delete button read as "something is broken here", and nothing is: another piece is only another
        // piece. The state is carried by the marker and, where it matters, by the line underneath.
        ar.Paragraph(mine);

        if (pair.Agreement == SlotAgreement.Same)
        {
            return;
        }

        ar.Badge(WordFor(pair), StateOf(pair.Agreement), compact: true);

        // Other materia is the whole statement, and the marker already makes it; the line names the other
        // piece wherever there is another piece to name.
        if (pair.Agreement != SlotAgreement.MateriaDiffers)
        {
            var theirs = pair.Theirs is { } other ? _itemName(other.Id) : T(LocKeys.ReviewCompareNothing);
            ar.Paragraph(T(LocKeys.ReviewCompareOther, theirs), ar.Style.TextMuted);
        }
    }

    /// <summary>The marker of a slot state.</summary>
    /// <param name="agreement">The state.</param>
    /// <returns>Its marker.</returns>
    /// <remarks>
    /// Other materia is the state the numbers cannot express: the server counts a slot as matched when the
    /// item id agrees, so a pair that differs only in its melds reads 100 % and is still not the same set.
    /// </remarks>
    private static BadgeState StateOf(SlotAgreement agreement) => agreement switch
    {
        SlotAgreement.Same => BadgeState.Ok,
        SlotAgreement.MateriaDiffers => BadgeState.Wait,
        _ => BadgeState.Miss,
    };

    /// <summary>What one slot says on hover: which slot, both sides of it, and how the two relate.</summary>
    /// <param name="pair">The slot.</param>
    /// <returns>The tooltip text.</returns>
    private string SlotTooltip(SlotPair pair)
    {
        var slot = T(SlotNames.LocKey(pair.Slot));
        var mine = pair.Mine is { } a ? _itemName(a.Id) : T(LocKeys.ReviewCompareNothing);
        var theirs = pair.Theirs is { } b ? _itemName(b.Id) : T(LocKeys.ReviewCompareNothing);
        return $"{slot}\n{mine}\n{T(LocKeys.ReviewCompareOther, theirs)}\n{WordFor(pair)}";
    }

    /// <summary>The state of a slot in words, because a colour alone is a statement nobody can quote.</summary>
    /// <param name="pair">The slot.</param>
    /// <returns>The word for its state.</returns>
    private string WordFor(SlotPair pair) => pair.Agreement switch
    {
        SlotAgreement.Same => T(LocKeys.ReviewSlotSame),
        SlotAgreement.MateriaDiffers => T(LocKeys.ReviewSlotMateria),
        _ when pair.Theirs is null => T(LocKeys.ReviewSlotOnlyHere),
        _ when pair.Mine is null => T(LocKeys.ReviewSlotOnlyThere),
        _ => T(LocKeys.ReviewSlotOther),
    };

    /// <summary>
    /// What this row is and what to do about it, in two sentences, above the evidence for both.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A page that lays out a comparison and then falls silent has done the easy half. "73 %, eight of
    /// eleven slots, three different" is a measurement, and somebody who opens this for the first time
    /// cannot get from it to a decision without knowing everything this page knows. So the card says it:
    /// what the row is, and which of the buttons above answers it.
    /// </para>
    /// <para>
    /// The judgement is the plugin's own. The server proposes an attribution for a question and says
    /// nothing about a row in the inventory, deliberately; what it supplies instead is the resemblance,
    /// whose stated purpose is exactly this decision. <see cref="OrphanAdvisor"/> names a verb only where
    /// naming one cannot be wrong, and otherwise gives the question that decides it, which is the honest
    /// shape of "it depends".
    /// </para>
    /// </remarks>
    /// <param name="ar">The frame scope.</param>
    /// <param name="row">The row, for the one case where the closing sentence cannot be followed.</param>
    /// <param name="advice">The judgement, made before the buttons were drawn so they can mark it.</param>
    private void DrawAdvice(ArFrame ar, OrphanRow row, OrphanAdvice advice)
    {
        // Named through the same route as the comparison below it, because it is the same set. Named()
        // knows only the live list; where that list has withdrawn its claim, the comparison falls back to
        // the position the server recorded and this did not, so one card called it "Weber" twice and
        // "Weber" (last at #9) once. Three names for one set, and the reader has to work out that they are
        // one. Only where the advice really points at a row in this list, which is where it comes from.
        var pointedAt = row.Similar.FirstOrDefault(
            s => s.SetUid is { Length: > 0 } uid && string.Equals(uid, advice.OtherUid, StringComparison.Ordinal));

        var other = pointedAt is not null
            ? NamedSimilar(pointedAt)
            : Named(string.IsNullOrWhiteSpace(advice.OtherName) ? "-" : advice.OtherName!, advice.OtherUid);

        var (what, todo) = advice.Verdict switch
        {
            OrphanVerdict.Released => (T(LocKeys.ReviewAdviceReleased), T(LocKeys.ReviewAdviceReleasedDo)),
            OrphanVerdict.HandMade => (T(LocKeys.ReviewAdviceHandMade), T(LocKeys.ReviewAdviceHandMadeDo)),
            OrphanVerdict.Unique => (T(LocKeys.ReviewAdviceUnique), T(LocKeys.ReviewAdviceUniqueDo)),
            OrphanVerdict.Copy => (T(LocKeys.ReviewAdviceCopy, other), T(LocKeys.ReviewAdviceCopyDo, other)),
            OrphanVerdict.SameGearOtherMateria =>
                (T(LocKeys.ReviewAdviceMateria, other), T(LocKeys.ReviewAdviceMateriaDo, other)),
            _ => (
                advice.DifferentSlots == 1
                    ? T(LocKeys.ReviewAdviceSimilarOne, other)
                    : T(LocKeys.ReviewAdviceSimilar, other, advice.DifferentSlots),
                T(LocKeys.ReviewAdviceSimilarDo)),
        };

        ar.Paragraph(what, ar.Style.AccentText);

        // Every one of those closing sentences names deleting, and on a row a team follows there is no
        // delete to name: the button is gone and the line above says why. Advice that recommends a verb
        // the card does not offer is the page contradicting itself two lines apart. What replaces it is
        // the thing the reader would ask next, which is how to delete it for real.
        ar.Paragraph(
            row.HasTeamShare ? T(LocKeys.ReviewAdviceUnshareFirst) : todo,
            advice.Recommended is null ? null : ar.Style.Ok.Text);
    }

    /// <summary>
    /// The row against the set it most resembles, or nothing when it resembles none. Computed in one place
    /// because the advice and the grid must be looking at the same pair.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <returns>The comparison, empty when there is nothing to compare it to.</returns>
    private static IReadOnlyList<SlotPair> ComparisonFor(OrphanRow row) =>
        row.Similar.Count > 0 ? SetComparison.Compare(row.Items, row.Similar[0].Items) : [];

    /// <summary>
    /// What a row that the game no longer reports looks like, held against the sets that are still there.
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="row">The row being decided about.</param>
    /// <remarks>
    /// This is the part that answers the question somebody actually has in front of a row from months
    /// ago. It is not "what was this set", which nobody remembers, but "do I still need it", and a row
    /// that shares every piece and every meld with one that is still there has answered it.
    /// </remarks>
    private void DrawSimilar(ArFrame ar, OrphanRow row)
    {
        if (row.Similar.Count == 0)
        {
            // Not silence: nothing resembling it is a reason to keep a row, and saying so is cheap.
            DrawGearStrip(ar, row.Items);
            ar.Paragraph(T(LocKeys.ReviewSimilarNone));
            return;
        }

        var best = row.Similar[0];
        var name = NamedSimilar(best);
        var key = row.SetUid ?? string.Empty;

        // What this block is, before it is drawn. The question card puts the same shape over a candidate,
        // where it is an offer to be answered; here nothing acts on the rows listed and the comparison is
        // evidence for one decision, keep or delete. Sharing the drawing was right and left the two
        // reading alike, so the difference has to be said in words.
        ar.Gap();
        ar.Caption(T(LocKeys.ReviewSimilarPurpose));

        // The same head the question card draws, from the same method. One line where there used to be
        // four: the verdict above, this headline, a caption naming the sides and a row of counts under the
        // grid were four accountings of one pair, and two of them looked as if they disagreed, because the
        // server counts the piece and this side counts the melds. The slot count stays on the hover, with
        // the sentence that explains the difference.
        //
        // The website only where the set cannot be looked at in game. A row the plugin governs is a
        // gearset the player has in front of them; sending them to a browser for it is a detour dressed
        // as a feature. A hand-made row was never in game, and then the site is the only place it exists.
        // Folded away by default, and only here. The question about this card is keep or delete, and it is
        // answered by the verdict two lines up and by the counts one line up; twelve tiles are the working
        // out, for the reader who wants to check it. On a row nothing resembles the gear stays out in the
        // open, because there it is the only thing anybody would recognise the row by months later.
        var showGear = _showGear.Contains(key);

        var pairs = DrawComparisonHead(
            ar,
            key,
            row.Items,
            best.Items,
            name,
            best.Probability,
            best.MatchedSlots,
            best.TotalSlots,
            origin: SimilarOrigin(best),
            url: string.Equals(best.Source, GearsetSource.Plugin, StringComparison.Ordinal) ? null : best.Url,
            backTooltip: T(LocKeys.ReviewShowThisRow),
            allowSwap: showGear);

        ImGui.SameLine();
        if (ar.Button(T(showGear ? LocKeys.ReviewHideGear : LocKeys.ReviewShowGear), ButtonKind.Tonal))
        {
            if (!_showGear.Remove(key))
            {
                _showGear.Add(key);
            }
        }

        ar.Tooltip(T(LocKeys.ReviewShowGearMeans));

        if (showGear)
        {
            ar.Gap();
            DrawComparison(ar, pairs, "##cmpsimilar", caption: null);
        }

        // The verdict about this pair is not repeated here. It is the first thing on the card, above the
        // grid that justifies it, and saying it twice would make the card longer without making it clearer.

        // The weaker ones get a line and not a second comparison. Three drawings of the same shape is
        // where a card stops being read.
        for (var i = 1; i < row.Similar.Count; i++)
        {
            var other = row.Similar[i];
            ar.Paragraph(T(LocKeys.ReviewSimilarMore, NamedSimilar(other), other.Probability));
        }
    }

    /// <summary>
    /// The head of a comparison between two sets, wherever two sets are held against each other.
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="key">What the swap state is remembered under.</param>
    /// <param name="mine">The set the tiles show while the comparison is the right way round.</param>
    /// <param name="theirs">The set it is held against.</param>
    /// <param name="otherName">What to call the other set.</param>
    /// <param name="probability">The server's score for the pair.</param>
    /// <param name="matchedSlots">The server's own numerator, for the hover.</param>
    /// <param name="totalSlots">The server's own denominator, for the hover.</param>
    /// <param name="origin">Where the other row came from, or empty where the card says it elsewhere.</param>
    /// <param name="url">The other row on the website, or nothing where the button does not belong.</param>
    /// <param name="backTooltip">What turning the comparison back means, which differs by card.</param>
    /// <param name="allowSwap">Whether the control that turns the comparison round belongs on screen.</param>
    /// <param name="nameInHeadline">
    /// Whether the headline names the other set. False where a picker directly above already does, which
    /// would otherwise put the same name twice on one card.
    /// </param>
    /// <returns>The comparison, so the caller can draw the grid where it wants it.</returns>
    /// <remarks>
    /// One method because it is one thing. The question card and the inventory card each grew their own
    /// version of this, and they drifted: an origin written out on one and folded behind a "(?)" on the
    /// other, a swap button sitting inside the sentence on one after it had been moved out on the other.
    /// Two pieces of code doing the same job will always end up looking like two different features.
    /// </remarks>
    private IReadOnlyList<SlotPair> DrawComparisonHead(
        ArFrame ar,
        string key,
        IReadOnlyDictionary<string, ItemDto>? mine,
        IReadOnlyDictionary<string, ItemDto>? theirs,
        string otherName,
        int probability,
        int matchedSlots,
        int totalSlots,
        string origin,
        string? url,
        string backTooltip,
        bool nameInHeadline = true,
        bool allowSwap = true)
    {
        var showOther = _showOther.Contains(key);
        var pairs = showOther
            ? SetComparison.Compare(theirs, mine)
            : SetComparison.Compare(mine, theirs);

        var (same, materia, different) = SetComparison.Counts(pairs);

        // Written in the quiet colour whatever the server proposed. It used to go green on the proposed
        // candidate, which put a reassuring colour over a line reading "9 different" and made the colour
        // argue with its own text. That a row is the suggestion is said in words.
        ar.Paragraph(
            nameInHeadline
                ? T(
                    showOther ? LocKeys.ReviewSimilarToFlipped : LocKeys.ReviewSimilarTo,
                    otherName,
                    probability,
                    same,
                    materia,
                    different)
                : T(showOther ? LocKeys.ReviewCountsFlipped : LocKeys.ReviewCounts, same, materia, different));

        ar.Tooltip(T(LocKeys.ReviewSimilarServerCount, matchedSlots, totalSlots, probability));

        // On a line of its own, and in words. This is evidence and not an aside: a row a push reported an
        // hour ago and one somebody typed on the website by hand are not equally likely to be the set that
        // just arrived, and on a hand-made row it is the whole explanation for a score in the teens.
        // Behind a bare "(?)" it was information nobody would find, and the marker read like a string that
        // had failed to load.
        if (origin.Length > 0)
        {
            ar.Caption(origin);
        }

        // And the two controls that look rather than decide, on a line of their own. They used to sit
        // inside the headline, where pressing the swap rewrote the sentence they were standing in and
        // shifted everything after them out from under the cursor. The label says what the button does
        // rather than what it will show, so it keeps its width and nothing moves at all.
        if (url is { Length: > 0 })
        {
            using (ImRaii.PushId($"headsite{key}"))
            {
                if (ar.Button(T(LocKeys.ReviewOpenOnSite), ButtonKind.Text))
                {
                    _openLink(url);
                }
            }

            ImGui.SameLine();
        }

        // Not offered while the gear is folded away: it turns the tiles round, and with no tiles on screen
        // it is a button that does nothing a reader can see.
        if (allowSwap)
        {
            if (ar.Button(T(LocKeys.ReviewSwapSides), ButtonKind.Tonal))
            {
                if (!_showOther.Remove(key))
                {
                    _showOther.Add(key);
                }
            }

            ar.Tooltip(showOther ? backTooltip : T(LocKeys.ReviewShowOther, otherName));
        }

        return pairs;
    }

    private string Label(string verb) => verb switch
    {
        ReviewAction.Reopen => T(LocKeys.ReviewReopen),
        ReviewAction.Delete => T(LocKeys.ReviewDelete),
        ReviewAction.Release => T(LocKeys.ReviewTakeOut),
        _ => T(LocKeys.ReviewIgnore),
    };

    /// <summary>The way to the row on the website, as a quiet button beside whatever names the row.</summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="url">The address, or nothing when the server sent none.</param>
    /// <param name="id">Something unique, since a card can name more than one set.</param>
    /// <remarks>
    /// Beside the name it belongs to, and never twice on one card. Two buttons reading "open on the
    /// website" under one another is a card asking which set the reader meant, which is a question the
    /// card is supposed to be answering.
    /// </remarks>
    private void DrawSiteButton(ArFrame ar, string? url, string id)
    {
        if (url is not { Length: > 0 })
        {
            return;
        }

        ImGui.SameLine();
        using (ImRaii.PushId(id))
        {
            if (ar.Button(T(LocKeys.ReviewOpenOnSite), ButtonKind.Text))
            {
                _openLink(url);
            }
        }
    }

    /// <summary>
    /// The name of the set a candidate went to instead, so the honest sentence can be concrete.
    /// </summary>
    /// <param name="state">The answer both rows came out of.</param>
    /// <param name="uid">The row named by <c>blocked_by</c>.</param>
    /// <returns>Its name, or the uid shortened when the name is not in this answer.</returns>
    /// <remarks>
    /// The contract points out that this uid comes out of the same answer, so the name is already here and
    /// no second call is needed. Looking in both lists because the winner can be either a held newcomer or
    /// another candidate.
    /// </remarks>
    private static string NameOf(ReviewState state, string uid)
    {
        foreach (var held in state.Held)
        {
            if (string.Equals(held.SetUid, uid, StringComparison.Ordinal) && held.Name is { Length: > 0 })
            {
                return held.Name;
            }

            foreach (var candidate in held.Candidates)
            {
                if (string.Equals(candidate.SetUid, uid, StringComparison.Ordinal) && candidate.Name is { Length: > 0 })
                {
                    return candidate.Name;
                }
            }
        }

        foreach (var orphan in state.Orphans)
        {
            if (string.Equals(orphan.SetUid, uid, StringComparison.Ordinal) && orphan.Name is { Length: > 0 })
            {
                return orphan.Name;
            }
        }

        return uid.Length > 8 ? uid[..8] : uid;
    }

    /// <summary>
    /// A decision waiting for a second click, with the sentences that say what it will do.
    /// </summary>
    /// <param name="Decision">What will be sent if it is confirmed, or null for the whole mapping.</param>
    /// <param name="Lines">What the player is told first, most consequential last.</param>
    private sealed record Pending(ReviewDecision? Decision, IReadOnlyList<string> Lines)
    {
        /// <summary>The lines as one text, joined once rather than on every frame.</summary>
        public string Text { get; } = string.Join('\n', Lines);
    }

    /// <summary>
    /// Sends a decision, or holds it for a second click when there is no way back through this endpoint.
    /// </summary>
    /// <param name="decision">The decision.</param>
    /// <param name="warnings">
    /// What to say before it happens. Empty means nothing has to be said, and the decision goes straight
    /// out: asking twice about a reversible thing is how people learn to click through the question that
    /// matters.
    /// </param>
    private void Gate(ReviewDecision decision, IReadOnlyList<string>? warnings = null)
    {
        if (warnings is { Count: > 0 })
        {
            _pending = new Pending(decision, warnings);
            return;
        }

        Decide(decision);
    }

    /// <summary>Draws the second click, if one is waiting.</summary>
    /// <param name="ar">The frame scope.</param>
    /// <returns><see langword="true"/> while it is waiting, so the rest of the page stays out of reach.</returns>
    /// <remarks>
    /// In the page rather than in a modal dialog, because its two buttons have to grey out while a call is
    /// in flight or a rate limit is being waited out, as every other answer here does; a dialog's confirm
    /// stays live and would swallow the press.
    /// </remarks>
    private bool DrawPending(ArFrame ar)
    {
        if (_pending is not { } pending)
        {
            return false;
        }

        // Everything behind this is already unreachable, but nothing said so: the question sat in the text
        // flow under the toolbar and read like another line of the page. A callout with its mark says "a
        // decision follows" before anybody has read a word of it.
        //
        // Two headings, because only two of the three verbs earn the strong one. Saying "cannot be undone"
        // over a release, which now has an undo button, would teach people that the sentence is decoration,
        // and it must not be that on the two where it is true. The strong one is also the error callout,
        // with its exclamation mark, so the difference is a shape and not only a colour.
        //
        // A bulk accept gets the checking heading, not the strong one. It used to take the strong one by
        // construction, because the test was "no single decision here", and that was the wrong question. A
        // bulk carries attribution and nothing else, guarded in the rule that composes it: no row is
        // removed, every target keeps its identity, its pin and its shares, and what it overwrites can be
        // rebuilt on the website. Saying "this cannot be undone" over that is a warning spending credit it
        // has not earned, and the sentence has to keep its credit for the one verb where it is true.
        var irreversible = pending.Decision is not null && ReviewRules.IsIrreversible(pending.Decision.Action);
        ar.Callout(
            T(irreversible ? LocKeys.ReviewConfirmTitle : LocKeys.ReviewConfirmCheck),
            pending.Text,
            irreversible ? CalloutKind.Error : CalloutKind.Warning);

        ar.Gap();

        // The safe answer first, and the one that cannot be taken back as the danger button. Two identical
        // buttons for "for ever" and "never mind" is not a question.
        if (ar.Button(T(LocKeys.ReviewConfirmNo), ButtonKind.Tonal, enabled: !Blocked))
        {
            _pending = null;
        }

        ImGui.SameLine();
        if (ar.Button(T(LocKeys.ReviewConfirmYes), ButtonKind.Danger, enabled: !Blocked))
        {
            var decision = pending.Decision;
            _pending = null;
            if (decision is null)
            {
                AcceptMapping();
            }
            else
            {
                Decide(decision);
            }
        }

        return true;
    }

    /// <summary>
    /// What has to be said before a verb is applied to an inventory row, in the order it matters.
    /// </summary>
    /// <param name="verb">The verb about to be applied.</param>
    /// <param name="row">The row.</param>
    /// <returns>The sentences, empty when there is nothing to say.</returns>
    private IReadOnlyList<string> WarningsFor(string verb, OrphanRow row)
    {
        var name = Named(string.IsNullOrWhiteSpace(row.Name) ? "-" : row.Name!, row.SetUid);
        var teams = TeamList(row.TeamNames);

        // The rule lives in the core and this only dresses it. Which sentence belongs to which case was
        // exactly what went wrong here once, so the decision is somewhere it can be tested.
        var lines = ReviewRules.ConsequencesOf(verb, row).Select(c => c switch
        {
            ReviewConsequence.DeleteBecomesRelease => T(LocKeys.ReviewDeleteBecomesRelease, name),
            ReviewConsequence.TeamKeepsSeeingIt => T(
                row.TeamNames.Count == 1 ? LocKeys.ReviewKeepsShareOne : LocKeys.ReviewKeepsShareMany,
                teams,
                name),
            ReviewConsequence.KeepsItsPin => T(LocKeys.ReviewKeepsPin, name),
            ReviewConsequence.LosesItsPin => T(LocKeys.ReviewLosesPin, name),
            ReviewConsequence.RowIsRemoved => T(LocKeys.ReviewRowIsRemoved),
            ReviewConsequence.LeavesPluginGovernance => T(LocKeys.ReviewLeavesGovernance),
            _ => T(LocKeys.ReviewDeleteComesBack),
        }).ToList();

        if (lines.Count == 0)
        {
            lines.Add(Label(verb));
        }

        return lines;
    }

    private string Refusal(ReviewRefusal refusal) => T(refusal switch
    {
        ReviewRefusal.NeedsDeleteRight => LocKeys.ReviewRefusedDelete,
        ReviewRefusal.NeedsReconnect => LocKeys.ReviewRefusedReconnect,
        ReviewRefusal.NeedsTeamRight => LocKeys.ReviewRefusedTeamRight,
        ReviewRefusal.KeyRejected => LocKeys.Error401,
        ReviewRefusal.Refused => LocKeys.ReviewRefused,
        _ => LocKeys.ReviewTryLater,
    });

    private void Decide(ReviewDecision decision) => Run(async () =>
    {
        var outcome = await _review.DecideAsync(decision, CancellationToken.None).ConfigureAwait(false);
        AfterCall(outcome);
    });

    private void AcceptMapping()
    {
        // Copied on the drawing thread before the task starts: handing the live set to a background read
        // while clicks can still change it is the same race from the other side.
        var struckOut = new HashSet<string>(_struckOut, StringComparer.Ordinal);
        Run(async () =>
        {
            var outcome = await _review.AcceptMappingAsync(struckOut, CancellationToken.None).ConfigureAwait(false);
            AfterCall(outcome);
        });
    }

    private void AfterCall(ReviewOutcome outcome)
    {
        _staleNotice = outcome == ReviewOutcome.Stale;

        // A refused click used to end here in silence, and the button looked dead. A rate limit and a
        // missing route already have their own lines, so only a plain failure gets a sentence.
        _refusal = outcome == ReviewOutcome.Failed ? ReviewRules.RefusalOf(_review.LastError) : null;

        // A refusal that names the missing scope is as good as the list: from now on the button is drawn
        // locked, even on a server that could not be asked.
        if (outcome == ReviewOutcome.Failed && _review.LastError?.MissingScope is { Length: > 0 } missing)
        {
            _keyScopes.NoteRefused(missing);
        }

        // What the click settled beyond the row it named. Read from the answer rather than diffed, because
        // a held row can also leave the list because its set vanished from the game, and a diff cannot tell
        // the two apart: it would report a question settling itself over a set just deleted.
        _alsoSettled = _review.Current switch
        {
            ReviewDecisionResponse decided => decided.AlsoResolved.Count,
            ReviewAcceptResponse accepted => accepted.AlsoResolved.Count,
            _ => 0,
        };

        if (outcome != ReviewOutcome.Ok)
        {
            return;
        }

        // The question that was on screen may be gone, and the ones after it have shifted up. Walking back
        // to the first is the honest thing: the list was re-sorted most likely first, so it is not the same
        // carousel any more.
        // Not touched here: this runs on a task, and both sets belong to the drawing thread. Draw picks the
        // flag up on its next pass.
        _resetAfterDecision = true;
        _afterDecision();
    }
}
