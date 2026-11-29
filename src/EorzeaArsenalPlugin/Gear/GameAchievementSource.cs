using Dalamud.Game;
using Dalamud.Plugin.Services;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Gear;
using EorzeaArsenal.Model;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using LuminaAchievement = Lumina.Excel.Sheets.Achievement;
using LuminaClassJob = Lumina.Excel.Sheets.ClassJob;

namespace EorzeaArsenal.Plugin.Gear;

/// <summary>
/// Reads the earned achievements and the job levels from the game for the achievement report (server 1.5).
/// Framework thread only (P1); never throws (P2).
/// </summary>
/// <remarks>
/// The game loads the list of earned achievements only when the achievement window is opened; this never asks
/// the game server for it. Before that, the last achievements the game saw earned are what it holds. The
/// levels come from the player state, one per job as <see cref="JobLevelPicker"/> picks them.
/// </remarks>
public sealed class GameAchievementSource : IAchievementSource
{
    private readonly IClientState _clientState;
    private readonly IPlayerState _playerState;
    private readonly IFramework _framework;
    private readonly IDataManager _data;
    private readonly ILog _log;
    private IReadOnlyList<(string Abbreviation, int ExpArrayIndex)>? _jobs;
    private uint _lastAchievementId;
    private string? _lastSeen;

    /// <summary>Creates the source.</summary>
    /// <param name="clientState">Login state.</param>
    /// <param name="playerState">The logged-in character.</param>
    /// <param name="framework">Marshals the read onto the framework thread.</param>
    /// <param name="data">The achievement and job sheets.</param>
    /// <param name="log">Diagnostics sink.</param>
    public GameAchievementSource(IClientState clientState, IPlayerState playerState, IFramework framework, IDataManager data, ILog log)
    {
        _clientState = clientState;
        _playerState = playerState;
        _framework = framework;
        _data = data;
        _log = log;
    }

    /// <inheritdoc />
    public bool IsAvailable => _clientState.IsLoggedIn && _playerState.IsLoaded && _playerState.ContentId != 0;

    /// <inheritdoc />
    public Task<AchievementSnapshot?> ReadAsync(CancellationToken ct) =>
        _framework.RunOnFrameworkThread(ReadOnFramework);

    private unsafe AchievementSnapshot? ReadOnFramework()
    {
        try
        {
            if (!IsAvailable)
            {
                return null;
            }

            var ui = UIState.Instance();
            var player = PlayerState.Instance();
            if (ui == null || player == null)
            {
                return null;
            }

            var character = new CharacterDto
            {
                Name = _playerState.CharacterName,
                World = _playerState.HomeWorld.Value.Name.ExtractText(),
                CidHash = CidHash.Compute(_playerState.ContentId),
            };

            var achievement = &ui->Achievement;
            var loaded = achievement->IsLoaded();
            var completed = new List<int>();
            if (loaded)
            {
                var last = LastAchievementId();
                for (var id = 1; id <= last; id++)
                {
                    if (achievement->IsComplete(id))
                    {
                        completed.Add(id);
                    }
                }
            }

            var recent = new List<int>();
            foreach (var id in achievement->History)
            {
                if (id > 0)
                {
                    recent.Add((int)id);
                }
            }

            var levels = new Dictionary<string, int>(StringComparer.Ordinal);
            var held = player->ClassJobLevels;
            foreach (var (abbreviation, index) in Jobs())
            {
                if (index < held.Length && held[index] > 0)
                {
                    levels[abbreviation] = held[index];
                }
            }

            // What the game holds, once per change: tells in the log whether opening the window loaded the list.
            var seen = $"state {achievement->State}, list {(loaded ? "loaded" : "not loaded")}, {completed.Count} earned, {recent.Count} recent, {levels.Count} level(s)";
            if (!string.Equals(seen, _lastSeen, StringComparison.Ordinal))
            {
                _lastSeen = seen;
                _log.Info($"Achievements in the game: {seen}.");
            }

            return new AchievementSnapshot(character, loaded, completed, recent, levels);
        }
        catch (Exception ex)
        {
            _log.Error($"Achievement read failed: {ex.GetType().Name}.");
            return null;
        }
    }

    /// <summary>The highest achievement id of the sheet, read once.</summary>
    private uint LastAchievementId()
    {
        if (_lastAchievementId == 0 && _data.GetExcelSheet<LuminaAchievement>() is { } sheet)
        {
            foreach (var row in sheet)
            {
                _lastAchievementId = Math.Max(_lastAchievementId, row.RowId);
            }
        }

        return _lastAchievementId;
    }

    /// <summary>The jobs to report and where each level is held, read once from the job sheet.</summary>
    private IReadOnlyList<(string Abbreviation, int ExpArrayIndex)> Jobs()
    {
        // The English sheet: the contract names jobs by the game's English letters (PLD, WHM), and a German
        // client's own sheet says PLA and WMA.
        if (_jobs is null && _data.GetExcelSheet<LuminaClassJob>(ClientLanguage.English) is { } sheet)
        {
            _jobs = JobLevelPicker.Pick(sheet.Select(row => new ClassJobRow(row.Abbreviation.ExtractText(), row.ExpArrayIndex, row.JobIndex)));
        }

        return _jobs ?? [];
    }
}
