using Discord;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Server.GameInterfaces;
using System;
using System.Linq;
using System.Threading.Tasks;
using TheOracle2.GameObjects;

namespace TheOracle2.Tests;

[TestClass]
public class EmoteRepositoryFactoryTests
{
    private const ulong UseExternalEmojisBit = 1UL << 18;

    private static Mock<IInteractionContext> ContextWithGuildAndChannel(IGuild guild, IMessageChannel channel)
    {
        var context = new Mock<IInteractionContext>();
        context.SetupGet(c => c.Guild).Returns(guild);
        context.SetupGet(c => c.Channel).Returns(channel);
        return context;
    }

    private static Mock<IGuild> GuildWithCurrentUser(IGuildUser? user)
    {
        var guild = new Mock<IGuild>();
        guild.Setup(g => g.GetCurrentUserAsync(It.IsAny<CacheMode>(), It.IsAny<RequestOptions>()))
             .ReturnsAsync(user!);
        return guild;
    }

    private static IMessageChannel GuildChannel()
    {
        var channel = new Mock<IMessageChannel>();
        channel.As<IGuildChannel>();
        return channel.Object;
    }

    [TestMethod]
    public async Task UsesExternalEmojisWhenBotHasPermission()
    {
        var external = new Mock<IEmoteRepository>().Object;
        var fallback = new Mock<IEmoteRepository>().Object;
        var bot = new Mock<IGuildUser>();
        bot.Setup(u => u.GetPermissions(It.IsAny<IGuildChannel>()))
           .Returns(new ChannelPermissions(UseExternalEmojisBit));
        var guild = GuildWithCurrentUser(bot.Object);
        var context = ContextWithGuildAndChannel(guild.Object, GuildChannel());

        var repo = await new EmoteRepositoryFactory(external, fallback).GetForContextAsync(context.Object);

        Assert.AreSame(external, repo);
    }

    [TestMethod]
    public async Task UsesFallbackWhenBotLacksPermission()
    {
        var external = new Mock<IEmoteRepository>().Object;
        var fallback = new Mock<IEmoteRepository>().Object;
        var bot = new Mock<IGuildUser>();
        bot.Setup(u => u.GetPermissions(It.IsAny<IGuildChannel>()))
           .Returns(new ChannelPermissions(0));
        var guild = GuildWithCurrentUser(bot.Object);
        var context = ContextWithGuildAndChannel(guild.Object, GuildChannel());

        var repo = await new EmoteRepositoryFactory(external, fallback).GetForContextAsync(context.Object);

        Assert.AreSame(fallback, repo);
    }

    [TestMethod]
    public async Task UsesFallbackInDirectMessages()
    {
        var external = new Mock<IEmoteRepository>().Object;
        var fallback = new Mock<IEmoteRepository>().Object;
        var context = new Mock<IInteractionContext>();
        context.SetupGet(c => c.Guild).Returns((IGuild)null!);
        context.SetupGet(c => c.Channel).Returns(new Mock<IMessageChannel>().Object);

        var repo = await new EmoteRepositoryFactory(external, fallback).GetForContextAsync(context.Object);

        Assert.AreSame(fallback, repo);
    }

    [TestMethod]
    public async Task UsesFallbackWhenChannelIsNotGuildChannel()
    {
        var external = new Mock<IEmoteRepository>().Object;
        var fallback = new Mock<IEmoteRepository>().Object;
        var guild = GuildWithCurrentUser(new Mock<IGuildUser>().Object);
        var context = ContextWithGuildAndChannel(guild.Object, new Mock<IMessageChannel>().Object);

        var repo = await new EmoteRepositoryFactory(external, fallback).GetForContextAsync(context.Object);

        Assert.AreSame(fallback, repo);
    }

    [TestMethod]
    public async Task UsesFallbackWhenCurrentUserIsUnavailable()
    {
        var external = new Mock<IEmoteRepository>().Object;
        var fallback = new Mock<IEmoteRepository>().Object;
        var guild = GuildWithCurrentUser(null);
        var context = ContextWithGuildAndChannel(guild.Object, GuildChannel());

        var repo = await new EmoteRepositoryFactory(external, fallback).GetForContextAsync(context.Object);

        Assert.AreSame(fallback, repo);
    }

    [TestMethod]
    public async Task UsesFallbackWhenPermissionCheckThrows()
    {
        var external = new Mock<IEmoteRepository>().Object;
        var fallback = new Mock<IEmoteRepository>().Object;
        var bot = new Mock<IGuildUser>();
        bot.Setup(u => u.GetPermissions(It.IsAny<IGuildChannel>()))
           .Throws(new InvalidOperationException("permission check failed"));
        var guild = GuildWithCurrentUser(bot.Object);
        var context = ContextWithGuildAndChannel(guild.Object, GuildChannel());

        var repo = await new EmoteRepositoryFactory(external, fallback).GetForContextAsync(context.Object);

        Assert.AreSame(fallback, repo);
    }

    [TestMethod]
    public void FallbackEmoteRepoUsesUnicodeProgressEmojis()
    {
        var repo = new HardCodedEmoteRepo(useExternalEmojis: false);

        Assert.IsInstanceOfType(repo.MarkProgress, typeof(Emoji));
        Assert.AreEqual("☑️", repo.MarkProgress.ToString());
        Assert.IsTrue(repo.ProgressEmotes.All(e => e is Emoji));
        CollectionAssert.AreEqual(
            new[] { "🟦", "🇮", "🇽", "*️⃣", "#️⃣" },
            repo.ProgressEmotes.Select(e => e.ToString()).ToArray());
    }

    [TestMethod]
    public void DefaultEmoteRepoUsesExternalProgressEmojis()
    {
        var repo = new HardCodedEmoteRepo();

        Assert.IsInstanceOfType(repo.MarkProgress, typeof(Emote));
        Assert.IsTrue(repo.ProgressEmotes.All(e => e is Emote));
    }

    [TestMethod]
    public void TicksToEmojiTrackUsesFallbackEmojisWhenExternalEmojisAreUnavailable()
    {
        var track = new Mock<ITrack>();
        track.SetupGet(t => t.BoxSize).Returns(4);
        track.SetupGet(t => t.TrackSize).Returns(10);
        track.Setup(t => t.GetScore()).Returns(1);

        var fallbackTrack = track.Object.TicksToEmojiTrack(2, new HardCodedEmoteRepo(useExternalEmojis: false));
        var externalTrack = track.Object.TicksToEmojiTrack(2, new HardCodedEmoteRepo());

        StringAssert.Contains(fallbackTrack, "#️⃣ 🇽");
        Assert.IsFalse(fallbackTrack.Contains("<:progress"));
        StringAssert.Contains(externalTrack, "<:progress4:880599822820864060> <:progress2:880599822724390922>");
    }
}
