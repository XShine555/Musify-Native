namespace Musify.Native.Core.PlayBack.Audio
{
    public sealed record AudioPreferences(double Volume, bool IsMuted)
    {
        public static readonly AudioPreferences Default = new AudioPreferences(Volume: 1, IsMuted: false);

        public AudioPreferences Normalize() => double.IsFinite(Volume)
            ? this with { Volume = Math.Clamp(Volume, 0, 1) }
            : this with { Volume = Default.Volume };
    }
}
