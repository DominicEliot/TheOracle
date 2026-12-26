using Discord;
using Discord.WebSocket;

namespace TheOracle2;

public interface IEmoteRepositoryFactory
{
    Task<IEmoteRepository> GetForContextAsync(IInteractionContext context);
}

public class EmoteRepositoryFactory : IEmoteRepositoryFactory
{
    private readonly IEmoteRepository externalEmojis;
    private readonly IEmoteRepository fallbackEmojis;

    public EmoteRepositoryFactory(IEmoteRepository externalEmojis, IEmoteRepository fallbackEmojis)
    {
        this.externalEmojis = externalEmojis ?? throw new ArgumentNullException(nameof(externalEmojis));
        this.fallbackEmojis = fallbackEmojis ?? throw new ArgumentNullException(nameof(fallbackEmojis));
    }

    public async Task<IEmoteRepository> GetForContextAsync(IInteractionContext context)
    {
        try
        {
            if (context is null || context.Guild is not IGuild guild || context.Channel is not IGuildChannel channel)
            {
                return fallbackEmojis;
            }

            IGuildUser currentUser = guild is SocketGuild socketGuild
                ? socketGuild.CurrentUser
                : await guild.GetCurrentUserAsync().ConfigureAwait(false);

            if (currentUser == null)
            {
                return fallbackEmojis;
            }

            return currentUser.GetPermissions(channel).UseExternalEmojis ? externalEmojis : fallbackEmojis;
        }
        catch (Exception)
        {
            return fallbackEmojis;
        }
    }
}
