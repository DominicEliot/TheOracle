using System.Linq;
using Discord;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Server.Interactions;

namespace TheOracle2.Tests;

[TestClass]
public class EditEmbedTests
{
    private static Embed BuildNpcEmbed()
    {
        return new EmbedBuilder()
            .WithTitle("NPC")
            .AddField("Name", "Kael", true)
            .AddField("First Look", "Weathered", true)
            .AddField("Goal", "Protect the outpost", true)
            .AddField("Descriptor", "Bold", true)
            .AddField("Disposition", "Neutral", true)
            .AddField("Role", "Scout", true)
            .Build();
    }

    [TestMethod]
    public void LargeEmbedUsesPickerThatIncludesFieldsBeyondTheModalLimit()
    {
        var embed = BuildNpcEmbed();
        var smallEmbed = embed.ToEmbedBuilder();
        smallEmbed.Fields.RemoveAt(5);

        Assert.IsTrue(EditEmbedFields.RequiresFieldPicker(embed));
        Assert.IsFalse(EditEmbedFields.RequiresFieldPicker(smallEmbed.Build()));

        var menu = EditEmbedFields.BuildFieldSelectMenu(123456789, embed);
        Assert.AreEqual("edit-embed-field-select:123456789", menu.CustomId);
        Assert.AreEqual(embed.Fields.Count(), menu.Options.Count);
        Assert.AreEqual("5_6", menu.Options.Last().Value);
        Assert.IsTrue(menu.Options.Last().Label.Contains("Role"));
        Assert.AreEqual("Scout", menu.Options.Last().Description);
        Assert.IsTrue(EditEmbedFields.TryParseFieldSelection(menu.Options.Last().Value, out var fieldIndex, out var fieldCount));
        Assert.AreEqual(5, fieldIndex);
        Assert.AreEqual(6, fieldCount);
        Assert.IsFalse(EditEmbedFields.TryParseFieldSelection("5", out _, out _));
    }

    [TestMethod]
    public void EditingRoleBeyondModalLimitUpdatesOnlyThatField()
    {
        var embed = BuildNpcEmbed().ToEmbedBuilder();

        Assert.IsTrue(EditEmbedFields.TryApplyFieldEdit(embed, 5, "Captain"));

        Assert.AreEqual("Captain", embed.Fields[5].Value);
        Assert.AreEqual("Kael", embed.Fields[0].Value);
        Assert.AreEqual("Protect the outpost", embed.Fields[2].Value);
        Assert.AreEqual("Bold", embed.Fields[3].Value);
        Assert.AreEqual(6, embed.Fields.Count);
    }

    [TestMethod]
    public void EditingRoleBeyondModalLimitCanDeleteItAndRejectsMissingFields()
    {
        var embed = BuildNpcEmbed().ToEmbedBuilder();

        Assert.IsTrue(EditEmbedFields.TryApplyFieldEdit(embed, 5, "  "));

        Assert.AreEqual(5, embed.Fields.Count);
        Assert.IsFalse(embed.Fields.Any(f => f.Name == "Role"));
        Assert.IsFalse(EditEmbedFields.TryApplyFieldEdit(embed, 5, "Captain"));
        Assert.IsFalse(EditEmbedFields.TryApplyFieldEdit(embed, -1, "Captain"));
        Assert.AreEqual(5, embed.Fields.Count);
    }

    [TestMethod]
    public void SingleFieldModalIdRoundTripsAndSmallEmbedModalEditsStillWork()
    {
        var modal = EditEmbedFields.BuildFieldEditModal(987654321, 5, 6, "Role", "Scout");
        Assert.AreEqual("edit-embed-field:987654321_5_6", modal.CustomId);

        Assert.IsTrue(EditEmbedFields.TryParseFieldEditId("987654321_5_6", out var messageId, out var fieldIndex, out var fieldCount));
        Assert.AreEqual(987654321UL, messageId);
        Assert.AreEqual(5, fieldIndex);
        Assert.AreEqual(6, fieldCount);
        Assert.IsFalse(EditEmbedFields.TryParseFieldEditId("not-a-field", out _, out _, out _));
        Assert.IsFalse(EditEmbedFields.TryParseFieldEditId("987654321_-1_6", out _, out _, out _));

        var smallEmbed = BuildNpcEmbed().ToEmbedBuilder();
        smallEmbed.Fields.RemoveAt(5);
        EditEmbedFields.ApplyModalEdits(smallEmbed, "Kael", "", "Protect the outpost", "Bold", "Neutral");

        Assert.AreEqual(4, smallEmbed.Fields.Count);
        Assert.AreEqual("Kael", smallEmbed.Fields[0].Value);
        Assert.AreEqual("Protect the outpost", smallEmbed.Fields[1].Value);
        Assert.AreEqual("Bold", smallEmbed.Fields[2].Value);
        Assert.AreEqual("Neutral", smallEmbed.Fields[3].Value);
    }
}
