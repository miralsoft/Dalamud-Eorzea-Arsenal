using ArsenalUI;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Plugin.Configuration;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// The sharing page: what the plugin may send, each kind as a settings row with what it is for behind the "?"
/// and its switch. It is the question of 1.3.0, asked once after connecting (the plugin requests the page),
/// and afterwards an entry of the rail where every switch can be changed again.
/// </summary>
/// <remarks>
/// The first time (the question after connecting) it shows the introduction and a save button: leaving without
/// saving leaves everything as it was and counts as answered, saving applies the choices and sends the window
/// back to the overview. Afterwards, as a rail page, every switch applies at once, like the settings do (owner
/// decision, 2.0 review).
/// </remarks>
public sealed class SharingPage : IMainPage
{
    private readonly PluginConfig _config;
    private readonly Localizer _localizer;
    private readonly Action _save;
    private readonly Func<bool> _reportsOffered;
    private readonly Func<bool> _collectionOffered;
    private readonly List<(string Key, ConsentItem Item)> _items = [];
    private bool _requested;
    private bool _finished;
    private bool _firstAsk;

    /// <summary>Creates the page.</summary>
    /// <param name="config">Live config.</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="save">Persists the config.</param>
    /// <param name="reportsOffered">Whether the server takes drop or spot reports.</param>
    /// <param name="collectionOffered">Whether the server takes the collection.</param>
    public SharingPage(PluginConfig config, Localizer localizer, Action save, Func<bool> reportsOffered, Func<bool> collectionOffered)
    {
        _config = config;
        _localizer = localizer;
        _save = save;
        _reportsOffered = reportsOffered;
        _collectionOffered = collectionOffered;
    }

    /// <summary>Whether the page is in view.</summary>
    public bool IsShown { get; private set; }

    /// <inheritdoc />
    public bool AsksOnce => IsShown && _firstAsk && !_config.ReportConsentAsked;

    /// <inheritdoc />
    public bool Requested => _requested;

    /// <inheritdoc />
    public bool Finished => _finished;

    private string T(string key) => _localizer.Get(key);

    /// <summary>Asks for the page: the question after connecting.</summary>
    public void Request()
    {
        if (!IsShown)
        {
            _requested = true;
        }
    }

    /// <inheritdoc />
    public void ClearRequest() => _requested = false;

    /// <inheritdoc />
    public void OnShow()
    {
        IsShown = true;
        _requested = false;
        _finished = false;

        // The question is about the reports and the collection. Before the server's list of features is there neither
        // is offered, and the page is an ordinary one: opening it then must not use the question up.
        _firstAsk = !_config.ReportConsentAsked && (_reportsOffered() || _collectionOffered());

        // The choices as they are now, read each time the page comes into view.
        _items.Clear();
        _items.Add((nameof(PluginConfig.SyncInventory), new ConsentItem(T(LocKeys.SyncInventory), T(LocKeys.ConsentInventoryHint), _config.SyncInventory)));
        if (_collectionOffered())
        {
            _items.Add((nameof(PluginConfig.ReportCollection), new ConsentItem(T(LocKeys.ReportCollection), T(LocKeys.ReportCollectionHint), _config.ReportCollection)));
        }

        if (_reportsOffered())
        {
            _items.Add((nameof(PluginConfig.ShareReports), new ConsentItem(T(LocKeys.ShareReports), T(LocKeys.ShareReportsHint), _config.ShareReports)));
        }
    }

    /// <inheritdoc />
    public void OnHide()
    {
        IsShown = false;

        // No answer leaves everything as it is, and the question is not asked again.
        if (_firstAsk && !_config.ReportConsentAsked)
        {
            _config.ReportConsentAsked = true;
            _save();
        }
    }

    /// <inheritdoc />
    public void Draw(ArFrame ar)
    {
        if (!_firstAsk)
        {
            // A rail page: a switch applies the moment it is flipped.
            if (DrawRows(ar))
            {
                Apply();
            }

            return;
        }

        ar.Display(T(LocKeys.ConsentHeading));
        ar.Paragraph(T(LocKeys.ConsentIntro));
        ar.Gap();
        DrawRows(ar);
        ar.Gap();
        if (ar.Button(T(LocKeys.ConsentApply)))
        {
            Apply();
            _firstAsk = false;
            _finished = true;
        }
    }

    /// <summary>
    /// One settings row per kind: the name, what it sends behind the "?" after it, the switch on the right, the same
    /// rows as the settings page (2.0 review: long texts go behind the "?", on the first question too).
    /// </summary>
    /// <returns><see langword="true"/> on the frame a switch changed.</returns>
    private bool DrawRows(ArFrame ar)
    {
        var changed = false;
        foreach (var (key, item) in _items)
        {
            using (ar.SettingRow(item.Title, null, item.Description))
            {
                var on = item.Enabled;
                if (ar.Switch($"##consent.{key}", ref on))
                {
                    item.Enabled = on;
                    changed = true;
                }
            }
        }

        return changed;
    }

    /// <summary>Writes the switches into the config, marks the question as answered and saves.</summary>
    private void Apply()
    {
        foreach (var (key, item) in _items)
        {
            switch (key)
            {
                case nameof(PluginConfig.SyncInventory):
                    _config.SyncInventory = item.Enabled;
                    break;
                case nameof(PluginConfig.ReportCollection):
                    _config.ReportCollection = item.Enabled && _collectionOffered();
                    break;
                case nameof(PluginConfig.ShareReports):
                    _config.ShareReports = item.Enabled && _reportsOffered();
                    break;
            }
        }

        _config.ReportConsentAsked |= _firstAsk;
        _save();
    }
}
