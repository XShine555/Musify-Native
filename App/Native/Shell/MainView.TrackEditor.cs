using Native.Features.Music;
using Native.Shared.Components;

namespace Native.Shell
{
    /// <summary>
    /// Places the active track editor: inline beside the music list on wide shells, or in the workspace host on narrow
    /// shells. Placement (row, column, margin, alignment) comes from the <c>track-editor-host</c> styles; the width is
    /// measured from the workspace, so it is set here.
    /// </summary>
    public partial class MainView
    {
        void ApplyTrackEditorLayout(bool isDesktop)
        {
            TrackEditorHost.Classes.Set("mobile", !isDesktop);
            TrackEditorHost.Width = isDesktop ? Math.Min(500, Workspace.Bounds.Width) : double.NaN;

            var trackEditor = _activeTrackEditor;
            if (trackEditor == null)
                return;

            var musicPage = PageHost.Content as MusicPage;
            if (isDesktop && musicPage != null)
            {
                if (!ReferenceEquals(musicPage.InlineEditor, trackEditor))
                {
                    if (ReferenceEquals(TrackEditorHost.Content, trackEditor))
                        TrackEditorHost.Content = null;
                    musicPage.MountInlineEditor(trackEditor);
                }

                TrackEditorHost.IsVisible = false;
                trackEditor.SetInlineDesktopMode(isInline: true);
            }
            else
            {
                var compactMusicPage = PageHost.Content as MusicPage;
                if (compactMusicPage != null)
                    compactMusicPage.UnmountInlineEditor(trackEditor);
                if (!ReferenceEquals(TrackEditorHost.Content, trackEditor))
                    TrackEditorHost.Content = trackEditor;
                TrackEditorHost.IsVisible = true;
                trackEditor.SetInlineDesktopMode(isInline: false);
            }

            trackEditor.SetResponsiveMode(isCompact: !isDesktop);
        }
    }
}
