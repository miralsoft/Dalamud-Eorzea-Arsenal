namespace EorzeaArsenal.Core;

/// <summary>The game sheet a generic icon is read from.</summary>
public enum IconSheet
{
    /// <summary><c>ItemUICategory</c>: the category icons the game shows for an item's kind (head, ring, minion ...).</summary>
    ItemUICategory,

    /// <summary><c>ItemSearchCategory</c>: the market board's category icons (the main arm).</summary>
    ItemSearchCategory,

    /// <summary><c>MainCommand</c>: the icons of the game's main menu (the mount guide).</summary>
    MainCommand,
}

/// <summary>A row of a game sheet whose <c>Icon</c> column is the icon to draw.</summary>
/// <param name="Sheet">The sheet.</param>
/// <param name="Row">The row id.</param>
public readonly record struct IconRow(IconSheet Sheet, uint Row);

/// <summary>
/// Which of the game's own generic icons stands for a drop of a boss or a gear slot, where no item is known: the
/// category icon of the slot (earrings, ring, head ...), of an orchestrion roll or a minion, the mount guide's icon
/// for a mount. The icon ids themselves are read from the game data by the host, so a patch that moves them is
/// followed; only the rows are named here, and those have been stable since the game's start.
/// </summary>
/// <remarks>
/// The codes are the server's (<c>DropLabels</c>: <c>Weapon</c>, <c>Hand</c>, <c>Wrist</c>, <c>Ring</c>,
/// <c>mat_acc</c>, <c>mount</c>, <c>roll</c>) and the contract's slot keys of the farm (<c>Hands</c>,
/// <c>Wrists</c>, <c>RingLeft</c>), compared without case.
/// </remarks>
public static class DropIconRules
{
    // ItemUICategory rows.
    private const uint Shield = 11;
    private const uint Head = 34;
    private const uint Body = 35;
    private const uint Legs = 36;
    private const uint Hands = 37;
    private const uint Feet = 38;
    private const uint Necklace = 40;
    private const uint Earrings = 41;
    private const uint Bracelets = 42;
    private const uint Ring = 43;
    private const uint Miscellany = 61;
    private const uint Other = 63;
    private const uint Minion = 81;
    private const uint TripleTriadCard = 86;
    private const uint OrchestrionRoll = 94;

    // ItemSearchCategory row of the main arm, MainCommand row of the mount guide.
    private const uint MainArm = 1;
    private const uint MountGuide = 61;

    /// <summary>The icon of a gear slot.</summary>
    /// <param name="slot">The slot's code (<c>Ears</c>, <c>Hand</c>, <c>RingLeft</c> ...).</param>
    /// <returns>The row, or <see langword="null"/> for a code that is no slot.</returns>
    public static IconRow? ForSlot(string? slot) => slot?.Trim().ToUpperInvariant() switch
    {
        "WEAPON" or "MAINHAND" => new IconRow(IconSheet.ItemSearchCategory, MainArm),
        "OFFHAND" or "SHIELD" => Category(Shield),
        "HEAD" => Category(Head),
        "BODY" => Category(Body),
        "HAND" or "HANDS" => Category(Hands),
        "LEGS" => Category(Legs),
        "FEET" => Category(Feet),
        "EARS" or "EARRINGS" => Category(Earrings),
        "NECK" or "NECKLACE" => Category(Necklace),
        "WRIST" or "WRISTS" => Category(Bracelets),
        "RING" or "RINGLEFT" or "RINGRIGHT" or "FINGERL" or "FINGERR" => Category(Ring),
        _ => null,
    };

    /// <summary>The icon of a boss's drop that names no item: by its slot, its kind of material or its kind of reward.</summary>
    /// <param name="kind">The drop's kind (<c>slot</c>, <c>mat</c>, <c>cosmetic</c>).</param>
    /// <param name="value">The drop's code.</param>
    /// <returns>The row; every drop gets one, an unknown one the game's "miscellany" icon.</returns>
    public static IconRow ForDrop(string? kind, string? value)
    {
        if (ForSlot(value) is { } slot)
        {
            return slot;
        }

        // An upgrade material whose item the fight does not name: the category the game files them under.
        if (string.Equals(kind, "mat", StringComparison.OrdinalIgnoreCase) || value?.StartsWith("mat_", StringComparison.OrdinalIgnoreCase) == true)
        {
            return Category(Other);
        }

        return value?.Trim().ToUpperInvariant() switch
        {
            "MOUNT" => new IconRow(IconSheet.MainCommand, MountGuide),
            "ROLL" or "ORCHESTRION" => Category(OrchestrionRoll),
            "MINION" => Category(Minion),
            "CARD" => Category(TripleTriadCard),
            _ => Category(Miscellany),
        };
    }

    private static IconRow Category(uint row) => new(IconSheet.ItemUICategory, row);
}
