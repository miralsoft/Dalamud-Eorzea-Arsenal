using System.Text.Json;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;
using EorzeaArsenal.Serialization;
using EorzeaArsenal.Tests.TestSupport;
using Xunit;

namespace EorzeaArsenal.Tests;

/// <summary>The goals to read of server 1.5 (<c>goals-progress</c>), held to <c>contract-goals.md</c>.</summary>
public sealed class GoalsServiceTests
{
    // The contract's example, plus a done goal and one held but not used, in the server's own shape.
    private const string MineJson = """
        { "data": {
            "character_id": "1234",
            "goals": [
              { "id": 17, "item": { "id": 44505, "name": "Pfeife", "ilvl": 1 }, "area": "mount",
                "qty": 1, "held": 0, "shared": true, "learnable": true, "learned": false, "unused": false,
                "done": null,
                "progress": { "kind": "trade", "cost": [
                  { "id": 46720, "name": "Ritterinnen-Totem", "count": 99, "need": 99, "have": 37, "missing": 62 } ] },
                "created_at": "2026-11-27 20:00:00" },
              { "id": 16, "item": { "id": 52034, "name": "Zero-Karte", "ilvl": null }, "area": "card",
                "qty": 1, "held": 0, "shared": false, "learnable": true, "learned": true, "unused": false,
                "done": { "by": "learned", "at": "2026-11-27 22:34:41" }, "progress": null, "created_at": "…" },
              { "id": 15, "item": { "id": 6001, "name": "Horn" }, "area": "mount",
                "qty": 1, "held": 1, "shared": false, "learnable": true, "learned": false, "unused": true,
                "done": null, "progress": null, "created_at": "…", "something_new": 1 } ],
            "plan": [ { "id": 46720, "name": "Ritterinnen-Totem", "need": 99, "have": 37, "missing": 62, "goals": ["Pfeife"] } ]
        } }
        """;

    private const string TeamJson = """
        { "data": { "team_id": "7", "items": [
            { "item": { "id": 44505, "name": "Pfeife" }, "area": "mount",
              "way": { "kind": "trade", "cost": [ { "id": 46720, "name": "Ritterinnen-Totem", "count": 99 } ] },
              "wanted": [
                { "character": "Sanaka Sundream", "member": "Sanaka", "qty": 1, "done": null, "held": 0, "unused": false,
                  "cost_have": [ { "id": 46720, "have": 37 } ] },
                { "character": "Other", "member": "Other", "qty": 1, "done": { "by": "hand", "at": null }, "held": 0,
                  "unused": false, "cost_have": [ { "id": 46720, "have": 0 } ] } ] },
            { "item": { "id": 9001, "name": "Karte" }, "area": "card", "way": null, "wanted": [] } ] } }
        """;

    [Fact]
    public void The_goals_answer_reads_as_the_server_sends_it()
    {
        var mine = JsonSerializer.Deserialize<MyGoalsResponse>(MineJson, EorzeaJson.Options)!.Data!;

        Assert.Equal("1234", mine.CharacterId);
        Assert.Equal(3, mine.Goals.Count);

        var open = mine.Goals[0];
        Assert.Equal(44505, open.Item!.Id);
        Assert.Equal("mount", open.Area);
        Assert.Empty(open.Teams);
        Assert.Empty(mine.TeamGoals);
        Assert.Null(open.Done);
        var cost = Assert.Single(open.Progress!.Cost);
        Assert.Equal((99, 99, 37, 62), (cost.Count, cost.Need, cost.Have, cost.Missing));

        Assert.Equal("learned", mine.Goals[1].Done!.By);
        Assert.Null(mine.Goals[1].Item!.Ilvl);
        Assert.Null(mine.Goals[1].Progress);
        Assert.True(mine.Goals[2].Unused);

        var row = Assert.Single(mine.Plan);
        Assert.Equal(62, row.Missing);
        Assert.Equal(["Pfeife"], row.Goals);
    }

    [Fact]
    public void The_team_answer_reads_as_the_server_sends_it()
    {
        var team = JsonSerializer.Deserialize<SharedGoalsResponse>(TeamJson, EorzeaJson.Options)!.Data!;

        Assert.Equal("7", team.TeamId);
        var first = team.Items[0];
        Assert.Equal(99, Assert.Single(first.Way!.Cost).Count);
        Assert.Equal(2, first.Wanted.Count);
        Assert.Equal(37, Assert.Single(first.Wanted[0].CostHave).Have);
        Assert.Equal("hand", first.Wanted[1].Done!.By);
        Assert.Null(team.Items[1].Way);
    }

    [Fact]
    public async Task A_read_asks_for_the_character_and_language_and_waits_for_the_next_reason()
    {
        var api = new FakeApiClient
        {
            MyGoalsResult = ApiResult<MyGoalsResponse>.Ok(JsonSerializer.Deserialize<MyGoalsResponse>(MineJson, EorzeaJson.Options)!),
        };
        var service = Service(api);

        Assert.True(service.NeedsRead("de", "cid"));
        await service.RefreshAsync("de", "cid", CancellationToken.None);

        Assert.Equal([("cid", "de")], api.MyGoalsReads);
        Assert.Equal(3, service.Mine!.Goals.Count);
        Assert.False(service.NeedsRead("de", "cid"));

        // Another language or character, or a sync, is a reason to read again; time alone is not.
        Assert.True(service.NeedsRead("en", "cid"));
        Assert.True(service.NeedsRead("de", "other"));
        service.Invalidate();
        Assert.True(service.NeedsRead("de", "cid"));
    }

    [Fact]
    public async Task A_failed_read_keeps_what_was_shown_and_names_the_error()
    {
        var api = new FakeApiClient();
        var service = Service(api);
        await service.RefreshAsync("de", "cid", CancellationToken.None);
        Assert.NotNull(service.Mine);

        api.MyGoalsResult = ApiResult<MyGoalsResponse>.Fail(new ApiError { Kind = ApiErrorKind.NotFound, StatusCode = 404, Message = "x" });
        service.Invalidate();
        await service.RefreshAsync("de", "cid", CancellationToken.None);

        Assert.Equal(ApiErrorKind.NotFound, service.LastError?.Kind);
        Assert.NotNull(service.Mine);

        service.Forget();
        Assert.Null(service.Mine);
        Assert.Null(service.LastError);
    }

    [Fact]
    public async Task The_menu_offers_remove_for_a_goal_add_for_the_rest_and_nothing_before_a_read_or_once_learned()
    {
        var api = new FakeApiClient
        {
            MyGoalsResult = ApiResult<MyGoalsResponse>.Ok(JsonSerializer.Deserialize<MyGoalsResponse>(MineJson, EorzeaJson.Options)!),
        };
        var service = Service(api);
        Assert.Empty(service.ChoicesFor(44505, Facts(), learnOrCollect: true));

        await service.RefreshAsync("de", "cid", CancellationToken.None);

        // A goal offers "remove" wherever it is clicked, the player's own bags included.
        var remove = Assert.Single(service.ChoicesFor(44505, Facts(ownStorage: true), learnOrCollect: true));
        Assert.Equal(GoalMenuAction.Remove, remove.Action);
        Assert.Equal(17, remove.Goal!.Id);

        // A done goal is still a goal: it can be removed.
        Assert.Equal(GoalMenuAction.Remove, Assert.Single(service.ChoicesFor(52034, Facts(unlockable: true, learned: true), learnOrCollect: true)).Action);
        Assert.Empty(api.MyGoalsReads.Skip(1));
    }

    [Fact]
    public async Task A_quantity_goes_with_the_goal_and_one_is_left_to_the_website()
    {
        var api = new FakeApiClient();
        var service = Service(api);

        await service.AddAsync(46720, 99, false, "de", "cid", CancellationToken.None);
        await service.AddAsync(44505, null, false, "de", "cid", CancellationToken.None);

        using var withQty = JsonDocument.Parse(JsonSerializer.Serialize(api.GoalsAdded[0], EorzeaJson.Options));
        Assert.Equal(99, withQty.RootElement.GetProperty("qty").GetInt64());
        using var without = JsonDocument.Parse(JsonSerializer.Serialize(api.GoalsAdded[1], EorzeaJson.Options));
        Assert.False(without.RootElement.TryGetProperty("qty", out _));
    }

    [Fact]
    public async Task A_goal_to_collect_says_so_and_one_to_learn_sends_no_purpose()
    {
        var api = new FakeApiClient();
        var service = Service(api);

        await service.AddAsync(6001, 3, true, "de", "cid", CancellationToken.None);
        await service.AddAsync(6002, null, false, "de", "cid", CancellationToken.None);

        using var collect = JsonDocument.Parse(JsonSerializer.Serialize(api.GoalsAdded[0], EorzeaJson.Options));
        Assert.Equal("collect", collect.RootElement.GetProperty("purpose").GetString());
        Assert.Equal(3, collect.RootElement.GetProperty("qty").GetInt64());
        using var learn = JsonDocument.Parse(JsonSerializer.Serialize(api.GoalsAdded[1], EorzeaJson.Options));
        Assert.False(learn.RootElement.TryGetProperty("purpose", out _));
    }

    // unlockable, learned, sellable, stacks, own storage, learn-or-collect offered -> the entries offered
    [Theory]
    [InlineData(false, false, false, false, false, true, "Add")]                       // a single thing in a shop
    [InlineData(false, false, true, false, true, true, "")]                            // a single thing in one's own bags: held
    [InlineData(false, false, true, true, true, true, "AddWithQuantity")]              // totems, dyes: collect more, say how many
    [InlineData(false, false, true, true, false, true, "AddWithQuantity")]
    [InlineData(true, false, true, false, false, true, "Add,AddToCollect")]            // a mount whistle in a shop: learn or collect
    [InlineData(true, false, false, false, false, true, "Add")]                        // not sellable: only to learn
    [InlineData(true, false, true, false, true, true, "AddToCollect")]                 // held in the bags, not learned: use it, or collect more
    [InlineData(true, true, true, false, false, true, "AddToCollect")]                 // learned and sellable: only to collect
    [InlineData(true, true, false, false, false, true, "")]                            // learned, not sellable: nothing more to get
    [InlineData(true, false, true, false, false, false, "Add")]                        // an older server: no purpose, learn only
    [InlineData(true, true, true, false, false, false, "")]                            // an older server: learned is never a goal
    [InlineData(true, false, true, true, true, false, "")]                             // an older server: an unlock held in the bags
    public async Task The_menu_adds_only_what_is_still_to_get(
        bool unlockable, bool learned, bool sellable, bool stacks, bool ownStorage, bool learnOrCollect, string expected)
    {
        var service = Service(new FakeApiClient());
        await service.RefreshAsync("de", "cid", CancellationToken.None);

        var choices = service.ChoicesFor(12345, new GoalItemFacts(unlockable, learned, sellable, stacks, ownStorage), learnOrCollect);

        Assert.Equal(expected, string.Join(",", choices.Select(c => c.Action)));
    }

    [Fact]
    public void A_goal_in_its_tooltip_says_so_with_each_cost_and_a_cost_names_the_goals_it_serves()
    {
        var mine = JsonSerializer.Deserialize<MyGoalsResponse>(MineJson, EorzeaJson.Options)!.Data!;
        var de = new Localizer(Localizer.German);

        var goal = GoalHints.For(mine, 44505, de);
        Assert.Equal(
            [("Als Ziel gesetzt", GoalHintTone.Plain), ("37 von 99 Ritterinnen-Totem, 62 fehlen", GoalHintTone.Missing)],
            goal.Select(l => (l.Text, l.Tone)));

        var totem = GoalHints.For(mine, 46720, de);
        Assert.Equal(
            [("Gebraucht für: Pfeife", GoalHintTone.Plain), ("37 von 99, 62 fehlen", GoalHintTone.Missing)],
            totem.Select(l => (l.Text, l.Tone)));

        Assert.Equal(("Ziel erledigt · Gelernt", GoalHintTone.Good), GoalHints.For(mine, 52034, de).Select(l => (l.Text, l.Tone)).Single());
        Assert.Equal("Im Besitz, noch nicht benutzt", GoalHints.For(mine, 6001, de)[1].Text);
        Assert.Empty(GoalHints.For(mine, 12345, de));
        Assert.Empty(GoalHints.For(null, 44505, de));
    }

    private static GoalItemFacts Facts(bool unlockable = false, bool learned = false, bool ownStorage = false) =>
        new(unlockable, learned, Sellable: false, Stacks: false, ownStorage);

    [Fact]
    public async Task Adding_and_removing_send_the_character_and_take_the_answer_as_the_new_state()
    {
        var api = new FakeApiClient
        {
            GoalWriteResult = ApiResult<MyGoalsResponse>.Ok(JsonSerializer.Deserialize<MyGoalsResponse>(MineJson, EorzeaJson.Options)!),
        };
        var service = Service(api);

        Assert.Null(await service.AddAsync(44505, null, false, "de", "cid", CancellationToken.None));
        var added = Assert.Single(api.GoalsAdded);
        Assert.Equal(("cid", 44505L), (added.Character.CidHash, added.ItemId));
        Assert.Equal(3, service.Mine!.Goals.Count);
        Assert.False(service.NeedsRead("de", "cid"));

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(added, EorzeaJson.Options));
        Assert.Equal("cid", json.RootElement.GetProperty("character").GetProperty("cid_hash").GetString());
        Assert.Equal(44505, json.RootElement.GetProperty("item_id").GetInt64());

        Assert.Null(await service.RemoveAsync(17, "de", "cid", CancellationToken.None));
        Assert.Equal([17L], api.GoalsRemoved);

        api.GoalWriteResult = ApiResult<MyGoalsResponse>.Fail(new ApiError { Kind = ApiErrorKind.Conflict, StatusCode = 409, Message = "Learned already" });
        Assert.Equal(ApiErrorKind.Conflict, (await service.AddAsync(6001, null, false, "de", "cid", CancellationToken.None))?.Kind);
        Assert.Equal(3, service.Mine!.Goals.Count);
    }

    [Theory]
    [InlineData("mount", true, "/ziele/reittiere")]
    [InlineData("mount", false, "/goals/mounts")]
    [InlineData("minion", true, "/ziele/begleiter")]
    [InlineData("card", false, "/goals/triple-triad")]
    [InlineData("other", true, "/ziele/sonstiges")]
    [InlineData("glam", false, "/goals/glam")]
    [InlineData("unlock", true, "/ziele/weiteres-lernbares")]
    [InlineData("unlock", false, "/goals/more-to-learn")]
    [InlineData("exchange", true, "/ziele/tauschmittel")]
    [InlineData("exchange", false, "/goals/exchange-items")]
    [InlineData(null, true, "/ziele")]
    [InlineData("unknown", false, "/goals")]
    public void The_links_follow_the_website(string? area, bool german, string expected) =>
        Assert.Equal(expected, GoalLinks.Path(area, german));

    [Fact]
    public void An_exchange_goal_reads_what_it_buys()
    {
        const string json = """
            { "data": { "character_id": "1", "goals": [
              { "id": 5, "item": { "id": 45691, "name": "Totem" }, "area": "exchange", "qty": 99, "held": 12,
                "buys": { "total": 8, "items": [ { "id": 44505, "name": "Flügel" }, { "id": 44506, "name": "Pferd" }, { "id": 44507, "name": "Waffe" } ] } },
              { "id": 6, "item": { "id": 5729, "name": "Farbe" }, "area": "other", "qty": 3, "buys": null } ], "plan": [] } }
            """;
        var goals = JsonSerializer.Deserialize<MyGoalsResponse>(json, EorzeaJson.Options)!.Data!.Goals;

        Assert.Equal("exchange", goals[0].Area);
        Assert.Equal(8, goals[0].Buys!.Total);
        Assert.Equal(["Flügel", "Pferd", "Waffe"], goals[0].Buys!.Items.Select(i => i.Name));
        Assert.Null(goals[1].Buys);
    }

    [Theory]
    [InlineData(3, true, "Tauschbar gegen: A, B, C")]
    [InlineData(4, true, "Tauschbar gegen: A, B, C und einen weiteren Gegenstand")]
    [InlineData(1205, true, "Tauschbar gegen: A, B, C und 1.202 weitere Gegenstände")]
    [InlineData(4, false, "Exchanged for: A, B, C and one more item")]
    [InlineData(9, false, "Exchanged for: A, B, C and 6 more items")]
    public void What_an_exchange_item_buys_is_one_line(int total, bool german, string expected)
    {
        var localizer = new Localizer(german ? Localizer.German : Localizer.English);
        var buys = new GoalBuys { Total = total, Items = [new() { Id = 1, Name = "A" }, new() { Id = 2, Name = "B" }, new() { Id = 3, Name = "C" }] };

        Assert.Equal(expected, GoalBuysText.Line(buys, localizer));
    }

    [Fact]
    public void Without_anything_named_there_is_no_line()
    {
        var localizer = new Localizer(Localizer.German);

        Assert.Null(GoalBuysText.Line(null, localizer));
        Assert.Null(GoalBuysText.Line(new GoalBuys { Total = 4 }, localizer));
        Assert.Null(GoalBuysText.Line(new GoalBuys { Total = 1, Items = [new() { Id = 1, Name = " " }] }, localizer));
    }

    [Fact]
    public async Task Removing_the_done_goals_sends_the_character_and_takes_the_goals_left()
    {
        const string answer = """{ "data": { "character_id": "1234", "goals": [ { "id": 3 } ], "removed": 2 } }""";
        var api = new FakeApiClient
        {
            GoalWriteResult = ApiResult<MyGoalsResponse>.Ok(JsonSerializer.Deserialize<MyGoalsResponse>(answer, EorzeaJson.Options)!),
        };
        var service = Service(api);

        var (error, removed) = await service.ClearDoneAsync("de", "cid", CancellationToken.None);

        Assert.Null(error);
        Assert.Equal(2, removed);
        Assert.Equal("cid", api.DoneCleared.Single().Character.CidHash);
        Assert.Equal(3, service.Mine!.Goals.Single().Id);

        // No area: every done goal goes, and the body says nothing about one.
        using var body = JsonDocument.Parse(JsonSerializer.Serialize(api.DoneCleared.Single(), EorzeaJson.Options));
        Assert.False(body.RootElement.TryGetProperty("area", out _));
    }

    [Fact]
    public void Only_done_goals_are_counted_for_the_question()
    {
        var mine = new MyGoals { Goals = [new Goal { Id = 1, Done = new GoalDone { By = "held" } }, new Goal { Id = 2 }, new Goal { Id = 3, Done = new GoalDone { By = "hand" } }] };

        Assert.Equal(2, GoalsService.DoneCount(mine));
    }

    [Fact]
    public void An_error_text_is_taken_in_the_readers_language_with_english_and_detail_behind()
    {
        var both = new ApiError { Kind = ApiErrorKind.BadRequest, Message = "Bad Request", Detail = "raw", TextDe = "Deutsch", TextEn = "English" };
        var englishOnly = new ApiError { Kind = ApiErrorKind.BadRequest, Message = "Bad Request", Detail = "raw", TextEn = "English" };
        var detailOnly = new ApiError { Kind = ApiErrorKind.BadRequest, Message = "Bad Request", Detail = "raw" };
        var nothing = new ApiError { Kind = ApiErrorKind.BadRequest, Message = "Bad Request" };

        Assert.Equal("Deutsch", both.Readable("de"));
        Assert.Equal("English", both.Readable("en"));
        Assert.Equal("English", englishOnly.Readable("de"));
        Assert.Equal("raw", detailOnly.Readable("de"));
        Assert.Null(nothing.Readable("de"));
    }

    [Theory]
    [InlineData("""{ "detail": "d", "message": { "de": "Satz", "en": "Sentence" } }""", "Satz", "Sentence")]
    [InlineData("""{ "detail": "d", "message": "plain" }""", null, null)]
    [InlineData("""{ "detail": "d" }""", null, null)]
    public void The_message_of_an_error_body_is_read_per_language_and_never_breaks_the_rest(string json, string? de, string? en)
    {
        var problem = JsonSerializer.Deserialize<ProblemDetails>(json, EorzeaJson.Options)!;

        Assert.Equal("d", problem.Detail);
        Assert.Equal(de, problem.TextIn("de"));
        Assert.Equal(en, problem.TextIn("en"));
    }

    private static GoalsService Service(FakeApiClient api)
    {
        var tokens = new InMemoryTokenStore();
        tokens.SetApiKey("ea_test_key");
        return new GoalsService(api, tokens, new StubSettings("https://dev.example.test/api/v1"));
    }

    private sealed class StubSettings(string baseUrl) : IApiSettings
    {
        public string BaseUrl { get; } = baseUrl;
    }
}
