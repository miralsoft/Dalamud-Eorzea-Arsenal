using System.Text.Json;
using EorzeaArsenal.Model;
using EorzeaArsenal.Serialization;
using Xunit;

namespace EorzeaArsenal.Tests;

/// <summary>The drops of the team's content sheet read by name (<c>content-drop-labels</c>), the code only as a fallback.</summary>
public sealed class ContentDropLabelTests
{
    [Fact]
    public void A_drop_reads_by_its_label_in_the_language_and_by_its_code_from_an_older_server()
    {
        const string json = """
        [ { "kind": "slot", "value": "Ears", "label": { "de": "Ohrringe", "en": "Earrings" } },
          { "kind": "mat", "value": "mat_acc", "item_id": 49759, "label": { "de": "Blitzimprägnierte Glasur", "en": "Thundersteeping Glaze" } },
          { "kind": "cosmetic", "value": "mount" },
          { "kind": "cosmetic", "value": "roll", "label": { "en": "Orchestrion roll" } } ]
        """;
        var drops = JsonSerializer.Deserialize<List<DropEntry>>(json, EorzeaJson.Options)!;

        Assert.Equal("Ohrringe", drops[0].Text(german: true));
        Assert.Equal("Earrings", drops[0].Text(german: false));
        Assert.Equal("Blitzimprägnierte Glasur", drops[1].Text(german: true));
        Assert.Equal(49759, drops[1].ItemId);
        Assert.Equal("mount", drops[2].Text(german: true));
        Assert.Equal("Orchestrion roll", drops[3].Text(german: true));
    }
}
