using Kiva.Core;
using Object = UnityEngine.Object;

namespace Kiva.Tests
{
    // Edit-mode access to Addressables content by address (resolved through the editor's
    // Addressables settings). Returns null when the local content is not installed.
    static class TestContent
    {
        public static T Load<T>(string address) where T : Object
        {
            var scope = new AssetScope();
            scope.LoadNow(address);
            return scope.Get<T>(address);
        }
    }
}
