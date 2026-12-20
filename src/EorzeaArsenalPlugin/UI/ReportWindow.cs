using System.Numerics;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;
using EorzeaArsenal.Plugin.Configuration;

namespace EorzeaArsenal.Plugin.UI;

/// <summary>
/// "Report a problem" — a subject, a message, a send button.
/// </summary>
/// <remarks>
/// The point is that a report is written where the problem happened. By the time a player has left
/// the instance and found the website, the detail that mattered is gone. Deliberately small: who is
/// reporting and how to answer them comes from the API key, so there is no name field, no e-mail
/// field and no topic picker to get wrong.
/// <para>
/// Two rules from the server side are kept here. <b>Nothing is sent automatically</b> — never from an
/// exception handler, never collected in the background; a report exists because a person wrote it,
/// and an inbox shared with real players' mail must not fill with machine noise. And <b>a failure is
/// shown</b>: nothing is stored on the way, so a silent "thank you" would be a lie. The text stays in
/// the window so it can simply be sent again.
/// </para>
/// </remarks>
public sealed class ReportWindow : ArsenalWindow
{
    private readonly ConfigStore _store;
    private readonly Localizer _localizer;
    private readonly IApiClient _api;
    private readonly ILog _log;
    private readonly Func<string?, ContactClient> _describeClient;

    private string _subject = string.Empty;
    private string _message = string.Empty;
    private string? _status;
    private bool _failed;
    private bool _sending;

    // A report opens because something broke, so that is the preselection.
    private string _kind = ContactKinds.Bug;

    // Which topics actually have a channel behind them, and how to reach a human instead. Asked once
    // per opening; until it answers (or if it never does) all four are offered — better to let a
    // switched-off topic fail loudly than to silently offer nothing.
    private IReadOnlyList<string> _kinds = ContactKinds.All;
    private ContactInfo? _info;
    private bool _infoRequested;

    /// <summary>Creates the report window.</summary>
    /// <param name="ui">The interface library's host.</param>
    /// <param name="store">Token store — the key is what identifies the reporter.</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="api">HTTP client.</param>
    /// <param name="log">Diagnostics sink.</param>
    /// <param name="describeClient">Builds the situation block (character, versions, where).</param>
    public ReportWindow(ArsenalUi ui, ConfigStore store, Localizer localizer, IApiClient api, ILog log, Func<string?, ContactClient> describeClient)
        : base(ui, "Eorzea Arsenal", "report")
    {
        ShowWindowMenu = false;
        _store = store;
        _localizer = localizer;
        _api = api;
        _log = log;
        _describeClient = describeClient;

        // A window of its own in the theme (2.0): a report is started from any page and from the title bar,
        // and the form should stay open beside the page it is about. Its height follows the form, so no scrollbar
        // is needed (2.0 review, ArsenalUI 1.3).
        FitToContent = new ContentFit { Width = 620f, MinHeight = 360f, MaxScreenShare = 0.85f };
    }

    private string T(string key) => _localizer.Get(key);

    /// <summary>Opens the window for a fresh report, noting where the player was.</summary>
    /// <param name="where">The part of the plugin they came from, for the report's context.</param>
    public void Open(string? where = null)
    {
        _where = where;
        _status = null;
        _failed = false;
        IsOpen = true;
        LoadContactInfo();
    }

    private string? _where;

    /// <summary>
    /// Opens the window for a page that failed to draw (ArsenalUI's error page): a bug report with the subject and the
    /// technical details filled in (paths cut to file names, see <see cref="ErrorReportText"/>), empty lines above them
    /// for what the player did. Nothing is sent until they send it.
    /// </summary>
    /// <param name="where">The page that failed.</param>
    /// <param name="error">What it threw.</param>
    public void OpenForError(string where, Exception error)
    {
        ArgumentNullException.ThrowIfNull(error);
        Open(where);
        _kind = ContactKinds.Bug;
        if (_subject.Length == 0)
        {
            _subject = T(LocKeys.ReportPageFailedSubject);
        }

        if (_message.Length == 0)
        {
            // The full technical details (paths cut to file names), and room under them for what the player did.
            _message = $"\n\n{ErrorReportText.For(error)}";
        }
    }

    /// <summary>
    /// Asks once what the inbox currently accepts. A topic that has been switched off would otherwise
    /// still be offered, and the player's report would fail with a 503 through no fault of theirs.
    /// </summary>
    private void LoadContactInfo()
    {
        if (_infoRequested)
        {
            return;
        }

        _infoRequested = true;
        _ = Task.Run(async () =>
        {
            try
            {
                var result = await _api.GetContactInfoAsync(_store.ApiKey, CancellationToken.None).ConfigureAwait(false);
                if (!result.IsSuccess || result.Value?.Data is not { } info)
                {
                    return; // unreachable: keep all four and let the error case speak
                }

                _info = info;
                if (info.Kinds is { Count: > 0 } kinds)
                {
                    var open = kinds.Where(ContactKinds.IsKnown).ToList();
                    if (open.Count > 0)
                    {
                        _kinds = open;
                        if (!open.Contains(_kind, StringComparer.Ordinal))
                        {
                            _kind = open[0];
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _log.Info($"Contact info unavailable: {ex.GetType().Name}. Offering all topics.");
            }
        });
    }

    /// <inheritdoc />
    protected override void DrawContent(ArFrame ar)
    {
        Title = T(LocKeys.ReportWindowTitle);
        if (!_store.HasKey)
        {
            ar.Paragraph(T(LocKeys.ReportIntro));
            ar.Callout(T(LocKeys.ReportWindowTitle), T(LocKeys.ReportNotConnected), CalloutKind.Warning);
            return;
        }

        DrawTopics(ar);
        ar.Gap();
        ar.TextField(T(LocKeys.ReportSubject), ref _subject, ContactKinds.MaxSubject);
        ar.TextArea(MessageLabel(_kind), ref _message, ContactKinds.MaxMessage, lines: 8);
        ar.Caption(T(LocKeys.ReportNoLogs));

        // The server's own limits, checked here so an obvious miss costs no round trip. What is still missing is
        // said before the first keystroke, not after: a greyed button alone does not say why.
        var missing = ContactKinds.MinMessage - _message.Trim().Length;
        if (missing > 0)
        {
            ar.Caption(missing == 1 ? T(LocKeys.ReportCharsLeftOne) : _localizer.Get(LocKeys.ReportCharsLeftMany, missing));
        }
        else if (_subject.Trim().Length == 0)
        {
            ar.Caption(T(LocKeys.ReportNeedSubject));
        }

        ar.Gap();
        var ready = _subject.Trim().Length > 0 && missing <= 0;
        if (ar.Button(T(LocKeys.ReportSend), ButtonKind.Fill, enabled: !_sending && ready))
        {
            Send();
        }

        if (_sending)
        {
            ImGui.SameLine();
            ar.Spinner(16f);
            ImGui.SameLine();
            ar.Caption(T(LocKeys.ReportSending));
        }

        if (_status is not null)
        {
            ar.Callout(T(LocKeys.ReportWindowTitle), _status, _failed ? CalloutKind.Error : CalloutKind.Success);
        }

        // Say what travels with the text: the player should never have to guess what they just sent. The short line
        // says what kind of thing; the "?" lists every value exactly as it goes out.
        ar.Gap();
        ar.Caption(T(LocKeys.ReportContextShort));
        ImGui.SameLine();
        ar.HelpMarker(Describe());
        DrawDirectContact(ar);
    }

    /// <summary>The text field's label follows the topic: "what happened" only fits a bug.</summary>
    private string MessageLabel(string kind) => kind switch
    {
        ContactKinds.Feature => T(LocKeys.ReportMessageFeature),
        ContactKinds.Feedback => T(LocKeys.ReportMessageFeedback),
        ContactKinds.Other => T(LocKeys.ReportMessageOther),
        _ => T(LocKeys.ReportMessage),
    };

    /// <summary>
    /// The topic buttons, built from what the server says is open — never from a hard-coded list, so a
    /// switched-off topic is not offered at all rather than failing after the player wrote their text.
    /// </summary>
    private void DrawTopics(ArFrame ar)
    {
        ar.Caption(T(LocKeys.ReportTopic));
        ImGui.SameLine();
        ar.HelpMarker(T(LocKeys.ReportIntro));
        var kinds = _kinds;
        var index = Math.Max(0, kinds.ToList().IndexOf(_kind));
        if (ar.RadioGroup("##reportKind", ref index, [.. kinds.Select(KindLabel)], horizontal: true))
        {
            _kind = kinds[index];
            _status = null;
        }

        ar.Caption(KindHint(_kind));
    }

    private string KindLabel(string kind) => kind switch
    {
        ContactKinds.Bug => T(LocKeys.ReportKindBug),
        ContactKinds.Feature => T(LocKeys.ReportKindFeature),
        ContactKinds.Feedback => T(LocKeys.ReportKindFeedback),
        ContactKinds.Other => T(LocKeys.ReportKindOther),
        _ => kind,
    };

    private string KindHint(string kind) => kind switch
    {
        ContactKinds.Bug => T(LocKeys.ReportHintBug),
        ContactKinds.Feature => T(LocKeys.ReportHintFeature),
        ContactKinds.Feedback => T(LocKeys.ReportHintFeedback),
        _ => T(LocKeys.ReportHintOther),
    };

    /// <summary>The way round the form, for someone who would rather just talk to a person.</summary>
    private void DrawDirectContact(ArFrame ar)
    {
        if (_info?.DiscordInvite is not { Length: > 0 } invite
            || !Uri.TryCreate(invite, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return;
        }

        var who = new[] { _info.Character, _info.World }.Where(p => !string.IsNullOrWhiteSpace(p));
        var directly = string.Join(" · ", who);

        // The link on its own line under the sentence it belongs to; beside it, it hung far to the right (2.0 review).
        ar.Caption(_localizer.Get(LocKeys.ReportDirect, directly));
        if (ar.Link(T(LocKeys.ReportDiscord), LinkKind.External))
        {
            Dalamud.Utility.Util.OpenLink(invite);
        }
    }

    /// <summary>The sent-along values, one per line with its name, exactly as they will be sent.</summary>
    private string Describe()
    {
        var client = _describeClient(_where);
        // Everything that travels is listed, in the order it is worth reading. The point of this list is
        // that nothing is sent the player was not shown, so a new field in the block belongs here the
        // same day it is added.
        var parts = new (string Key, string? Value)[]
            {
                (LocKeys.ReportCtxCharacter, client.Character), (LocKeys.ReportCtxWorld, client.World),
                (LocKeys.ReportCtxPlugin, client.PluginVersion), (LocKeys.ReportCtxGame, client.GameVersion),
                (LocKeys.ReportCtxDalamud, client.DalamudVersion), (LocKeys.ReportCtxWhere, client.Where),
            }
            .Where(p => !string.IsNullOrWhiteSpace(p.Value))
            .Select(p => $"{T(p.Key)}: {p.Value}");

        return string.Join("\n", parts);
    }

    private void Send()
    {
        var key = _store.ApiKey;
        if (string.IsNullOrEmpty(key))
        {
            return;
        }

        var request = new ContactRequest
        {
            Kind = _kind,
            Subject = _subject.Trim(),
            Message = _message.Trim(),
            Client = _describeClient(_where),
        };

        _sending = true;
        _status = null;

        _ = Task.Run(async () =>
        {
            try
            {
                var result = await _api.PostContactAsync(key, request, CancellationToken.None).ConfigureAwait(false);
                if (result.IsSuccess)
                {
                    _status = T(LocKeys.ReportSent);
                    _failed = false;

                    // Only cleared on success — a failed send must leave the text where it is, or the
                    // player pays for our problem by writing it twice.
                    _subject = string.Empty;
                    _message = string.Empty;
                }
                else
                {
                    _status = ErrorMessage(result.Error);
                    _failed = true;
                    _log.Info($"Report failed: {result.Error?.Kind} ({result.Error?.StatusCode}).");
                }
            }
            catch (Exception ex)
            {
                _status = _localizer.Get(LocKeys.ReportFailed, ex.GetType().Name);
                _failed = true;
                _log.Error($"Report failed: {ex.GetType().Name}.");
            }
            finally
            {
                _sending = false;
            }
        });
    }

    /// <summary>Turns a failure into something the player can act on.</summary>
    private string ErrorMessage(ApiError? error) => error switch
    {
        null => T(LocKeys.ErrorUnexpected),
        { Kind: ApiErrorKind.Unauthorized } => T(LocKeys.ReportNotConnected),
        { Kind: ApiErrorKind.Forbidden } => T(LocKeys.ReportNoScope),
        { Kind: ApiErrorKind.RateLimited } => T(LocKeys.ReportRateLimited),

        // 503: the server could not hand it on, and it stores nothing — so this is "try again",
        // not "we have it". Anything else with a server explanation shows that explanation.
        { StatusCode: 503 } => T(LocKeys.ReportUndelivered),
        { Kind: ApiErrorKind.Network } => T(LocKeys.ErrorNetwork),
        { } failed when failed.Readable(_localizer.Language) is { } said => _localizer.Get(LocKeys.ReportFailed, said),
        _ => _localizer.Get(LocKeys.ReportFailed, error.Message),
    };
}
