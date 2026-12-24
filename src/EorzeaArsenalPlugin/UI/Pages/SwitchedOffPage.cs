using ArsenalUI;
using ArsenalUI.Core;
using Dalamud.Interface;
using EorzeaArsenal.Localization;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// Stands in for a page that lives from the account while the main switch is off: the page keeps its place on
/// the rail, reads nothing, and says what brings it back.
/// </summary>
/// <param name="localizer">UI string resolver.</param>
/// <param name="titleKey">The page's own title.</param>
/// <param name="icon">The page's own icon.</param>
/// <param name="openSettings">Opens the settings, which hold the switch.</param>
public sealed class SwitchedOffPage(Localizer localizer, string titleKey, FontAwesomeIcon icon, Action openSettings) : IMainPage
{
    /// <inheritdoc />
    public void Draw(ArFrame ar)
    {
        ar.EmptyState(localizer.Get(titleKey), localizer.Get(LocKeys.MainSwitchOffHint), icon);
        if (ar.Button(localizer.Get(LocKeys.OpenSettings), ButtonKind.Tonal))
        {
            openSettings();
        }
    }
}
