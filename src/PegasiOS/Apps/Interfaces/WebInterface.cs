// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using PegasiOS.Apps.Abi;
using PegasiOS.Wasm;

namespace PegasiOS.Apps.Interfaces;

/// <summary>
/// The "web" interface: what lets an app's layout hold a WebView, a web page the system
/// downloads, runs and paints. The app's code drives it as an element (setText opens an
/// address, getText reads the one shown), so the interface has no function of its own: asking
/// for it is the permission to reach the network through a page, and the Store says so
/// before it installs the app.
/// </summary>
internal static class WebInterface
{
    public const string Name = "web";

    public static WasmImports Create()
    {
        return new WasmImports(AppAbi.Interface(Name));
    }
}
