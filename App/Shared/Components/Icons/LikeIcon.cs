using System.ComponentModel;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Logging;
using Avalonia.Media;
using Avalonia.Styling;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared.Behaviors;

namespace Musify.Native.Shared.Components.Icons
{
    public sealed class LikeIcon : UserControl
    {
        public static readonly StyledProperty<TrackViewModel?> TrackProperty =
            AvaloniaProperty.Register<LikeIcon, TrackViewModel?>(nameof(Track));

        public static readonly StyledProperty<double> SizeProperty =
            AvaloniaProperty.Register<LikeIcon, double>(nameof(Size), 24);

        public static readonly StyledProperty<Vector> ArtworkScaleProperty =
            AvaloniaProperty.Register<LikeIcon, Vector>(nameof(ArtworkScale), new Vector(1, 1));

        readonly MusifyIcon _icon = new MusifyIcon
        {
            Kind = "Heart",
            RenderTransform = new ScaleTransform(1, 1),
            RenderTransformOrigin = RelativePoint.Center
        };

        TrackViewModel? _observedTrack;

        CancellationTokenSource? _animation;

        bool _attached;

        public TrackViewModel? Track
        {
            get => GetValue(TrackProperty);
            set => SetValue(TrackProperty, value);
        }

        public double Size
        {
            get => GetValue(SizeProperty);
            set => SetValue(SizeProperty, value);
        }

        public Vector ArtworkScale
        {
            get => GetValue(ArtworkScaleProperty);
            set => SetValue(ArtworkScaleProperty, value);
        }

        public LikeIcon()
        {
            Content = _icon;

            AttachedToVisualTree += (_, _) =>
            {
                _attached = true;
                ObserveTrack();
            };

            DetachedFromVisualTree += (_, _) =>
            {
                _attached = false;
                StopObserving();
                CancelAnimation();
            };

            UpdateSize();
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == TrackProperty)
                ObserveTrack();
            if (change.Property == SizeProperty || change.Property == ArtworkScaleProperty)
                UpdateSize();
        }

        void UpdateSize()
        {
            Width = Height = _icon.Size = Size;
            _icon.ArtworkScale = ArtworkScale;
        }

        void StopObserving()
        {
            if (_observedTrack != null)
                _observedTrack.PropertyChanged -= OnTrackChanged;
            _observedTrack = null;
        }

        void ObserveTrack()
        {
            StopObserving();
            CancelAnimation();

            var track = Track;
            if (_attached && track != null)
            {
                _observedTrack = track;
                track.PropertyChanged += OnTrackChanged;
            }

            UpdateState();
        }

        void UpdateState()
        {
            var liked = Track?.IsLiked == true;
            _icon.Kind = liked ? "LikeFilled" : "Heart";
            _icon.Bind(
                MusifyIcon.ForegroundProperty,
                this.GetResourceObservable(liked ? "Musify.Brush.Icon.Accent" : "Musify.Brush.Icon.Secondary"));
        }

        void OnTrackChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName != nameof(TrackViewModel.IsLiked))
                return;

            UpdateState();
            Animate(Track?.IsLiked == true);
        }

        void CancelAnimation()
        {
            _animation?.Cancel();
            _animation?.Dispose();
            _animation = null;

            if (_icon.RenderTransform is ScaleTransform transform)
                transform.ScaleX = transform.ScaleY = 1;
        }

        void Animate(bool liked)
        {
            if (MotionSettings.IsEnabled && _animation == null)
                EventTask.Run(() => AnimateAsync(liked), ReportAnimationFailure);
        }

        void ReportAnimationFailure(Exception exception) =>
            Logger.TryGet(LogEventLevel.Error, LogArea.Control)?.Log(this, "The like animation failed: {Exception}", exception);

        async Task AnimateAsync(bool liked)
        {
            CancelAnimation();

            var cancellation = new CancellationTokenSource();
            _animation = cancellation;

            var animation = new Animation
            {
                Duration = TimeSpan.FromMilliseconds(liked ? 280 : 240),
                Easing = new SplineEasing(0.22, 1, 0.36, 1)
            };
            foreach (var (cue, scale) in liked
                ? new[] { (0.0, 0.92), (0.45, 1.06), (0.75, 0.99), (1.0, 1.0) }
                : new[] { (0.0, 1.04), (0.5, 0.98), (1.0, 1.0) })
                animation.Children.Add(new KeyFrame
                {
                    Cue = new Cue(cue),
                    Setters =
                    {
                        new Setter(ScaleTransform.ScaleXProperty, scale),
                        new Setter(ScaleTransform.ScaleYProperty, scale)
                    }
                });

            try
            {
                await animation.RunAsync(_icon, cancellation.Token);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                // A newer animation or the detached control cancelled this one.
            }
            finally
            {
                if (ReferenceEquals(_animation, cancellation))
                {
                    _animation = null;
                    cancellation.Dispose();
                }
            }
        }
    }
}
