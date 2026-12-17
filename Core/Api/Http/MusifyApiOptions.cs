namespace Musify.Native.Core.Api.Http
{
    public sealed class MusifyApiOptions
    {
        public const string SectionName = "Api";

        public required Uri BaseAddress { get; set; }

        // Relative request paths resolve under the base address only when it ends with a slash.
        // Runs before validation, which reports an unset or relative address.
        public void EnsureTrailingSlash()
        {
            if (BaseAddress == null || !BaseAddress.IsAbsoluteUri)
                return;

            BaseAddress = new Uri(BaseAddress.AbsoluteUri.TrimEnd('/') + "/");
        }
    }
}
