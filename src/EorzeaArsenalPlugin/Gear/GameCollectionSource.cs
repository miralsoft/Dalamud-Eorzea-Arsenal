using System.Diagnostics;
using Dalamud.Plugin.Services;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Gear;
using EorzeaArsenal.Model;
using LuminaItem = Lumina.Excel.Sheets.Item;

namespace EorzeaArsenal.Plugin.Gear;

/// <summary>
/// Reads the character's collection (server 1.5, <c>unlock-collection</c>): every item of the game that unlocks a
/// mount, a minion, an orchestrion roll, a Triple Triad card or (with <c>unlock-kinds</c>) an emote, a hairstyle, a
/// barding, a fashion accessory, facewear or a framer's kit, and whether Dalamud's <see cref="IUnlockState"/>
/// says it is learned. The game is asked on the framework thread only (P1); never throws (P2).
/// </summary>
/// <remarks>
/// The kind is the item's action type in the game data: 1322 mount, 853 minion, 25183 orchestrion roll, 3357
/// card. Counted in the game data of 7.x: 355, 584, 886 and 475 items, which matches what the server's catalog
/// knows. The lists are built once and kept, off the framework thread; the learned state is asked fresh at every
/// read, about three thousand questions, a slice per frame so no single frame carries them all.
/// </remarks>
public sealed class GameCollectionSource : ICollectionSource
{
    /// <summary>The action an emote and a hairstyle share, and the message a hairstyle's data names (as the server reads them).</summary>
    private const uint UnlockLink = 2633;
    private const ushort HairstyleMessage = 4659;

    private static readonly Dictionary<uint, string> KindByActionType = new()
    {
        [1322] = UnlockKinds.Mount,
        [853] = UnlockKinds.Minion,
        [25183] = UnlockKinds.Orchestrion,
        [3357] = UnlockKinds.Card,
        [1013] = UnlockKinds.Barding,
        [20086] = UnlockKinds.Accessory,
        [37312] = UnlockKinds.Facewear,
        [29459] = UnlockKinds.Portrait,
    };

    /// <summary>
    /// The kind of an item's unlock, or <see langword="null"/>. An emote and a hairstyle share one action: an emote
    /// names the emote in the third value, a hairstyle names the game's message for a new hairstyle in the second;
    /// anything else of that action is left out, as the server does.
    /// </summary>
    private static string? KindOf(Lumina.Excel.Sheets.ItemAction action)
    {
        var type = action.Action.RowId;
        if (type != UnlockLink)
        {
            return KindByActionType.GetValueOrDefault(type);
        }

        var data = action.Data;
        if (data.Count > 2 && data[2] > 0)
        {
            return UnlockKinds.Emote;
        }

        return data.Count > 1 && data[1] == HairstyleMessage ? UnlockKinds.Hairstyle : null;
    }

    /// <summary>
    /// The kind of the collection something the game reports as unlocked belongs to, or <see langword="null"/> for
    /// everything else (quests, recipes, duties and more).
    /// </summary>
    /// <param name="unlocked">What was unlocked: the thing itself, or the item that teaches it.</param>
    public static string? KindOf(Lumina.Excel.RowRef unlocked)
    {
        if (unlocked.TryGetValue<LuminaItem>(out var item))
        {
            return item.ItemAction.ValueNullable is { } action ? KindOf(action) : null;
        }

        return unlocked switch
        {
            _ when unlocked.Is<Lumina.Excel.Sheets.Mount>() => UnlockKinds.Mount,
            _ when unlocked.Is<Lumina.Excel.Sheets.Companion>() => UnlockKinds.Minion,
            _ when unlocked.Is<Lumina.Excel.Sheets.Orchestrion>() => UnlockKinds.Orchestrion,
            _ when unlocked.Is<Lumina.Excel.Sheets.TripleTriadCard>() => UnlockKinds.Card,
            _ when unlocked.Is<Lumina.Excel.Sheets.Emote>() => UnlockKinds.Emote,
            _ when unlocked.Is<Lumina.Excel.Sheets.CharaMakeCustomize>() => UnlockKinds.Hairstyle,
            _ when unlocked.Is<Lumina.Excel.Sheets.BuddyEquip>() => UnlockKinds.Barding,
            _ when unlocked.Is<Lumina.Excel.Sheets.Ornament>() => UnlockKinds.Accessory,
            _ when unlocked.Is<Lumina.Excel.Sheets.Glasses>() || unlocked.Is<Lumina.Excel.Sheets.GlassesStyle>() => UnlockKinds.Facewear,
            _ => null,
        };
    }

    private readonly IClientState _clientState;
    private readonly IPlayerState _playerState;
    private readonly IFramework _framework;
    private readonly IDataManager _data;
    private readonly IUnlockState _unlocks;
    private readonly ILog _log;
    private Dictionary<string, List<LuminaItem>>? _itemsByKind;
    private bool _costLogged;

    /// <summary>What a read may take of one frame, and after how many items it looks at the clock.</summary>
    private static readonly TimeSpan SliceBudget = TimeSpan.FromMilliseconds(1);
    private const int ItemsPerLook = 16;

    /// <summary>Creates the source.</summary>
    /// <param name="clientState">Login state.</param>
    /// <param name="playerState">The logged-in character.</param>
    /// <param name="framework">Marshals the read onto the framework thread.</param>
    /// <param name="data">The item sheet.</param>
    /// <param name="unlocks">Dalamud's unlock state.</param>
    /// <param name="log">Diagnostics sink.</param>
    public GameCollectionSource(IClientState clientState, IPlayerState playerState, IFramework framework, IDataManager data, IUnlockState unlocks, ILog log)
    {
        _clientState = clientState;
        _playerState = playerState;
        _framework = framework;
        _data = data;
        _unlocks = unlocks;
        _log = log;
    }

    /// <inheritdoc />
    public bool IsAvailable => _clientState.IsLoggedIn && _playerState.IsLoaded && _playerState.ContentId != 0;

    /// <inheritdoc />
    public async Task<CollectionSnapshot?> ReadAsync(IReadOnlyCollection<string> kinds, CancellationToken ct)
    {
        try
        {
            // The service calls from a background task, so the item sheet is gone through there and not in a frame.
            var byKind = ItemsByKind();
            var result = new Dictionary<string, CollectionKindSnapshot>(StringComparer.Ordinal);
            var questions = new List<(LuminaItem Item, List<int> Learned)>();
            foreach (var kind in kinds)
            {
                if (byKind.TryGetValue(kind, out var items))
                {
                    var learned = new List<int>();
                    result[kind] = new CollectionKindSnapshot([.. items.Select(i => (int)i.RowId)], learned);
                    questions.AddRange(items.Select(i => (i, learned)));
                }
            }

            var who = await _framework.RunOnTick(ReadCharacter, delayTicks: 1, cancellationToken: ct).ConfigureAwait(false);
            if (who is not { } character)
            {
                return null;
            }

            var next = 0;
            var frames = 0;
            var total = TimeSpan.Zero;
            var longest = TimeSpan.Zero;
            while (next < questions.Count)
            {
                // Always the next tick: a continuation that stayed on the framework thread would otherwise run
                // every slice in the same frame.
                var from = next;
                var (to, took) = await _framework.RunOnTick(() => ReadSlice(questions, from, character.ContentId), delayTicks: 1, cancellationToken: ct).ConfigureAwait(false);
                if (to < 0)
                {
                    // Logged out or another character meanwhile: half of each would be nobody's collection.
                    return null;
                }

                next = to;
                frames++;
                total += took;
                longest = took > longest ? took : longest;
            }

            if (!_costLogged)
            {
                _costLogged = true;
                _log.Info(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                    $"Collection: read {questions.Count} item(s) over {frames} frame(s), {total.TotalMilliseconds:0.0} ms in all, {longest.TotalMilliseconds:0.0} ms at most in one."));
            }

            return new CollectionSnapshot(character.Dto, result);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _log.Error($"Collection read failed: {ex.GetType().Name}.");
            return null;
        }
    }

    private (ulong ContentId, CharacterDto Dto)? ReadCharacter() => !IsAvailable
        ? null
        : (_playerState.ContentId, new CharacterDto
        {
            Name = _playerState.CharacterName,
            World = _playerState.HomeWorld.Value.Name.ExtractText(),
            CidHash = CidHash.Compute(_playerState.ContentId),
        });

    /// <summary>One frame's share of the read: goes on until the budget is used.</summary>
    /// <param name="questions">Every item to ask about, with the list its id goes to when learned.</param>
    /// <param name="from">Where to go on.</param>
    /// <param name="contentId">The character the read began with.</param>
    /// <returns>Where the next slice begins, or -1 when that character is gone, and what this one took.</returns>
    private (int Next, TimeSpan Took) ReadSlice(List<(LuminaItem Item, List<int> Learned)> questions, int from, ulong contentId)
    {
        if (!IsAvailable || _playerState.ContentId != contentId)
        {
            return (-1, TimeSpan.Zero);
        }

        var started = Stopwatch.GetTimestamp();
        var next = from;
        do
        {
            var end = Math.Min(next + ItemsPerLook, questions.Count);
            for (; next < end; next++)
            {
                var (item, learned) = questions[next];
                if (_unlocks.IsItemUnlocked(item))
                {
                    learned.Add((int)item.RowId);
                }
            }
        }
        while (next < questions.Count && Stopwatch.GetElapsedTime(started) < SliceBudget);

        return (next, Stopwatch.GetElapsedTime(started));
    }

    /// <summary>Every unlock item of the ten kinds, built once from the item sheet; the server's kinds decide which are sent.</summary>
    private Dictionary<string, List<LuminaItem>> ItemsByKind()
    {
        if (_itemsByKind is not null)
        {
            return _itemsByKind;
        }

        var byKind = UnlockKinds.Extended.ToDictionary(k => k, _ => new List<LuminaItem>(), StringComparer.Ordinal);
        var sheet = _data.GetExcelSheet<LuminaItem>();
        if (sheet is not null)
        {
            foreach (var item in sheet)
            {
                if (item.ItemAction.RowId == 0 || item.ItemAction.ValueNullable is not { } action ||
                    KindOf(action) is not { } kind)
                {
                    continue;
                }

                byKind[kind].Add(item);
            }
        }

        _log.Info($"Collection: the game has {string.Join(", ", byKind.Select(kv => $"{kv.Value.Count} {kv.Key}"))}.");
        _itemsByKind = byKind;
        return byKind;
    }
}
