#if SIMAM_OTEL_ADDRESSABLES
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace Simam.Otel
{
    /// <summary>Addressables loads inside an "asset load" span. Only compiled when the project has Addressables.</summary>
    public static class TracedAddressables
    {
        /// <summary>Use in place of <c>Addressables.LoadAssetAsync</c>. You still release the handle.</summary>
        public static AsyncOperationHandle<T> LoadAssetAsync<T>(object key, Span parent = null)
        {
            var span = Start(key, parent);
            var handle = Addressables.LoadAssetAsync<T>(key);
            handle.Completed += done =>
            {
                if (done.Status == AsyncOperationStatus.Failed)
                {
                    // The exception text can name the asset, so it isn't sent.
                    span.SetAttribute(AttributeNames.ErrorType, "asset_load_failed");
                    span.SetError();
                }

                span.End();
            };
            return handle;
        }

        private static Span Start(object key, Span parent)
        {
            var span = SimamOtel.StartSpan("asset load", parent);
            if (SimamOtel.RecordContentNames && key != null) span.SetAttribute(AttributeNames.AssetKey, key.ToString());
            return span;
        }
    }
}
#endif
