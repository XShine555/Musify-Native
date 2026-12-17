using Musify.Native.Core.Models.CoAuthors;

namespace Musify.Native.Core.Api.Endpoints
{
    public interface ICoAuthorsApi
    {
        Task<IReadOnlyList<CoAuthorMember>> GetMembersAsync(
            CoAuthorResource resource, Guid id, CancellationToken cancellationToken);

        Task<CoAuthorMember> InviteAsync(
            CoAuthorResource resource, Guid id, string userId, CancellationToken cancellationToken);

        Task RemoveAsync(CoAuthorResource resource, Guid id, string userId, CancellationToken cancellationToken);

        Task<CoAuthorMember> AcceptAsync(CoAuthorResource resource, Guid id, CancellationToken cancellationToken);

        Task RejectAsync(CoAuthorResource resource, Guid id, CancellationToken cancellationToken);
    }
}
