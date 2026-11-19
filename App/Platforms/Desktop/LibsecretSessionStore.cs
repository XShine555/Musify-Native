using Microsoft.Extensions.Logging;
#if !ANDROID
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Musify.Native.Core.Services.Session;

namespace Musify.Native.Platforms.Desktop
{
    /// <summary>
    /// Stores the session value in the freedesktop Secret Service (GNOME Keyring, KWallet) through libsecret.
    /// When the library or a running keyring is missing, saving reports failure instead of writing anything unprotected.
    /// </summary>
    [SupportedOSPlatform("linux")]
    public sealed class LibsecretSessionStore(ILogger<LibsecretSessionStore> logger) : ISecureSessionStore
    {
        const string LibsecretName = "libsecret-1.so.0";

        const string GlibName = "libglib-2.0.so.0";

        const string SchemaName = "com.musify.app.Session";

        const string AttributeName = "application";

        const string AttributeValue = "com.musify.app";

        const string CollectionDefault = "default";

        const string Label = "Musify session";

        static readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

        public async ValueTask<string?> LoadAsync(CancellationToken cancellationToken)
        {
            await _gate.WaitAsync(cancellationToken);
            try
            {
                return await Task.Run(() => WithSecret(context =>
                {
                    var password = secret_password_lookupv_sync(
                        context.Schema,
                        context.Attributes,
                        IntPtr.Zero,
                        out var error);
                    if (error != IntPtr.Zero)
                    {
                        g_error_free(error);
                        return null;
                    }

                    if (password == IntPtr.Zero)
                    {
                        return null;
                    }

                    try
                    {
                        return Marshal.PtrToStringUTF8(password);
                    }
                    finally
                    {
                        secret_password_free(password);
                    }
                }), cancellationToken);
            }
            finally
            {
                _gate.Release();
            }
        }

        public async ValueTask<bool> SaveAsync(string value, CancellationToken cancellationToken)
        {
            await _gate.WaitAsync(cancellationToken);
            try
            {
                return await Task.Run(() => WithSecret(context =>
                {
                    var collection = Marshal.StringToCoTaskMemUTF8(CollectionDefault);
                    var label = Marshal.StringToCoTaskMemUTF8(Label);
                    var password = Marshal.StringToCoTaskMemUTF8(value);

                    try
                    {
                        var stored = secret_password_storev_sync(
                            context.Schema,
                            context.Attributes,
                            collection,
                            label,
                            password,
                            IntPtr.Zero,
                            out var error);
                        if (error != IntPtr.Zero)
                        {
                            g_error_free(error);
                        }

                        return stored;
                    }
                    finally
                    {
                        Marshal.FreeCoTaskMem(collection);
                        Marshal.FreeCoTaskMem(label);
                        Marshal.FreeCoTaskMem(password);
                    }
                }), cancellationToken);
            }
            finally
            {
                _gate.Release();
            }
        }

        public async ValueTask ClearAsync(CancellationToken cancellationToken)
        {
            await _gate.WaitAsync(cancellationToken);
            try
            {
                await Task.Run(() => WithSecret(context =>
                {
                    secret_password_clearv_sync(context.Schema, context.Attributes, IntPtr.Zero, out var error);
                    if (error != IntPtr.Zero)
                    {
                        g_error_free(error);
                    }

                    return false;
                }), cancellationToken);
            }
            finally
            {
                _gate.Release();
            }
        }

        /// <summary>Builds the schema and attribute table, runs the operation, and frees everything. Returns default when libsecret is unavailable.</summary>
        T? WithSecret<T>(Func<SecretContext, T?> operation)
        {
            var allocations = new List<IntPtr>();
            var hashTable = IntPtr.Zero;
            try
            {
                var glib = NativeLibrary.Load(GlibName);
                var schema = CreateSchema(allocations);
                var attributeName = AllocateString(AttributeName, allocations);
                var attributeValue = AllocateString(AttributeValue, allocations);
                hashTable = g_hash_table_new(
                    NativeLibrary.GetExport(glib, "g_str_hash"),
                    NativeLibrary.GetExport(glib, "g_str_equal"));
                g_hash_table_insert(hashTable, attributeName, attributeValue);

                return operation(new SecretContext(schema, hashTable));
            }
            catch (Exception exception)
                when (exception is DllNotFoundException || exception is EntryPointNotFoundException)
            {
                logger.LogWarning(
                    "Libsecret session store unavailable: {ExceptionType}",
                    exception.GetType().Name);
                return default;
            }
            finally
            {
                if (hashTable != IntPtr.Zero)
                {
                    g_hash_table_unref(hashTable);
                }

                foreach (var allocation in allocations)
                {
                    Marshal.FreeCoTaskMem(allocation);
                }
            }
        }

        // SecretSchema: { const char *name; int flags; SecretSchemaAttribute attributes[32]; ... reserved fields }
        // where SecretSchemaAttribute is { const char *name; int type }. The struct is built by hand because
        // secret_schema_new is variadic, which cannot be called reliably through P/Invoke.
        static IntPtr CreateSchema(List<IntPtr> allocations)
        {
            const int schemaSize = 1024;
            var schema = Marshal.AllocCoTaskMem(schemaSize);
            allocations.Add(schema);

            for (var offset = 0; offset < schemaSize; offset += sizeof(long))
            {
                Marshal.WriteInt64(schema, offset, 0);
            }

            var pointerSize = IntPtr.Size;
            Marshal.WriteIntPtr(schema, 0, AllocateString(SchemaName, allocations));
            Marshal.WriteInt32(schema, pointerSize, 0); // SECRET_SCHEMA_NONE
            var firstAttribute = pointerSize * 2;
            Marshal.WriteIntPtr(schema, firstAttribute, AllocateString(AttributeName, allocations));
            Marshal.WriteInt32(schema, firstAttribute + pointerSize, 0); // SECRET_SCHEMA_ATTRIBUTE_STRING
            return schema;
        }

        static IntPtr AllocateString(string value, List<IntPtr> allocations)
        {
            var pointer = Marshal.StringToCoTaskMemUTF8(value);
            allocations.Add(pointer);
            return pointer;
        }

        readonly record struct SecretContext(IntPtr Schema, IntPtr Attributes);

        [DllImport(LibsecretName)]
        static extern bool secret_password_storev_sync(
            IntPtr schema,
            IntPtr attributes,
            IntPtr collection,
            IntPtr label,
            IntPtr password,
            IntPtr cancellable,
            out IntPtr error);

        [DllImport(LibsecretName)]
        static extern IntPtr secret_password_lookupv_sync(
            IntPtr schema,
            IntPtr attributes,
            IntPtr cancellable,
            out IntPtr error);

        [DllImport(LibsecretName)]
        static extern bool secret_password_clearv_sync(
            IntPtr schema,
            IntPtr attributes,
            IntPtr cancellable,
            out IntPtr error);

        [DllImport(LibsecretName)]
        static extern void secret_password_free(IntPtr password);

        [DllImport(GlibName)]
        static extern IntPtr g_hash_table_new(IntPtr hashFunction, IntPtr equalFunction);

        [DllImport(GlibName)]
        static extern bool g_hash_table_insert(IntPtr hashTable, IntPtr key, IntPtr value);

        [DllImport(GlibName)]
        static extern void g_hash_table_unref(IntPtr hashTable);

        [DllImport(GlibName)]
        static extern void g_error_free(IntPtr error);
    }
#endif
}
