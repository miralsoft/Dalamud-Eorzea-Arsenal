using System.Globalization;
using ArsenalUI;
using Dalamud.Utility;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Plugin.Configuration;
using UiChange = ArsenalUI.Core.Notes.ReleaseChange;
using UiNote = ArsenalUI.Core.Notes.ReleaseNote;
using UiSection = ArsenalUI.Core.Notes.ReleaseSection;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// The "What's new" page: what each release changed, in plain language, from the bundled
/// <see cref="ReleaseNotes"/>. The newest release is drawn in full, older ones fold, because they are there
/// to look up, not to read again. Showing the page marks the newest version as seen, which is what clears
/// the mark on the title bar button.
/// </summary>
public sealed class WhatsNewPage : IMainPage
{
    private const string ChangelogUrl = "https://github.com/miralsoft/Dalamud-Eorzea-Arsenal/blob/main/CHANGELOG.md";

    private readonly PluginConfig _config;
    private readonly Localizer _localizer;
    private readonly Action _save;
    private string? _seenBefore;
    private string _builtFor = string.Empty;
    private IReadOnlyList<UiNote> _notes = [];

    /// <summary>Creates the page.</summary>
    /// <param name="config">Live config (holds the last-seen version).</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="save">Persists the config after marking the notes as seen.</param>
    public WhatsNewPage(PluginConfig config, Localizer localizer, Action save)
    {
        _config = config;
        _localizer = localizer;
        _save = save;
    }

    private bool German => _localizer.Language == Localizer.German;

    /// <inheritdoc />
    public void OnShow()
    {
        // The versions newer than the last one seen keep their "new" mark for this visit.
        _seenBefore = _config.LastSeenReleaseNotes;
        if (ReleaseNotes.HasUnseen(_config.LastSeenReleaseNotes))
        {
            _config.LastSeenReleaseNotes = ReleaseNotes.Latest.Version;
            _save();
        }
    }

    /// <inheritdoc />
    public void Draw(ArFrame ar)
    {
        if (_builtFor != _localizer.Language)
        {
            _builtFor = _localizer.Language;
            _notes = [.. ReleaseNotes.All.Select(Convert)];
        }

        ar.Paragraph(_localizer.Get(LocKeys.WhatsNewIntro));
        if (ar.Button(_localizer.Get(LocKeys.WhatsNewFullChangelog), ButtonKind.Tonal))
        {
            Util.OpenLink(ChangelogUrl);
        }

        ar.Gap();
        if (_notes.Count == 0)
        {
            return;
        }

        ar.WhatsNew([_notes[0]], _seenBefore);
        for (var i = 1; i < _notes.Count; i++)
        {
            var note = _notes[i];
            ar.Gap();
            // The section shows its title as given; the version alone keeps it apart from the others.
            if (ar.Section($"{note.Version}   ·   {note.Date}", defaultOpen: false))
            {
                ar.WhatsNew([note], _seenBefore);
            }
        }
    }

    /// <summary>Our note in the library's shape: the four kinds as its four sections, in their order.</summary>
    private UiNote Convert(ReleaseNote note)
    {
        var sections = new List<UiSection>();
        foreach (var (kind, change) in new[]
        {
            (ReleaseNoteKind.Added, UiChange.Added),
            (ReleaseNoteKind.Improved, UiChange.Changed),
            (ReleaseNoteKind.Fixed, UiChange.Fixed),
            (ReleaseNoteKind.Removed, UiChange.Removed),
        })
        {
            var items = note.Items.Where(i => i.Kind == kind).Select(i => ReleaseNotes.Text(i, German)).ToList();
            if (items.Count > 0)
            {
                sections.Add(new UiSection(change, items));
            }
        }

        return new UiNote(note.Version, FormatDate(note.Date), []) { Sections = sections };
    }

    /// <summary>Formats the ISO release date for the active language; falls back to the raw value.</summary>
    private string FormatDate(string iso) =>
        DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d.ToString("d", German ? new CultureInfo("de-DE") : CultureInfo.InvariantCulture)
            : iso;
}
