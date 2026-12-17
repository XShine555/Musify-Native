using System.ComponentModel;
using Avalonia.Controls;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Pages.Admin.Songs;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Pages.Admin.Fields;

namespace Musify.Native.Pages.Admin.Songs
{
    public partial class AdminSongEditorDialog : UserControl
    {
        AdminSongsViewModel? _songs;

        AdminSongEditorViewModel? _editor;

        public AdminSongEditorDialog(IFilePickerService filePicker, BackgroundWork background, IErrorReporter errors)
        {
            InitializeComponent();
            AdminCoverController.Attach(CoverField, filePicker, background, errors, ImagePickerPurpose.TrackCover);
            DataContextChanged += (_, _) => ObserveSongs(DataContext is AdminSongsViewModel songs ? songs : null);
            DetachedFromVisualTree += (_, _) => ObserveSongs(null);
        }

        // The genre picker is a control without bindings, so it follows the editor's genres and options by hand.
        void ObserveSongs(AdminSongsViewModel? songs)
        {
            if (_songs != null)
                _songs.PropertyChanged -= OnSongsChanged;

            _songs = songs;
            if (songs != null)
                songs.PropertyChanged += OnSongsChanged;

            ObserveEditor(songs?.Editor);
        }

        void OnSongsChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(AdminSongsViewModel.Editor))
                ObserveEditor(_songs?.Editor);
        }

        void ObserveEditor(AdminSongEditorViewModel? editor)
        {
            if (_editor != null)
                _editor.PropertyChanged -= OnEditorChanged;

            _editor = editor;
            if (editor == null)
                return;

            editor.PropertyChanged += OnEditorChanged;
            SongGenres.SetOptions(editor.GenreOptions);
            SongGenres.SetSelected(editor.Genres);
        }

        void OnEditorChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (_editor != null && eventArgs.PropertyName == nameof(AdminSongEditorViewModel.GenreOptions))
            {
                SongGenres.SetOptions(_editor.GenreOptions);
                SongGenres.SetSelected(_editor.Genres);
            }
        }

        void OnGenresChanged(object? sender, EventArgs eventArgs)
        {
            if (_editor != null)
                _editor.Genres = SongGenres.SelectedGenres;
        }
    }
}
