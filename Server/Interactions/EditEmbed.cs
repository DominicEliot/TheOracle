using System.Text.RegularExpressions;
using Discord.Interactions;
using Discord.Rest;
using Discord.WebSocket;
using Microsoft.Extensions.Caching.Memory;
using Server.DiscordServer;
using TheOracle2.GameObjects;

namespace Server.Interactions;

public class EditEmbed : InteractionModuleBase<SocketInteractionContext<SocketMessageCommand>>
{
    [MessageCommand("Edit Embed")]
    public async Task EditEmbedCommand(IMessage msg)
    {
        if (msg is not IUserMessage usrMsg) return;

        var embed = usrMsg.Embeds?.FirstOrDefault();
        if (embed == null || usrMsg.Author.Id != Context.Client.CurrentUser.Id)
        {
            await RespondAsync($"That message cannot be edited", ephemeral: true).ConfigureAwait(false);
            return;
        }

        int fieldCount = 0;

        var modal = new ModalBuilder().WithTitle($"Edit embed - {embed.Title}").WithCustomId($"edit-embed-main:{usrMsg.Id}");
        modal.AddTextInput("Embed Title", GenericInputModal.GetGenericIdWord(fieldCount), TextInputStyle.Short, value: embed.Title, required: false, maxLength: EmbedBuilder.MaxTitleLength);
        modal.AddTextInput("Description", GenericInputModal.GetGenericIdWord(++fieldCount), TextInputStyle.Paragraph, value: embed.Description, required: false, maxLength: 4000);
        modal.AddTextInput("Image Url", GenericInputModal.GetGenericIdWord(++fieldCount), TextInputStyle.Short, value: embed.Thumbnail?.Url, required: false);
        modal.AddTextInput("Author Field", GenericInputModal.GetGenericIdWord(++fieldCount), TextInputStyle.Short, value: embed.Author?.Name, required: false);
        modal.AddTextInput("Footer", GenericInputModal.GetGenericIdWord(++fieldCount), TextInputStyle.Paragraph, value: embed.Footer?.Text, required: false, placeholder: "markdown isn't supported in the footer", maxLength: EmbedFooterBuilder.MaxFooterTextLength);

        await RespondWithModalAsync(modal.Build());
    }

    [MessageCommand("Edit Embed - Fields")]
    public async Task EditEmbedFieldsCommand(IMessage msg)
    {
        if (msg is not IUserMessage usrMsg) return;

        var embed = usrMsg.Embeds?.FirstOrDefault();
        if (embed == null || usrMsg.Author.Id != Context.Client.CurrentUser.Id)
        {
            await RespondAsync($"That message cannot be edited", ephemeral: true).ConfigureAwait(false);
            return;
        }

        if (EditEmbedFields.RequiresFieldPicker(embed))
        {
            var picker = new ComponentBuilder()
                .WithSelectMenu(EditEmbedFields.BuildFieldSelectMenu(usrMsg.Id, embed))
                .Build();

            await RespondAsync(
                $"This embed has more than {ModalComponentBuilder.MaxActionRowCount} fields. Choose a field to edit:",
                components: picker,
                ephemeral: true).ConfigureAwait(false);
            return;
        }

        int fieldCount = 0;

        var modal = new ModalBuilder().WithTitle($"Edit embed - {embed.Title}").WithCustomId($"edit-embed-fields:{usrMsg.Id}");

        foreach (var field in embed.Fields)
        {
            if (fieldCount >= ModalComponentBuilder.MaxActionRowCount) continue;

            var fieldData = new ModalFieldData(field.Name, fieldCount, field.Value, embed.Fields.IndexOf(field), "warning: emptying this field will cause the field to be deleted.");
            fieldCount++;

            modal.AddTextInput(fieldData.Build());
        }

        //TODO: This is to let the player add a field, but it's not working because of some index misalignment.
        //if (fieldList.Count <= ModalComponentBuilder.MaxActionRowCount - 2)
        //{
        //    var titleField = new ModalFieldData("New Field Title", fieldCount, null, null);
        //    fieldCount++;
        //    modal.AddTextInput(titleField.Build());
        //    fieldList.Add(titleField);

        //    var data = new ModalFieldData("New Field Value", fieldCount, null, null);
        //    modal.AddTextInput(data.Build());
        //    fieldList.Add(data);
        //}

        await RespondWithModalAsync(modal.Build());
    }
}

public class EditEmbedComponents : InteractionModuleBase
{
    [ModalInteraction("edit-embed-main:*")]
    public async Task ModalResponseMain(ulong messageId, GenericInputModal<string, string, string, string, string> modal)
    {
        var downloadedMsg = await Context.Channel.GetMessageAsync(messageId).ConfigureAwait(false);
        if (downloadedMsg is RestUserMessage restMsg)
        {

        }
        //Sometimes the message is a RestUserMessage?
        if (downloadedMsg is not IUserMessage message)
        {
            Serilog.Log.Information($"Couldn't edit embed because the message was a {downloadedMsg.GetType().FullName}");
            return;
        }

        var embed = message.Embeds.FirstOrDefault().ToEmbedBuilder();

        embed.WithTitle(modal.First);
        embed.WithDescription(!String.IsNullOrWhiteSpace(modal.Second) ? modal.Second : null);
        embed.WithThumbnailUrl(!String.IsNullOrWhiteSpace(modal.Third) ? modal.Third : null);
        embed.WithAuthor(!String.IsNullOrWhiteSpace(modal.Fourth) ? modal.Fourth : null);
        embed.WithFooter(!String.IsNullOrWhiteSpace(modal.Fifth) ? modal.Fifth : null);

        await message.ModifyAsync(msg => msg.Embed = embed.Build());
        await RespondAsync("Embed updated. You can safely dimiss this message", ephemeral: true);
    }

    [ModalInteraction("edit-embed-fields:*")]
    public async Task ModalResponse(ulong messageId, GenericInputModal<string> modal)
    {
        await EditModalHandler(messageId, modal.First);
    }

    [ModalInteraction("edit-embed-fields:*")]
    public async Task ModalResponse(ulong messageId, GenericInputModal<string, string> modal)
    {
        await EditModalHandler(messageId, modal.First, modal.Second);
    }

    [ModalInteraction("edit-embed-fields:*")]
    public async Task ModalResponse(ulong messageId, GenericInputModal<string, string, string> modal)
    {
        await EditModalHandler(messageId, modal.First, modal.Second, modal.Third);
    }

    [ModalInteraction("edit-embed-fields:*")]
    public async Task ModalResponse(ulong messageId, GenericInputModal<string, string, string, string> modal)
    {
        await EditModalHandler(messageId, modal.First, modal.Second, modal.Third, modal.Fourth);
    }

    [ModalInteraction("edit-embed-fields:*")]
    public async Task ModalResponse(ulong messageId, GenericInputModal<string, string, string, string, string> modal)
    {
        await EditModalHandler(messageId, modal.First, modal.Second, modal.Third, modal.Fourth, modal.Fifth);
    }

    [ModalInteraction("edit-embed-field:*")]
    public async Task ModalResponse(string fieldSelection, GenericInputModal<string> modal)
    {
        if (!EditEmbedFields.TryParseFieldEditId(fieldSelection, out var messageId, out var fieldIndex, out var fieldCount))
        {
            await RespondAsync("That field is no longer valid. Use Edit Embed - Fields again.", ephemeral: true).ConfigureAwait(false);
            return;
        }

        var downloadedMsg = await Context.Channel.GetMessageAsync(messageId).ConfigureAwait(false);
        if (downloadedMsg is not IUserMessage message)
        {
            await RespondAsync("I can't edit that message, try again with a message that was created by the bot", ephemeral: true).ConfigureAwait(false);
            return;
        }

        var embed = message.Embeds.FirstOrDefault()?.ToEmbedBuilder();
        if (embed == null || embed.Fields.Count != fieldCount || !EditEmbedFields.TryApplyFieldEdit(embed, fieldIndex, modal.First))
        {
            await RespondAsync("That field is no longer valid. Use Edit Embed - Fields again.", ephemeral: true).ConfigureAwait(false);
            return;
        }

        await message.ModifyAsync(msg => msg.Embed = embed.Build()).ConfigureAwait(false);
        await RespondAsync("Modal updated", ephemeral: true).ConfigureAwait(false);
    }

    public async Task EditModalHandler(ulong messageId, params string[] values)
    {
        var downloadedMsg = await Context.Channel.GetMessageAsync(messageId);
        if (downloadedMsg is not IUserMessage message)
        {
            await RespondAsync("I can't edit that message, try again with a message that was created by the bot", ephemeral: true);
            return;
        }

        var embed = message.Embeds.FirstOrDefault().ToEmbedBuilder();
        EditEmbedFields.ApplyModalEdits(embed, values);

        await message.ModifyAsync(msg => msg.Embed = embed.Build());

        await RespondAsync("Modal updated", ephemeral: true);
    }
}

public class EditEmbedFieldPicker : InteractionModuleBase<SocketInteractionContext<SocketMessageComponent>>
{
    [ComponentInteraction("edit-embed-field-select:*")]
    public async Task SelectField(ulong messageId, string[] values)
    {
        if (values == null || values.Length == 0 || !EditEmbedFields.TryParseFieldSelection(values[0], out var fieldIndex, out var fieldCount))
        {
            await RespondAsync("That field selection is invalid. Use Edit Embed - Fields again.", ephemeral: true).ConfigureAwait(false);
            return;
        }

        var downloadedMsg = await Context.Channel.GetMessageAsync(messageId).ConfigureAwait(false);
        var embed = (downloadedMsg as IUserMessage)?.Embeds.FirstOrDefault();
        if (embed == null || embed.Fields.Count() != fieldCount || fieldIndex < 0 || fieldIndex >= fieldCount)
        {
            await RespondAsync("That embed changed since the field list was shown. Use Edit Embed - Fields again.", ephemeral: true).ConfigureAwait(false);
            return;
        }

        var field = embed.Fields.ElementAt(fieldIndex);
        var modal = EditEmbedFields.BuildFieldEditModal(messageId, fieldIndex, fieldCount, field.Name, field.Value);
        await RespondWithModalAsync(modal.Build()).ConfigureAwait(false);
    }
}

public static class EditEmbedFields
{
    public const string FieldSelectCustomId = "edit-embed-field-select";
    public const string FieldEditCustomId = "edit-embed-field";
    private const int ModalTitleMaxLength = 45;
    private const int ModalLabelMaxLength = 45;
    private const string DeleteWarning = "warning: emptying this field will cause the field to be deleted.";

    public static bool RequiresFieldPicker(IEmbed embed)
    {
        return embed.Fields.Count() > ModalComponentBuilder.MaxActionRowCount;
    }

    public static SelectMenuBuilder BuildFieldSelectMenu(ulong messageId, IEmbed embed)
    {
        var fieldCount = embed.Fields.Count();
        var menu = new SelectMenuBuilder()
            .WithCustomId($"{FieldSelectCustomId}:{messageId}")
            .WithPlaceholder("Select a field to edit");

        var index = 0;
        foreach (var field in embed.Fields)
        {
            var option = new SelectMenuOptionBuilder()
                .WithLabel(Truncate($"{index + 1}. {field.Name}", SelectMenuOptionBuilder.MaxSelectLabelLength))
                .WithValue($"{index}_{fieldCount}");

            var description = Regex.Replace(field.Value ?? string.Empty, @"\s+", " ").Trim();
            if (description.Length > 0)
            {
                option.WithDescription(Truncate(description, SelectMenuOptionBuilder.MaxDescriptionLength));
            }

            menu.AddOption(option);
            index++;
        }

        return menu;
    }

    public static bool TryParseFieldSelection(string payload, out int fieldIndex, out int fieldCount)
    {
        fieldIndex = -1;
        fieldCount = -1;

        var parts = payload?.Split('_');
        if (parts?.Length != 2) return false;

        return int.TryParse(parts[0], out fieldIndex)
            && int.TryParse(parts[1], out fieldCount)
            && fieldIndex >= 0
            && fieldCount > 0;
    }

    public static ModalBuilder BuildFieldEditModal(ulong messageId, int fieldIndex, int fieldCount, string fieldName, string fieldValue)
    {
        var modal = new ModalBuilder()
            .WithTitle(Truncate($"Edit embed - {fieldName}", ModalTitleMaxLength))
            .WithCustomId(BuildFieldEditId(messageId, fieldIndex, fieldCount));

        var input = new TextInputBuilder()
            .WithCustomId("first")
            .WithLabel(Truncate(fieldName, ModalLabelMaxLength))
            .WithStyle(TextInputStyle.Paragraph)
            .WithPlaceholder(DeleteWarning)
            .WithRequired(false);

        if (!string.IsNullOrEmpty(fieldValue))
        {
            input.WithValue(fieldValue);
        }

        modal.AddTextInput(input);
        return modal;
    }

    public static string BuildFieldEditId(ulong messageId, int fieldIndex, int fieldCount)
    {
        return $"{FieldEditCustomId}:{messageId}_{fieldIndex}_{fieldCount}";
    }

    public static bool TryParseFieldEditId(string payload, out ulong messageId, out int fieldIndex, out int fieldCount)
    {
        messageId = 0;
        fieldIndex = -1;
        fieldCount = -1;

        var parts = payload?.Split('_');
        if (parts?.Length != 3) return false;

        return ulong.TryParse(parts[0], out messageId)
            && int.TryParse(parts[1], out fieldIndex)
            && int.TryParse(parts[2], out fieldCount)
            && fieldIndex >= 0
            && fieldCount > 0;
    }

    public static bool TryApplyFieldEdit(EmbedBuilder embed, int fieldIndex, string? value)
    {
        if (fieldIndex < 0 || fieldIndex >= embed.Fields.Count) return false;

        if (string.IsNullOrWhiteSpace(value))
        {
            embed.Fields.RemoveAt(fieldIndex);
        }
        else
        {
            embed.Fields[fieldIndex].Value = value;
        }

        return true;
    }

    public static void ApplyModalEdits(EmbedBuilder embed, params string[] values)
    {
        for (var i = values.Length - 1; i >= 0; i--)
        {
            TryApplyFieldEdit(embed, i, values[i]);
        }
        //else //TODO: this is the other part of the Add field feature
        //{
        //    if (fieldData.embedIndex < 0
        //        && values.Length >= fieldData.ModalFieldNumber
        //        && !string.IsNullOrWhiteSpace(values[fieldData.ModalFieldNumber])
        //        && !string.IsNullOrWhiteSpace(values[fieldData.ModalFieldNumber + 1]))
        //    {
        //        embed.AddField(values[fieldData.ModalFieldNumber], values[fieldData.ModalFieldNumber + 1]);
        //        break;
        //    }
        //}
    }

    private static string Truncate(string value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxLength) return value ?? string.Empty;
        return value.Substring(0, maxLength);
    }
}

public class ModalFieldData
{
    public ModalFieldData(string fieldName, int modalFieldNumber, string? value, int? embedFieldNumber, string? placeHolder = null)
    {
        FieldName = fieldName;
        ModalFieldNumber = modalFieldNumber;
        Value = value;
        embedIndex = embedFieldNumber ?? -1;
        PlaceHolder = placeHolder;
    }

    public int ModalFieldNumber { get; set; }

    public string FieldName { get; set; }

    public string? Value { get; set; }
    public int embedIndex { get; set; }
    public string? PlaceHolder { get; }

    public TextInputBuilder Build()
    {
        return new TextInputBuilder()
            .WithCustomId(GenericInputModal.GetGenericIdWord(ModalFieldNumber))
            .WithLabel(FieldName)
            .WithValue(Value)
            .WithPlaceholder(PlaceHolder)
            .WithRequired(false)
            ;
    }
}
