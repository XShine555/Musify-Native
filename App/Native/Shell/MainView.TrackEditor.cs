using Native.Shared.Components;
using Native.Features.Music;

namespace Native.Shell
{
    /// <summary>
    /// Places the active track editor: inline beside the music list on wide shells, or in the workspace host on narrow
    /// shells. Placement (row, column, margin, alignment) comes from the <c>track-editor-host</c> styles; the width is
    /// measured from the workspace, so it is set here.
    /// </summary>
    public partial class MainView
    {
        private void ApplyTrackEditorLayout(bool isDesktop)
        {
            TrackEditorHost.Classes.Set("mobile", !isDesktop);
            TrackEditorHost.Width = isDesktop ? Math.Min(500, Workspace.Bounds.Width) : double.NaN;

            if (_activeTrackEditor is not { } trackEditor)
                return;

            if (isDesktop && PageHost.Content is MusicPage musicPage)
            {
                if (!ReferenceEquals(musicPage.InlineEditor, trackEditor))
                {
                    if (ReferenceEquals(TrackEditorHost.Content, trackEditor))
                        TrackEditorHost.Content = null;
                    musicPage.MountInlineEditor(trackEditor);
                }

                TrackEditorHost.IsVisible = false;
                trackEditor.SetInlineDesktopMode(true);
            }
            else
            {
                if (PageHost.Content is MusicPage compactMusicPage)
                    compactMusicPage.UnmountInlineEditor(trackEditor);
                if (!ReferenceEquals(TrackEditorHost.Content, trackEditor))
                    TrackEditorHost.Content = trackEditor;
                TrackEditorHost.IsVisible = true;
                trackEditor.SetInlineDesktopMode(false);
            }

            trackEditor.SetResponsiveMode(!isDesktop);
        }
    }
}
