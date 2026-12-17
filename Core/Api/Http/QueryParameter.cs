using System.Globalization;

namespace Musify.Native.Core.Api.Http
{
    // A parameter without a value is left out of the query string.
    public sealed record QueryParameter(string Name, string? Value)
    {
        public QueryParameter(string name, int value)
            : this(name, value.ToString(CultureInfo.InvariantCulture))
        {
        }
    }
}
