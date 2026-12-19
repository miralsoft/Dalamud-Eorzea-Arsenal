using System.Globalization;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// The line-up tab. Rendered, never computed: every count, every gap and every open position is the server's,
/// so the plugin and the website cannot disagree about what a team needs.
/// </summary>
public sealed partial class TeamsPage
{
    private int _lineupSort = -1;
    private bool _lineupAscending = true;

    private void DrawLineup(ArFrame ar)
    {
        var team = CurrentTeam();
        if (team is null)
        {
            NoTeams(ar);
            return;
        }

        Ensure(_lineupSlot, team.Id.ToString(CultureInfo.InvariantCulture), ct => _teams.GetLineupAsync(team.Id, ct));
        if (_lineupSlot.Loading)
        {
            Loading(ar);
            return;
        }

        if (_lineupSlot.Error is { } err)
        {
            Error(ar, err);
            return;
        }

        if (_lineupSlot.Value?.Data is not { } lineup)
        {
            return;
        }

        DrawInvite(ar, team);
        DrawNextOpen(ar, team, lineup.NextOpen);
        ar.Gap();
        DrawRoles(ar, lineup.Roles);
        DrawLineupCounts(ar, lineup.Counts);
        DrawAllows(ar, lineup.Allow);
        ar.Divider();
        DrawLineupCharacters(ar, lineup.Characters);
    }

    /// <summary>
    /// The invitation link, for a player who may manage members in this team and for nobody else.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The button exists only when the server listed <c>manage_members</c> for this team. Without the list it
    /// does not exist either: offering an action and letting most members meet a 403 is the design this
    /// replaced, and reading the right from some other field happening to be present is the guess it
    /// replaced.
    /// </para>
    /// <para>
    /// The link is shown once and copied on request. Copying confirms in the player's own chat log without
    /// the link in the line, because the chat log ends up in log files and screenshots. Nothing is typed
    /// into the game's chat input.
    /// </para>
    /// </remarks>
    private void DrawInvite(ArFrame ar, TeamSummary team)
    {
        if (!team.Can(TeamCapability.ManageMembers))
        {
            return;
        }

        if (!_inviteOpen)
        {
            if (ar.Button($"{T(LocKeys.TeamsInviteButton)}##invite", ButtonKind.Tonal))
            {
                _inviteOpen = true;
                _inviteError = null;
            }

            ar.Gap();
            return;
        }

        using (ar.Card(T(LocKeys.TeamsInviteButton)))
        {
            if (_inviteLink is { } link)
            {
                ar.Caption(T(LocKeys.TeamsInviteCreated));
                if (ar.CopyField("##invitecopy", link))
                {
                    _ownChatNotice(T(LocKeys.TeamsInviteCopied));
                }
            }
            else
            {
                ImGui.PushItemWidth(ar.Px(150f));
                ImGui.BeginGroup();
                if (ar.NumberField($"{T(LocKeys.TeamsInviteUses)}##inviteuses", ref _inviteUses, InviteRequest.MinUses, InviteRequest.MaxUsesLimit))
                {
                    _inviteUses = Math.Clamp(_inviteUses, InviteRequest.MinUses, InviteRequest.MaxUsesLimit);
                }

                ImGui.EndGroup();
                ImGui.SameLine();
                ImGui.BeginGroup();
                if (ar.NumberField($"{T(LocKeys.TeamsInviteDays)}##invitedays", ref _inviteDays, InviteRequest.MinDays, InviteRequest.MaxDays))
                {
                    _inviteDays = Math.Clamp(_inviteDays, InviteRequest.MinDays, InviteRequest.MaxDays);
                }

                ImGui.EndGroup();
                ImGui.PopItemWidth();

                if (ar.Button($"{T(LocKeys.TeamsInviteCreate)}##invitecreate", ButtonKind.Fill, enabled: !_inviteBusy))
                {
                    CreateInvite(team.Id);
                }

                ImGui.SameLine();
            }

            if (ar.Button($"{T(LocKeys.TeamsInviteClose)}##inviteclose", ButtonKind.Text))
            {
                CloseInvite();
            }

            if (_inviteBusy)
            {
                ar.Caption(T(LocKeys.TeamsWorking));
            }
            else if (_inviteError is { } error)
            {
                Error(ar, error);
            }
        }

        ar.Gap();
    }

    private void CreateInvite(long teamId)
    {
        _inviteBusy = true;
        _inviteError = null;
        var request = InviteRequest.Link(_inviteUses, _inviteDays);
        _ = Task.Run(async () =>
        {
            try
            {
                var res = await _teams.CreateInviteAsync(teamId, request, CancellationToken.None).ConfigureAwait(false);
                if (res.IsSuccess && res.Value?.Link is { Length: > 0 } link)
                {
                    _inviteLink = link;
                }
                else
                {
                    // Status, endpoint and request id only. Never the body: on success it is the secret.
                    _log.Warning($"Invite failed: {res.Error?.Kind} (HTTP {res.Error?.StatusCode}) {res.Error?.Endpoint} req={res.Error?.RequestId}");
                    _inviteError = TeamErrors.DescribeInvite(res.Error, _localizer);
                }
            }
            catch (Exception ex)
            {
                _log.Error($"Invite failed: {ex.GetType().Name}.");
                _inviteError = T(LocKeys.TeamsErrorGeneric);
            }
            finally
            {
                _inviteBusy = false;
            }
        });
    }

    /// <summary>Closes the panel and lets go of the link.</summary>
    private void CloseInvite()
    {
        _inviteOpen = false;
        _inviteLink = null;
        _inviteError = null;
        _inviteUses = InviteRequest.DefaultUses;
        _inviteDays = InviteRequest.DefaultDays;
    }

    /// <summary>The first date in the next 60 days that leaves a position open, with what it leaves open.</summary>
    private void DrawNextOpen(ArFrame ar, TeamSummary team, OpenDate? next)
    {
        if (next is null)
        {
            ar.Badge(T(LocKeys.TeamsLineupNoOpen), BadgeState.Ok);
            return;
        }

        ar.Badge(_localizer.Get(LocKeys.TeamsLineupNextOpen, next.Title ?? string.Empty, LocalDate(next.Date), next.Time ?? string.Empty), BadgeState.Miss);
        ImGui.SameLine();
        if (ar.Button($"{T(LocKeys.TeamsOpenWeb)}##nextopen", ButtonKind.Text) && next.Date is { } date)
        {
            OpenApp($"/teams/{team.Id}/termine?event={next.EventId}&date={date}");
        }

        using var indent = ImRaii.PushIndent();
        foreach (var entry in next.Open ?? [])
        {
            DrawCoverageEntry(ar, entry);
        }
    }

    /// <summary>The places per role as slots, then one line per role: the core against the target, and what the core lacks.</summary>
    private void DrawRoles(ArFrame ar, LineupRoles? roles)
    {
        if (roles is null)
        {
            return;
        }

        if ((roles.Tank?.Target ?? 0) + (roles.Healer?.Target ?? 0) + (roles.Dps?.Target ?? 0) > 0)
        {
            ar.RoleSlots(
                roles.Tank?.Count ?? 0, Math.Max(0, roles.Tank?.Target ?? 0),
                roles.Healer?.Count ?? 0, Math.Max(0, roles.Healer?.Target ?? 0),
                roles.Dps?.Count ?? 0, Math.Max(0, roles.Dps?.Target ?? 0));
        }

        // Three columns by position: the role, the core, the detail.
        var left = ImGui.GetCursorPosX();
        var roleWidth = new[] { LocKeys.TeamsRoleTank, LocKeys.TeamsRoleHealer, LocKeys.TeamsRoleDps }.Max(k => ImGui.CalcTextSize(T(k)).X) + ar.Px(ar.Style.SpaceUnit * 4f);
        var coreWidth = ImGui.CalcTextSize(_localizer.Get(LocKeys.TeamsLineupCoreOfTarget, 88, 88)).X + ar.Px(ar.Style.SpaceUnit * 12f);
        DrawRoleRow(ar, LocKeys.TeamsRoleTank, roles.Tank, left, roleWidth, coreWidth);
        DrawRoleRow(ar, LocKeys.TeamsRoleHealer, roles.Healer, left, roleWidth, coreWidth);
        DrawRoleRow(ar, LocKeys.TeamsRoleDps, roles.Dps, left, roleWidth, coreWidth);
    }

    private void DrawRoleRow(ArFrame ar, string roleKey, LineupRole? role, float left, float roleWidth, float coreWidth)
    {
        if (role is null)
        {
            return;
        }

        // A clock while the core lacks somebody, a tick once it has what it needs, neutral where the team sets
        // no target and there is nothing to measure against.
        var state = role.Target <= 0 ? BadgeState.Neutral : role.Missing > 0 ? BadgeState.Wait : BadgeState.Ok;

        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(T(roleKey));

        ImGui.SameLine(left + roleWidth);
        ar.Badge(role.Target > 0
            ? _localizer.Get(LocKeys.TeamsLineupCoreOfTarget, role.Count, role.Target)
            : _localizer.Get(LocKeys.TeamsLineupCoreNoTarget, role.Count), state, compact: true);

        var parts = new List<string>(3);
        if (role.Jobs is { Count: > 0 } jobs)
        {
            parts.Add(_localizer.Get(LocKeys.TeamsLineupJobs, string.Join(", ", jobs)));
        }

        if (role.Positions is { Count: > 0 } positions)
        {
            parts.Add(_localizer.Get(LocKeys.TeamsLineupPositions, string.Join(", ", positions.Select(p => $"{p.Position} {p.Job}"))));
        }

        // "Missing from the core", never just "missing": a substitute may play the very job named here,
        // and the same job listed as missing directly above a character who plays it reads as a fault.
        if (role.NotPresent is { Count: > 0 } absent)
        {
            parts.Add(_localizer.Get(LocKeys.TeamsLineupNotPresent, string.Join(", ", absent)));
        }

        if (parts.Count > 0)
        {
            ImGui.SameLine(left + roleWidth + coreWidth);
            ar.Paragraph(string.Join(" · ", parts));
        }
    }

    /// <summary>Head counts on one line; the ones that are zero and say nothing are left out.</summary>
    private void DrawLineupCounts(ArFrame ar, LineupCounts? counts)
    {
        if (counts is null)
        {
            return;
        }

        var parts = new List<string>(5)
        {
            Count(counts.Members, LocKeys.TeamsLineupMembersOne, LocKeys.TeamsLineupMembersMany),
            Count(counts.Core, LocKeys.TeamsLineupCoreCountOne, LocKeys.TeamsLineupCoreCountMany),
            Count(counts.Substitutes, LocKeys.TeamsLineupSubsOne, LocKeys.TeamsLineupSubsMany),
        };

        if (counts.SharingNothing > 0)
        {
            parts.Add(Count(counts.SharingNothing, LocKeys.TeamsLineupSharingNothingOne, LocKeys.TeamsLineupSharingNothingMany));
        }

        // Shown because the server sent it, and read as nothing more. Its presence happens to follow the
        // right to manage members, but a right is not inferred from a field that is there or not: the team's
        // own capability list is what answers that question.
        if (counts.Pending is > 0 and var pending)
        {
            parts.Add(Count(pending, LocKeys.TeamsLineupPendingOne, LocKeys.TeamsLineupPendingMany));
        }

        ar.Paragraph(string.Join(" · ", parts), ar.Style.TextMuted);
    }

    private void DrawAllows(ArFrame ar, LineupAllow? allow)
    {
        if (allow is null || (!allow.Blu && !allow.Bst))
        {
            return;
        }

        var jobs = new List<string>(2);
        if (allow.Blu)
        {
            jobs.Add(T(LocKeys.TeamsJobBlu));
        }

        if (allow.Bst)
        {
            jobs.Add(T(LocKeys.TeamsJobBst));
        }

        ar.Paragraph(_localizer.Get(LocKeys.TeamsLineupAllows, string.Join(", ", jobs)), ar.Style.TextMuted);
    }

    /// <summary>Every character and placeholder, in the server's order, with what it is to the team.</summary>
    private void DrawLineupCharacters(ArFrame ar, List<LineupCharacter>? characters)
    {
        if (characters is not { Count: > 0 })
        {
            ar.EmptyState(T(LocKeys.TeamsTabLineup), T(LocKeys.TeamsLineupNoCharacters), FontAwesomeIcon.Users);
            return;
        }

        // In the server's order: no header sorts.
        TableColumn[] columns =
        [
            new(T(LocKeys.TeamsLineupColName), 1.4f) { Sortable = false },
            new(T(LocKeys.TeamsLineupColMember), 1.2f) { Sortable = false },
            new(T(LocKeys.TeamsLineupColPosition), 0.8f) { Sortable = false },
            new(T(LocKeys.TeamsLineupColJobs), 1.4f) { Sortable = false },
            new(T(LocKeys.TeamsLineupColStatus), 1.4f) { Sortable = false },
        ];
        using var table = ar.Table("##lineupchars", columns, ref _lineupSort, ref _lineupAscending);
        foreach (var c in characters)
        {
            // Paused, blocked and set-less characters count for nothing in the line-up above, so they are
            // greyed here: present in the team, absent from its numbers. The status column says why.
            table.Row(false, null, dimmed: c.Paused || c.Blocked || c.SharesNothing);
            table.Cell(c.IsPlaceholder
                ? $"{c.Name} ({T(LocKeys.TeamsLineupPlaceholder)})"
                : c.Name ?? string.Empty);
            table.Cell(c.Member ?? string.Empty);
            table.Cell(c.Position ?? string.Empty);
            DrawJobsCell(ar, table, c.Jobs);
            table.Cell(CharacterStatus(c));
        }
    }

    /// <summary>A character's jobs as icons where the library knows every code, as text otherwise.</summary>
    private static void DrawJobsCell(ArFrame ar, TableScope table, List<string>? jobs)
    {
        if (jobs is not { Count: > 0 })
        {
            table.Cell(string.Empty);
            return;
        }

        var ids = jobs.Select(JobId).ToList();
        if (ids.Exists(id => id is null))
        {
            table.Cell(string.Join(", ", jobs));
            return;
        }

        using (table.CellContent())
        {
            ar.JobIcons([.. ids.Select(id => id!.Value)], 18f, max: 6);
        }
    }

    private string CharacterStatus(LineupCharacter c)
    {
        var parts = new List<string>(4) { T(c.IsCore ? LocKeys.TeamsLineupStatusCore : LocKeys.TeamsLineupStatusSub) };
        if (c.Paused)
        {
            parts.Add(T(LocKeys.TeamsLineupStatusPaused));
        }

        if (c.Blocked)
        {
            parts.Add(T(LocKeys.TeamsLineupStatusBlocked));
        }

        if (c.SharesNothing)
        {
            parts.Add(T(LocKeys.TeamsLineupStatusSharesNothing));
        }

        return string.Join(", ", parts);
    }

    /// <summary>A count in the singular or the plural, never with a bracketed suffix.</summary>
    private string Count(int n, string one, string many) => _localizer.Get(n == 1 ? one : many, n);
}
