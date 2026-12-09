// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.IO;
using Wacs.Core;
using Wacs.Core.Runtime;
using Wacs.Core.Runtime.Types;
using Wacs.Core.Types;

namespace PegasiOS.Wasm;

/// <summary>
/// WACS (kelnishi/WACS), a WebAssembly interpreter written in C#, in the mode that measured
/// fastest inside a Cosmos kernel on ARM64: its switch interpreter over a pre-decoded stream,
/// with super-instructions. Nothing is compiled to machine code: the kernel cannot generate any.
/// </summary>
internal sealed class WacsEngine : IWasmEngine
{
    /// <summary>The name a module is registered under in its runtime. One runtime holds one module.</summary>
    private const string ModuleName = "module";

    public string Name => "WACS";

    public IWasmInstance Instantiate(byte[] module, WasmImports imports)
    {
        try
        {
            // Both modes are set before the module is instantiated, which is when WACS compiles
            // its functions for the switch interpreter.
            WasmRuntime runtime = new()
            {
                UseSwitchRuntime = true
            };
            runtime.ExecContext.Attributes.UseSwitchSuperInstructions = true;

            MemoryInstance? memory = null;
            if (imports.MemoryName is not null)
            {
                uint pages = (uint)imports.MemoryPages;
                memory = runtime.BindHostMemory((imports.Module, imports.MemoryName), new MemoryType(pages, pages));
                imports.PrepareMemory?.Invoke(memory.Data);
            }

            foreach (WasmImportedFunction function in imports.Functions)
            {
                runtime.BindHostFunction((imports.Module, function.Name), new WacsHostFunction(imports.Module, function, memory));
            }

            using MemoryStream stream = new(module);
            ModuleInstance instance = runtime.InstantiateModule(BinaryModuleParser.ParseWasm(stream));
            runtime.RegisterModule(ModuleName, instance);
            return new WacsInstance(runtime, ModuleName, memory);
        }
        catch (Exception ex)
        {
            // A malformed file, a failed validation, a missing import and a trap in the start
            // function each come with a type of their own.
            throw new WasmException($"The module could not be loaded: {ex.Message}", ex);
        }
    }
}
