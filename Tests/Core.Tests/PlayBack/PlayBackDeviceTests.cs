using System.Net;
using System.Text.Json;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Starts;
using Musify.Native.Core.Tests.Support;
using static Musify.Native.Core.Tests.PlayBack.PlayBackSnapshotFactory;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class PlayBackDeviceTests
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
            Assert.Equal(PlayBackDeviceType.Web, devices[0].Type);
            Assert.True(devices[0].IsActive);
            Assert.Equal(PlayBackDeviceType.Desktop, devices[1].Type);
        }

        [Fact]
        public async Task TheDevicePickerShowsTheActiveDeviceAndTheOthers()
        {
            var server = new DeviceServer(activeDevice: _webDevice);
            await using var rig = CreateRig(server);
            await rig.Remote.RestoreAsync(TestContext.Current.CancellationToken);

            await rig.Coordinator.RefreshDevicesAsync(TestContext.Current.CancellationToken);

            var coordinator = rig.Coordinator;
            Assert.True(coordinator.Devices.HasActiveDevice);
            Assert.Equal("Chrome on Windows", coordinator.Devices.ActiveDeviceName);
            Assert.Equal(UiText.WebPlayer, coordinator.Devices.ActiveDeviceDetail);
            var other = Assert.Single(coordinator.Devices.OtherDevices);
            Assert.Equal(UiText.ThisDevice, other.Name);
            Assert.Equal("Test desktop", other.Detail);
        }

        [Fact]
        public async Task TransferringPlayBackSendsTheTargetDeviceAndReleasesThisDevice()
        {
            var server = new DeviceServer(activeDevice: null);
            await using var rig = CreateRig(server);
            server.ActiveDevice = rig.Remote.DeviceId;
            await rig.Remote.RestoreAsync(TestContext.Current.CancellationToken);

            await rig.Coordinator.TransferPlayBackAsync(_webDevice, TestContext.Current.CancellationToken);

            using var document = JsonDocument.Parse(Assert.Single(server.Commands));
            var operation = document.RootElement.GetProperty("operation");
            Assert.Equal("Transfer", operation.GetProperty("type").GetString());
            Assert.Equal(_webDevice, operation.GetProperty("targetDeviceId").GetGuid());
            Assert.False(rig.Coordinator.IsPlayBackOwnedByThisDevice);
        }

        [Fact]
        public async Task ChoosingThisDeviceTakesOverPlayBack()
        {
            var server = new DeviceServer(activeDevice: _webDevice);
            await using var rig = CreateRig(server);
            await rig.Remote.RestoreAsync(TestContext.Current.CancellationToken);

            await rig.Coordinator.TransferPlayBackAsync(rig.Remote.DeviceId, TestContext.Current.CancellationToken);

            using var document = JsonDocument.Parse(server.Commands[0]);
            Assert.Equal("TakeOver", document.RootElement.GetProperty("operation").GetProperty("type").GetString());
            Assert.True(rig.Coordinator.IsPlayBackOwnedByThisDevice);
        }

        [Fact]
        public async Task TransferringToTheActiveDeviceDoesNothing()
        {
            var server = new DeviceServer(activeDevice: _webDevice);
            await using var rig = CreateRig(server);
            await rig.Remote.RestoreAsync(TestContext.Current.CancellationToken);

            await rig.Coordinator.TransferPlayBackAsync(_webDevice, TestContext.Current.CancellationToken);

            Assert.Empty(server.Commands);
        }

        [Fact]
        public async Task TransferringWithoutACurrentTrackExplainsThatNothingIsPlaying()
        {
            var server = new DeviceServer(activeDevice: null) { HasCurrentEntry = false };
            await using var rig = CreateRig(server);
            await rig.Remote.RestoreAsync(TestContext.Current.CancellationToken);

            await rig.Coordinator.TransferPlayBackAsync(_webDevice, TestContext.Current.CancellationToken);

            Assert.Equal(UiText.NothingToTransfer, Assert.Single(rig.Harness.Errors).Message);
            Assert.Empty(server.Commands);
        }

        [Fact]
        public async Task TransferringBeforeTheQueueIsLoadedExplainsThatNothingIsPlaying()
        {
            var server = new DeviceServer(activeDevice: null);
            await using var rig = CreateRig(server);

            await rig.Coordinator.TransferPlayBackAsync(_webDevice, TestContext.Current.CancellationToken);

            Assert.Equal(UiText.NothingToTransfer, Assert.Single(rig.Harness.Errors).Message);
        }

        [Fact]
        public async Task TransferringToADeviceThatWentOfflineSaysTheDeviceIsUnavailable()
        {
            var server = new DeviceServer(activeDevice: null) { IsWebDeviceOnline = false, RejectsCommands = true };
            await using var rig = CreateRig(server);
            server.ActiveDevice = rig.Remote.DeviceId;
            await rig.Remote.RestoreAsync(TestContext.Current.CancellationToken);

            await rig.Coordinator.TransferPlayBackAsync(_webDevice, TestContext.Current.CancellationToken);

            Assert.Equal(UiText.PlayBackDeviceUnavailable, Assert.Single(rig.Harness.Errors).Message);
            Assert.Empty(rig.Coordinator.Devices.OtherDevices);
        }

        [Fact]
        public async Task ARejectedTransferToAnOnlineDeviceReportsThatTheQueueChanged()
        {
            var server = new DeviceServer(activeDevice: null) { RejectsCommands = true };
            await using var rig = CreateRig(server);
            server.ActiveDevice = rig.Remote.DeviceId;
            await rig.Remote.RestoreAsync(TestContext.Current.CancellationToken);

            await rig.Coordinator.TransferPlayBackAsync(_webDevice, TestContext.Current.CancellationToken);

            Assert.Equal(UiText.RemoteQueueChanged, Assert.Single(rig.Harness.Errors).Message);
        }

        [Fact]
        public async Task TheDevicePickerWarnsWhileThePlayBackHubIsNotConnected()
        {
            var server = new DeviceServer(activeDevice: _webDevice);
            await using var rig = CreateRig(server);

            Assert.True(rig.Coordinator.IsPlayBackConnectionLost);
        }

        [Fact]
        public async Task RefreshingTheDevicesReevaluatesTheConnectionWarning()
        {
            var server = new DeviceServer(activeDevice: _webDevice);
            await using var rig = CreateRig(server);
            var changed = new List<string?>();
            rig.Coordinator.PropertyChanged += (_, eventArgs) => changed.Add(eventArgs.PropertyName);

            await rig.Coordinator.RefreshDevicesAsync(TestContext.Current.CancellationToken);

            Assert.Contains(nameof(rig.Coordinator.IsPlayBackConnectionLost), changed);
        }

        [Fact]
        public async Task ResumingTakesOverWhenTheActiveDeviceIsOffline()
        {
            var server = new DeviceServer(activeDevice: _webDevice) { IsWebDeviceOnline = false };
            await using var rig = CreateRig(server);
            await rig.Remote.RestoreAsync(TestContext.Current.CancellationToken);
            await rig.Coordinator.RefreshDevicesAsync(TestContext.Current.CancellationToken);

            await rig.Coordinator.TogglePlayBackAsync(TestContext.Current.CancellationToken);

            Assert.Equal(["TakeOver", "SetPlaying"], server.Commands.Select(OperationType));
            Assert.True(rig.Coordinator.IsPlayBackOwnedByThisDevice);
            Assert.Single(rig.PlayBack.PlayedUris);
        }

        [Fact]
        public async Task ResumingControlsTheActiveDeviceWhileItIsOnline()
        {
            var server = new DeviceServer(activeDevice: _webDevice);
            await using var rig = CreateRig(server);
            await rig.Remote.RestoreAsync(TestContext.Current.CancellationToken);
            await rig.Coordinator.RefreshDevicesAsync(TestContext.Current.CancellationToken);
            server.KeepsActiveDevice = true;

            await rig.Coordinator.TogglePlayBackAsync(TestContext.Current.CancellationToken);

            Assert.Equal(["SetPlaying"], server.Commands.Select(OperationType));
            Assert.Empty(rig.PlayBack.PlayedUris);
        }

        [Fact]
        public async Task StartingASongIsAllowedWhenTheActiveDeviceIsOffline()
        {
            var server = new DeviceServer(activeDevice: _webDevice) { IsWebDeviceOnline = false };
            await using var rig = CreateRig(server);
            await rig.Remote.RestoreAsync(TestContext.Current.CancellationToken);
            await rig.Coordinator.RefreshDevicesAsync(TestContext.Current.CancellationToken);

            await rig.Coordinator.StartRemotePlayBackAsync(
                new TrackPlayBackContext(TrackId(1)),
                new TrackPlayBackStart(TrackId(1)),
                TestContext.Current.CancellationToken);

            Assert.Equal(["Start"], server.Commands.Select(OperationType));
            Assert.Empty(rig.Harness.Errors);
        }

        [Fact]
        public async Task StartingASongIsRefusedBeforeTheDevicesAreKnown()
        {
            var server = new DeviceServer(activeDevice: _webDevice) { IsWebDeviceOnline = false };
            await using var rig = CreateRig(server);
            await rig.Remote.RestoreAsync(TestContext.Current.CancellationToken);

            await rig.Coordinator.StartRemotePlayBackAsync(
                new TrackPlayBackContext(TrackId(1)),
                new TrackPlayBackStart(TrackId(1)),
                TestContext.Current.CancellationToken);

            Assert.Empty(server.Commands);
            Assert.Equal(UiText.PlayBackActiveOnAnotherDevice, Assert.Single(rig.Harness.Errors).Message);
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

            public bool HasCurrentEntry { get; set; } = true;

            public bool IsWebDeviceOnline { get; set; } = true;

            public bool RejectsCommands { get; set; }

            public bool KeepsActiveDevice { get; set; }

            public Guid? ActiveDevice { get; set; }

            public List<string> Commands { get; } = [];

            public RemoteQueueHandler Handler { get; }

            async Task<HttpResponseMessage> HandleAsync(HttpRequestMessage request, int count, CancellationToken token)
            {
                if (request.RequestUri!.AbsolutePath.EndsWith("/playback/devices", StringComparison.Ordinal))
                    return TestResponses.JsonText(CreateDevicesJson(), HttpStatusCode.OK);

                if (request.Method == HttpMethod.Post)
                {
                    if (RejectsCommands)
                        return new HttpResponseMessage(HttpStatusCode.Conflict);

                    await ApplyCommandAsync(request, token);
                }

                return RemoteQueueSnapshots.Respond(
                    Create(
                        _version,
                        [1],
                        HasCurrentEntry ? 1 : null,
                        ActiveDevice,
                        isPlaying: false,
                        positionSeconds: 5,
                        positionRevision: 0,
                        shuffle: false,
                        repeat: PlayBackRepeatMode.Off));
            }

            string CreateDevicesJson()
            {
                var thisDevice = "{\"id\":\"" + ThisDevice.ToString("D") + "\",\"name\":\"Test desktop\",\"type\":\"Desktop\",\"isActive\":false}";

                return IsWebDeviceOnline
                    ? DevicesJsonTemplate.Replace("{THIS}", ThisDevice.ToString("D"), StringComparison.Ordinal)
                    : "[" + thisDevice + "]";
            }

            async Task ApplyCommandAsync(HttpRequestMessage request, CancellationToken token)
            {
                var body = await request.Content!.ReadAsStringAsync(token);
                Commands.Add(body);
                _version++;
                if (KeepsActiveDevice)
                    return;

                using var document = JsonDocument.Parse(body);
                var operation = document.RootElement.GetProperty("operation");
                ActiveDevice = operation.GetProperty("type").GetString() == "Transfer"
                    ? operation.GetProperty("targetDeviceId").GetGuid()
                    : document.RootElement.GetProperty("deviceId").GetGuid();
            }
        }
    }
}
