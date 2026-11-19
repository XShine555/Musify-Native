using Microsoft.Extensions.Time.Testing;

namespace Musify.Native.Core.Tests.Support
{
    public static class TestClock
    {
        public static readonly DateTime Now = new DateTime(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);

        public static FakeTimeProvider Create() => new FakeTimeProvider(new DateTimeOffset(Now));
    }
}
