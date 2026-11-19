namespace Musify.Native.Core.Features.Collections
{
    /// <summary>What happened when an inline metadata edit was committed, which decides whether its editor closes.</summary>
    public enum MetadataSaveOutcome
    {
        /// <summary>The collection cannot be edited, so nothing was done.</summary>
        NotEditable,

        /// <summary>The value equals the saved one. The editor closes without a request.</summary>
        Unchanged,

        /// <summary>The value broke a rule. The message is shown and the editor stays open with its draft.</summary>
        ValidationFailed,

        /// <summary>The request failed. The editor reopens with its draft.</summary>
        Failed,

        /// <summary>The playlist was updated. The editor closes.</summary>
        Saved
    }
}
