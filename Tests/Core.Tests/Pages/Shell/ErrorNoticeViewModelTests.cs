using Musify.Native.Core.Pages.Shell;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Shell
{
    public sealed class ErrorNoticeViewModelTests
    {
        readonly RecordingErrorReporter _errors = new RecordingErrorReporter();

        readonly NavigationService _navigation = new NavigationService();

        readonly ErrorNoticeViewModel _notice;

        public ErrorNoticeViewModelTests()
        {
            _notice = new ErrorNoticeViewModel(_errors, _navigation);
        }

        [Fact]
        public void AReportedErrorIsShown()
        {
            _errors.ReportMessage("Playing on another device");

            Assert.True(_notice.IsVisible);
            Assert.Equal("Playing on another device", _notice.Message);
        }

        [Fact]
        public void TheSameErrorIsShownAgainAfterItWasDismissed()
        {
            _errors.ReportMessage("Playing on another device");
            _notice.DismissCommand.Execute(null);
            Assert.False(_notice.IsVisible);

            _errors.ReportMessage("Playing on another device");

            Assert.True(_notice.IsVisible);
        }

        [Fact]
        public void LeavingThePageHidesItsError()
        {
            _errors.ReportMessage("Playing on another device");

            _navigation.Navigate(NativeRoute.Library, recordHistory: true);

            Assert.False(_notice.IsVisible);
        }

        [Theory]
        [InlineData(NativeRoute.PlaylistEditor)]
        [InlineData(NativeRoute.TrackEditor)]
        [InlineData(NativeRoute.AlbumEditor)]
        [InlineData(NativeRoute.Upload)]
        public void APageThatShowsItsOwnErrorsDoesNotRepeatThem(NativeRoute route)
        {
            _navigation.Navigate(route, recordHistory: true);

            _errors.ReportMessage("The song could not be saved");

            Assert.False(_notice.IsVisible);
        }
    }
}
