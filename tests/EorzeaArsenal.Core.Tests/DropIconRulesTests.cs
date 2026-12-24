using EorzeaArsenal.Core;
using Xunit;

namespace EorzeaArsenal.Tests;

/// <summary>Every drop and every gear slot gets one of the game's generic icons, by the server's code or the contract's slot key.</summary>
public sealed class DropIconRulesTests
{
    [Theory]
    [InlineData("Ears", 41u)]
    [InlineData("Neck", 40u)]
    [InlineData("Wrist", 42u)]
    [InlineData("Wrists", 42u)]
    [InlineData("Ring", 43u)]
    [InlineData("RingLeft", 43u)]
    [InlineData("RingRight", 43u)]
    [InlineData("Head", 34u)]
    [InlineData("Body", 35u)]
    [InlineData("Hand", 37u)]
    [InlineData("Hands", 37u)]
    [InlineData("Legs", 36u)]
    [InlineData("feet", 38u)]
    [InlineData("OffHand", 11u)]
    public void A_slot_reads_its_item_category_icon(string slot, uint row) =>
        Assert.Equal(new IconRow(IconSheet.ItemUICategory, row), DropIconRules.ForSlot(slot));

    [Fact]
    public void The_weapon_reads_the_main_arm_and_an_unknown_code_is_no_slot()
    {
        Assert.Equal(new IconRow(IconSheet.ItemSearchCategory, 1), DropIconRules.ForSlot("Weapon"));
        Assert.Null(DropIconRules.ForSlot("mount"));
        Assert.Null(DropIconRules.ForSlot(null));
    }

    [Fact]
    public void Every_drop_kind_gets_an_icon()
    {
        Assert.Equal(new IconRow(IconSheet.ItemUICategory, 41), DropIconRules.ForDrop("slot", "Ears"));
        Assert.Equal(new IconRow(IconSheet.MainCommand, 61), DropIconRules.ForDrop("cosmetic", "mount"));
        Assert.Equal(new IconRow(IconSheet.ItemUICategory, 94), DropIconRules.ForDrop("cosmetic", "roll"));
        Assert.Equal(new IconRow(IconSheet.ItemUICategory, 81), DropIconRules.ForDrop("cosmetic", "minion"));
        Assert.Equal(new IconRow(IconSheet.ItemUICategory, 63), DropIconRules.ForDrop("mat", "mat_acc"));
        Assert.Equal(new IconRow(IconSheet.ItemUICategory, 61), DropIconRules.ForDrop("cosmetic", "something_new"));
        Assert.Equal(new IconRow(IconSheet.ItemUICategory, 61), DropIconRules.ForDrop(null, null));
    }
}
