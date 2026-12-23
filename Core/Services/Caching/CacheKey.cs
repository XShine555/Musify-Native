namespace Musify.Native.Core.Services.Caching
{
    public readonly record struct CacheKey(string Scope, string Name);
}
