// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;

namespace PegasiOS.Wasm;

/// <summary>A module loaded by an <see cref="IWasmEngine"/>, ready to be called.</summary>
internal interface IWasmInstance
{
    /// <summary>
    /// The memory the host gave the module, which both read and write. Ask again on each use:
    /// it is not to be kept across a call into the module.
    /// </summary>
    /// <exception cref="InvalidOperationException">The host gave the module no memory.</exception>
    Span<byte> Memory { get; }

    /// <summary>Whether the module exports a function of that name.</summary>
    bool Exports(string function);

    /// <summary>Calls an exported function that takes nothing and returns nothing.</summary>
    /// <exception cref="WasmException">The function is not exported, or the module trapped.</exception>
    void Call(string function);
}
