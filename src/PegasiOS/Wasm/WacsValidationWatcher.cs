// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using FluentValidation;
using FluentValidation.Internal;
using Wacs.Core;

namespace PegasiOS.Wasm;

/// <summary>
/// Says how far WACS's validation of a module is. WACS validates with FluentValidation, which
/// asks a selector before each rule whether the rule runs. This one answers what
/// FluentValidation's own selector answers, so the rules that run are the same, and notes on
/// the way which function the rules are at: a module's functions are nearly all of the time
/// its validation takes.
/// <para>
/// How far it is, is the instructions of the functions that are done, of the instructions of
/// every function of the module.
/// </para>
/// </summary>
internal sealed class WacsValidationWatcher : IValidatorSelector
{
    /// <summary>The selector a validation has when it is given none.</summary>
    private readonly IValidatorSelector _selector = ValidatorOptions.Global.ValidatorSelectors.DefaultValidatorSelectorFactory();

    private readonly Action<int, int> _progress;

    /// <summary>The instructions of every function of the module.</summary>
    private readonly int _total;

    /// <summary>The instructions of the functions whose rules are over.</summary>
    private int _done;

    /// <summary>The function the rules are at, null before the first and after the last.</summary>
    private Module.Function? _current;

    /// <param name="module">The module that is about to be validated.</param>
    /// <param name="progress">Called with the instructions validated, then the instructions of the module, each time a function is done.</param>
    public WacsValidationWatcher(Module module, Action<int, int> progress)
    {
        _progress = progress;
        foreach (Module.Function function in module.Funcs)
        {
            _total += function.Size;
        }
    }

    public bool CanExecute(IValidationRule rule, string propertyPath, IValidationContext context)
    {
        // The rules of a function run one function after the other, each with the function
        // as what is validated: another function there means the one before is done.
        if (context.InstanceToValidate is Module.Function function && !ReferenceEquals(function, _current))
        {
            Finish();
            _current = function;
        }

        return _selector.CanExecute(rule, propertyPath, context);
    }

    /// <summary>The function the rules were at is done: the validation calls it once its last rule has run.</summary>
    public void Finish()
    {
        Module.Function? function = _current;
        _current = null;
        if (function is null)
        {
            return;
        }

        // A function the module imports has no code of its own.
        if (!function.IsImport)
        {
            _done += function.Size;
        }

        _progress(Math.Min(_done, _total), _total);
    }
}
