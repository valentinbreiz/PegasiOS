// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace PegasiOS.Wasm;

/// <summary>
/// What runs WebAssembly modules in the kernel. The shell and the hosts built on it (the WASM-4
/// console) name this interface only, so the engine under it can change: WACS today, an
/// interpreter of Cosmos's own when there is one.
/// </summary>
internal interface IWasmEngine
{
    /// <summary>The engine's name, for the log and the screen.</summary>
    string Name { get; }

    /// <summary>
    /// Decodes and validates a module, links it to the host's imports and runs its start
    /// function, if it has one.
    /// </summary>
    /// <param name="module">The bytes of the .wasm file.</param>
    /// <param name="imports">
    /// Everything the module is allowed to reach outside itself, one entry for each module name
    /// it imports from. At most one of them gives a memory.
    /// </param>
    /// <exception cref="WasmException">
    /// The module is not valid, asks for an import the host does not give, or trapped in its start function.
    /// </exception>
    IWasmInstance Instantiate(byte[] module, params WasmImports[] imports);
}
