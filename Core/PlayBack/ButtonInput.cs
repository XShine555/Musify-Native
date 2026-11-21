namespace Musify.Native.Core.PlayBack
{
    sealed record ButtonInput(string Button, long ReceivedAt, TimeSpan InputQueueDelay);
}
