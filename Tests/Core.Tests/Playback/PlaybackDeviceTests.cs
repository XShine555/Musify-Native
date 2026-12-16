using System.Net;
using System.Text.Json;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Playback;
using Musify.Native.Core.Tests.Support;
using static Musify.Native.Core.Tests.Playback.PlaybackSnapshotFactory;

namespace Musify.Native.Core.Tests.Playback
{
    public sealed class PlaybackDeviceTests
    {
        const string DevicesJsonTemplate =
            "[{\"id\":\"0d000000-0000-0000-0000-000000000002\",\"name\":\"Chrome on Windows\",\"type\":\"Web\",\"isActive\":true},"
            + "{\"id\":\"{THIS}\",\"name\":\"Test desktop\",\"type\":\"Desktop\",\"isActive\":false}]";

        static readonly Guid _webDevice = Guid.Parse("0d000000-0000-0000-0000-000000000002");

        [Fact]
        public async Task DevicesAreLoadedFromTheApiWithTheirTypes()
        {
            var server = new DeviceServer(activeDevice: _webDevice);
            await using var rig = CreateRig(server);

            var devices = await rig.Remote.GetDevicesAsync(TestContext.Current.CancellationToken);

            Assert.Equal(2, devices.Count);
            Assert.Equal(PlaybackDeviceType.Web, devices[0].Type);
            Assert.True(devices[0].IsActive);
            Assert.Equal(PlaybackDeviceType.Desktop, devices[1].Type);
        }

        [Fact]
        public async Task TheDevicePickerShowsTheActiveDeviceAndTheOthers()
        {
            var server = new DeviceServer(activeDevice: _webDevice);
            await using var rig = CreateRig(server);
            await rig.Remote.RestoreAsync(TestContext.Current.CancellationToken);

            await rig.Coordinator.RefreshDevicesAsync(TestContext.Current.CancellationToken);

            var coordinator = rig.Coordinator;
            Assert.True(coordinator.HasActiveDevice);
            Assert.Equal("Chrome on Windows", coordinator.ActiveDeviceName);
            Assert.Equal(UiText.WebPlayer, coordinator.ActiveDeviceDetail);
            var other = Assert.Single(coordinator.OtherDevices);
            Assert.Equal(UiText.ThisDevice, other.Name);
            Assert.Equal("Test desktop", other.Detail);
        }

        [Fact]
        public async Task TransferringPlaybackSendsTheTargetDeviceAndReleasesThisDevice()
        {
            var server = new DeviceServer(activeDevice: null);
            await using var rig = CreateRig(server);
            server.ActiveDevice = rig.Remote.DeviceId;
            await rig.Remote.RestoreAsync(TestContext.Current.CancellationToken);

            await rig.Coordinator.TransferPlaybackAsync(_webDevice, TestContext.Current.CancellationToken);

            using var document = JsonDocument.Parse(Assert.Single(server.Commands));
            var operation = document.RootElement.GetProperty("operation");
            Assert.Equal("Transfer", operation.GetProperty("type").GetString());
            Assert.Equal(_webDevice, operation.GetProperty("targetDeviceId").GetGuid());
            Assert.False(rig.Coordinator.IsPlaybackOwnedByThisDevice);
        }

        [Fact]
        public async Task ChoosingThisDeviceTakesOverPlayback()
        {
            var server = new DeviceServer(activeDevice: _webDevice);
            await using var rig = CreateRig(server);
            await rig.Remote.RestoreAsync(TestContext.Current.CancellationToken);

            await rig.Coordinator.TransferPlaybackAsync(rig.Remote.DeviceId, TestContext.Current.CancellationToken);

            using var document = JsonDocument.Parse(server.Commands[0]);
            Assert.Equal("TakeOver", document.RootElement.GetProperty("operation").GetProperty("type").GetString());
            Assert.True(rig.Coordinator.IsPlaybackOwnedByThisDevice);
        }

        [Fact]
        public async Task TransferringToTheActiveDeviceDoesNothing()
        {
            var server = new DeviceServer(activeDevice: _webDevice);
            await using var rig = CreateRig(server);
            await rig.Remote.RestoreAsync(TestContext.Current.CancellationToken);

            await rig.Coordinator.TransferPlaybackAsync(_webDevice, TestContext.Current.CancellationToken);

            Assert.Empty(server.Commands);
        }

        static CoordinatorRig CreateRig(DeviceServer server)
        {
            var rig = CoordinatorRig.Create(queueHandler: server.Handler, signedIn: true, dispatcher: null, server: null);
            server.ThisDevice = rig.Remote.DeviceId;

            return rig;
        }

        sealed class DeviceServer
        {
            long _version = 1;

            public DeviceServer(Guid? activeDevice)
            {
                ActiveDevice = activeDevice;
                Handler = new RemoteQueueHandler { Handle = HandleAsync };
            }

            public Guid ThisDevice { get; set; }

            public Guid? ActiveDevice { get; set; }

            public List<string> Commands { get; } = [];

            public RemoteQueueHandler Handler { get; }

            async Task<HttpResponseMessage> HandleAsync(HttpRequestMessage request, int count, CancellationToken token)
            {
                if (request.RequestUri!.AbsolutePath.EndsWith("/playback/devices", StringComparison.Ordinal))
                    return TestResponses.JsonText(
                        DevicesJsonTemplate.Replace("{THIS}", ThisDevice.ToString("D"), StringComparison.Ordinal),
                        HttpStatusCode.OK);

                if (request.Method == HttpMethod.Post)
                    await ApplyCommandAsync(request, token);

                return RemoteQueueSnapshots.Respond(
                    Create(
                        _version,
                        [1],
                        1,
                        ActiveDevice,
                        isPlaying: false,
                        positionSeconds: 5,
                        positionRevision: 0,
                        shuffle: false,
                        repeat: PlaybackRepeatMode.Off));
            }

            async Task ApplyCommandAsync(HttpRequestMessage request, CancellationToken token)
            {
                var body = await request.Content!.ReadAsStringAsync(token);
                Commands.Add(body);

                using var document = JsonDocument.Parse(body);
                var operation = document.RootElement.GetProperty("operation");
                ActiveDevice = operation.GetProperty("type").GetString() == "Transfer"
                    ? operation.GetProperty("targetDeviceId").GetGuid()
                    : document.RootElement.GetProperty("deviceId").GetGuid();
                _version++;
            }
        }
    }
}
