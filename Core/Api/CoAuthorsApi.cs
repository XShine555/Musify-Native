using Musify.Native.Core.Api.Contracts;
using Musify.Native.Core.Models.CoAuthors;

namespace Musify.Native.Core.Api
{
    sealed class CoAuthorsApi(MusifyApiHttp http) : ICoAuthorsApi
    {
        public async Task<IReadOnlyList<CoAuthorMember>> GetMembersAsync(
            CoAuthorResource resource, Guid id, CancellationToken cancellationToken)
        {
            var members = await http.GetAsync<CoAuthorMembersResponse>(
                $"{Path(resource, id)}/co-authors", authenticated: true, cancellationToken);

            return members.Items ?? throw new InvalidDataException("The Musify API returned no coauthor members list.");
        }

        public Task<CoAuthorMember> InviteAsync(
            CoAuthorResource resource, Guid id, string userId, CancellationToken cancellationToken) =>
            http.PostAsync<CoAuthorMember>(
                $"{Path(resource, id)}/co-authors", new InviteCoAuthorRequest(userId),
                authenticated: true, cancellationToken);

        public Task RemoveAsync(CoAuthorResource resource, Guid id, string userId, CancellationToken cancellationToken) =>
            http.DeleteAsync(
                $"{Path(resource, id)}/co-authors/{Uri.EscapeDataString(userId)}", authenticated: true, cancellationToken);

        public Task<CoAuthorMember> AcceptAsync(CoAuthorResource resource, Guid id, CancellationToken cancellationToken) =>
            http.ReadAsync<CoAuthorMember>(
                HttpMethod.Post, $"{Path(resource, id)}/co-author-invitation/accept", authenticated: true,
                "The Musify API returned an empty accepted invitation.", cancellationToken);

        public Task RejectAsync(CoAuthorResource resource, Guid id, CancellationToken cancellationToken) =>
            http.SendNoContentAsync(
                HttpMethod.Post, $"{Path(resource, id)}/co-author-invitation/reject", authenticated: true, cancellationToken);

        static string Path(CoAuthorResource resource, Guid id) => resource switch
        {
            CoAuthorResource.Track => $"tracks/{id:D}",
            CoAuthorResource.PlayList => $"playlists/{id:D}",
            _ => throw new ArgumentOutOfRangeException(nameof(resource), resource, null)
        };
    }
}
