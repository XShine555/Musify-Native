using System.Text.Json.Serialization;
using Musify.Native.Core.Models.Users;

namespace Musify.Native.Core.Authentication
{
    [JsonSerializable(typeof(AuthenticatedUser))]
    sealed partial class LastUserJsonContext : JsonSerializerContext;
}
