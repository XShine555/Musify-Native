using Musify.Native.Core.Models.CoAuthors;

namespace Musify.Native.Core.Api.Contracts
{
    sealed record CoAuthorMembersResponse(IReadOnlyList<CoAuthorMember> Items);
}
