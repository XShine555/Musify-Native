using Android.Content;

namespace Musify.Native.Platforms.Android
{
    public sealed class MediaActionReceiver : BroadcastReceiver
    {
        readonly Action<string> _onAction;

        public MediaActionReceiver(Action<string> onAction)
        {
            _onAction = onAction;
        }

        public override void OnReceive(Context? context, Intent? intent)
        {
            var action = intent?.Action;

            if (action != null)
                _onAction(action);
        }
    }
}
