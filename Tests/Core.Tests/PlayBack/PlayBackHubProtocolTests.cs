using System.Buffers;
using System.Text;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Protocol;
using Microsoft.Extensions.Options;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.PlayBack.Hub;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class PlayBackHubProtocolTests
    {
        const byte RecordSeparator = 0x1e;

        [Fact]
        public void ARegistrationIsWrittenWithCamelCaseNamesAndATextualDeviceType()
        {
            var protocol = CreateProtocol();
            var deviceId = Guid.NewGuid();
            var message = new InvocationMessage(
                "1",
                "RegisterDevice",
                [new RegisterPlayBackDeviceRequest(deviceId, "Test desktop", PlayBackDeviceType.Desktop)]);

            var payload = Encoding.UTF8.GetString(protocol.GetMessageBytes(message).Span).TrimEnd((char)RecordSeparator);

            Assert.Contains($"\"deviceId\":\"{deviceId}\"", payload);
            Assert.Contains("\"name\":\"Test desktop\"", payload);
            Assert.Contains("\"type\":\"Desktop\"", payload);
        }

        [Fact]
        public void AQueueSnapshotInvocationIsReadAsAPlayBackSnapshot()
        {
            var protocol = CreateProtocol();
            var snapshot = RemoteQueueSnapshots.Create(9, Guid.NewGuid());
            var json = System.Text.Json.JsonSerializer.Serialize(snapshot, PlayBackJsonContext.Default.PlayBackSnapshot);
            var bytes = Encoding.UTF8.GetBytes($"{{\"type\":1,\"target\":\"QueueSnapshot\",\"arguments\":[{json}]}}");
            var buffer = new ReadOnlySequence<byte>([.. bytes, RecordSeparator]);

            Assert.True(protocol.TryParseMessage(ref buffer, new SnapshotBinder(), out var message));

            var invocation = Assert.IsType<InvocationMessage>(message);
            var received = Assert.IsType<PlayBackSnapshot>(Assert.Single(invocation.Arguments!));
            Assert.Equal(9, received.Version);
            Assert.Equal(snapshot.State.CurrentEntryId, received.State.CurrentEntryId);
        }

        static JsonHubProtocol CreateProtocol()
        {
            var options = new JsonHubProtocolOptions();
            SignalRPlayBackHubConnection.ConfigureJson(options);

            return new JsonHubProtocol(Options.Create(options));
        }

        sealed class SnapshotBinder : IInvocationBinder
        {
            public IReadOnlyList<Type> GetParameterTypes(string methodName) => [typeof(PlayBackSnapshot)];

            public Type GetReturnType(string invocationId) => typeof(object);

            public Type GetStreamItemType(string streamId) => typeof(object);
        }
    }
}
