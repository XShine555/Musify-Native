using Android.Content;

namespace Musify.Native.Platforms.Android
{
    // Receives the notification button presses. Registered at run time by the presenter, so it is not exported.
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
