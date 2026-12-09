// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Collections.Generic;
using Wacs.Core.Runtime;
using Wacs.Core.Runtime.Types;

namespace PegasiOS.Wasm;

/// <summary>A module loaded by <see cref="WacsEngine"/>.</summary>
internal sealed class WacsInstance : IWasmInstance
{
    private readonly WasmRuntime _runtime;
    private readonly string _name;
    private readonly MemoryInstance? _memory;
    private readonly Dictionary<string, Delegates.GenericFuncs> _invokers = [];

    public Span<byte> Memory
    {
        get
        {
            if (_memory is null)
            {
                throw new InvalidOperationException("The host gave the module no memory.");
            }

            return _memory.Data;
        }
    }

    /// <param name="runtime">The WACS runtime the module was instantiated in.</param>
    /// <param name="name">The name the module was registered under in that runtime.</param>
    /// <param name="memory">The memory the host gave the module, null for none.</param>
    public WacsInstance(WasmRuntime runtime, string name, MemoryInstance? memory)
    {
        _runtime = runtime;
        _name = name;
        _memory = memory;
    }

    public bool Exports(string function)
    {
        return _runtime.TryGetExportedFunction((_name, function), out _);
    }

    public void Call(string function)
    {
        try
        {
            if (!_invokers.TryGetValue(function, out Delegates.GenericFuncs? invoker))
            {
                FuncAddr address = _runtime.GetExportedFunction((_name, function));
                invoker = _runtime.CreateInvoker(address, new InvokerOptions { SynchronousExecution = true });
                _invokers[function] = invoker;
            }

            invoker();
        }
        catch (Exception ex)
        {
            // A host function that refused the call throws a WasmException whose message says
            // which and why; WACS reports a trap, a missing export and a fault of its own each
            // with a type of its own. The host stops the module the same way for all of them.
            throw new WasmException($"{function}: {ex.Message}", ex);
        }
    }
}
