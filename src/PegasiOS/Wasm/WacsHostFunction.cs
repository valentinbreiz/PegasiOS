// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using Wacs.Core.Runtime;
using Wacs.Core.Runtime.Types;
using Wacs.Core.Types;
using Wacs.Core.Types.Defs;

namespace PegasiOS.Wasm;

/// <summary>
/// A host function as WACS calls one: it takes its arguments off the interpreter's operand
/// stack and puts its result back. WACS can also bind a delegate, but it then calls it through
/// reflection and boxes every argument, on each call.
/// </summary>
internal sealed class WacsHostFunction : IFunctionInstance
{
    private readonly WasmImportedFunction _import;
    private readonly MemoryInstance? _memory;
    private readonly int[] _arguments;

    public FunctionType Type { get; }

    public string Id { get; }

    public bool IsAsync => false;

    public string Name => _import.Name;

    public bool IsExport { get; set; }

    /// <param name="module">The module name the function is imported under.</param>
    /// <param name="import">The host's function.</param>
    /// <param name="memory">The memory the host gave the module, handed to the function on each call; null for none.</param>
    public WacsHostFunction(string module, WasmImportedFunction import, MemoryInstance? memory)
    {
        _import = import;
        _memory = memory;
        _arguments = new int[import.ParameterCount];
        Id = $"{module}.{import.Name}";

        ValType[] parameters = new ValType[import.ParameterCount];
        for (int i = 0; i < parameters.Length; i++)
        {
            parameters[i] = ValType.I32;
        }

        Type = new FunctionType(new ResultType(parameters), import.ReturnsValue ? new ResultType(ValType.I32) : ResultType.Empty);
    }

    /// <summary>The name is the import's: WACS has nothing to rename.</summary>
    public void SetName(string name)
    {
    }

    public void Invoke(ExecContext context)
    {
        // The last argument is on top of the stack. One buffer serves every call: a host
        // function does not call back into the module, so it is never entered twice.
        for (int i = _arguments.Length - 1; i >= 0; i--)
        {
            _arguments[i] = context.OpStack.PopI32();
        }

        Span<byte> memory = _memory is null ? [] : _memory.Data;
        int result = _import.Function(memory, _arguments);
        if (_import.ReturnsValue)
        {
            context.OpStack.PushI32(result);
        }
    }
}
