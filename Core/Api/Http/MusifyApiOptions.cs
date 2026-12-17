namespace Musify.Native.Core.Api.Http
{
    public sealed class MusifyApiOptions
    {
        public const string SectionName = "Api";

        public required Uri BaseAddress { get; set; }

        public void EnsureTrailingSlash()
        {
            if (BaseAddress == null || !BaseAddress.IsAbsoluteUri)
                return;

            BaseAddress = new Uri(BaseAddress.AbsoluteUri.TrimEnd('/') + "/");
        }
    }
}
