namespace Musify.Native.Core.Api.Contracts
{
    // The RFC 9457 problem document the API returns for failed requests. Every member may be absent.
    public sealed record ProblemDetails(string? Title, string? Detail, int? Status);
}
