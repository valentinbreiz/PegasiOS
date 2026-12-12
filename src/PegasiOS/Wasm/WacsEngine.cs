// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.IO;
using FluentValidation;
using Wacs.Core;
using Wacs.Core.Runtime;
using Wacs.Core.Runtime.Types;
using Wacs.Core.Types;
using Wacs.Core.Validation;

namespace PegasiOS.Wasm;

/// <summary>
/// WACS (kelnishi/WACS), a WebAssembly interpreter written in C#. Nothing is compiled to
/// machine code: the kernel cannot generate any. It has two interpreters, and a module runs in
/// one or the other:
/// <list type="bullet">
/// <item>the switch interpreter over a pre-decoded stream, with super-instructions: the mode
/// that measured fastest inside a Cosmos kernel on ARM64. It cannot be entered while it runs,
/// and counts nothing;</item>
/// <item>the other one, slower, for a module the host calls back or gives a budget to
/// (<see cref="WasmLoadOptions"/>).</item>
/// </list>
/// </summary>
internal sealed class WacsEngine : IWasmEngine
{
    /// <summary>The name a module is registered under in its runtime. One runtime holds one module.</summary>
    private const string ModuleName = "module";

    public string Name => "WACS";

    public void Validate(byte[] module, Action<int, int>? progress = null)
    {
        try
        {
            // Of a runtime's settings the validation reads the most locals a function may
            // have, which is the same in both interpreters.
            Module decoded = Decode(module);
            RuntimeAttributes attributes = CreateRuntime(true).ExecContext.Attributes;
            if (progress is null)
            {
                // The call WACS makes itself where it instantiates a module.
                decoded.ValidateAndThrow(attributes);
                return;
            }

            // What that call does, with a selector of rules that says how far the rules are
            // and leaves out none (WacsValidationWatcher).
            WacsValidationWatcher watcher = new(decoded, progress);
            new ModuleValidator(attributes).Validate(decoded, options => options.ThrowOnFailures().UseCustomSelector(watcher));
            watcher.Finish();
        }
        catch (Exception ex)
        {
            // A malformed file and a failed validation each come with a type of their own.
            throw new WasmException($"The module is not valid: {ex.Message}", ex);
        }
    }

    public IWasmInstance Instantiate(WasmModule module, WasmLoadOptions options, params WasmImports[] imports)
    {
        try
        {
            WasmRuntime runtime = CreateRuntime(!options.CallsBack && options.CallBudget == 0);
            Module decoded = Decode(module.Bytes);
            LimitOwnMemory(decoded, options);
            WacsInstance instance = new(runtime, ModuleName, options);

            // The memory first: every function of the host is handed it, whichever interface
            // the function belongs to.
            MemoryInstance? memory = null;
            foreach (WasmImports group in imports)
            {
                if (group.MemoryName is null)
                {
                    continue;
                }

                if (memory is not null || options.OwnMemory is not null)
                {
                    throw new WasmException("The module is given more than one memory.");
                }

                uint pages = (uint)group.MemoryPages;
                memory = runtime.BindHostMemory((group.Module, group.MemoryName), new MemoryType(pages, pages));
                group.PrepareMemory?.Invoke(memory.Data);
                instance.UseMemory(memory);
            }

            foreach (WasmImports group in imports)
            {
                foreach (WasmImportedFunction function in group.Functions)
                {
                    runtime.BindHostFunction((group.Module, function.Name), new WacsHostFunction(group.Module, function, instance));
                }
            }

            // Validation is the one step left out for a module validated already. Its imports
            // are matched against what was bound above either way.
            RuntimeOptions runtimeOptions = new()
            {
                SkipModuleValidation = module.Validated
            };
            runtime.RegisterModule(ModuleName, runtime.InstantiateModule(decoded, runtimeOptions));
            instance.UseOwnMemory();
            return instance;
        }
        catch (Exception ex)
        {
            // A malformed file, a failed validation, a missing import and a trap in the start
            // function each come with a type of their own.
            throw new WasmException($"The module could not be loaded: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Holds a memory the module defines itself to what the host allows, whatever the module
    /// declares: a module is not trusted to say how much memory it may take.
    /// </summary>
    private static void LimitOwnMemory(Module module, WasmLoadOptions options)
    {
        if (module.Memories.Count == 0)
        {
            return;
        }

        if (options.OwnMemory is null)
        {
            throw new WasmException("The module defines a memory of its own, and this host gives a module its memory.");
        }

        if (module.Memories.Count > 1)
        {
            throw new WasmException("The module defines more than one memory.");
        }

        Limits limits = module.Memories[0].Limits;
        if (limits.Minimum > options.MaxMemoryPages)
        {
            throw new WasmException($"The module starts with {limits.Minimum} pages of memory, and may have {options.MaxMemoryPages}.");
        }

        if (limits.Maximum is null || limits.Maximum > options.MaxMemoryPages)
        {
            limits.Maximum = options.MaxMemoryPages;
        }
    }

    /// <summary>A runtime in one of WACS's two modes. Validation reads the same of either.</summary>
    private static WasmRuntime CreateRuntime(bool switchInterpreter)
    {
        // Both settings are read when a module is instantiated, which is when WACS compiles
        // its functions for the switch interpreter.
        WasmRuntime runtime = new()
        {
            UseSwitchRuntime = switchInterpreter
        };
        runtime.ExecContext.Attributes.UseSwitchSuperInstructions = switchInterpreter;
        return runtime;
    }

    private static Module Decode(byte[] module)
    {
        using MemoryStream stream = new(module);
        return BinaryModuleParser.ParseWasm(stream);
    }
}
