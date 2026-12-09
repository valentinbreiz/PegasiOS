// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace System.Runtime.CompilerServices;

/// <summary>
/// What runs the initializers of a type's static fields when the compiler could not work
/// them out while building, as with one that calls the system. Compiled code comes here
/// before it reaches such a type's static fields, and the initializers run the first time.
/// <para>
/// The compiler looks the class and its method up by name. Without the class it leaves
/// these initializers to the start of a runtime, which an app does not have: they would
/// never run, and nothing would say so.
/// </para>
/// </summary>
internal static unsafe class ClassConstructorRunner
{
    private static nint CheckStaticClassConstructionReturnNonGCStaticBase(ref StaticClassConstructionContext context, nint statics)
    {
        nint initializer = context.Initializer;
        if (initializer != 0)
        {
            // Cleared first: an initializer that reads its own type's fields does not start itself again.
            context.Initializer = 0;
            ((delegate*<void>)initializer)();
        }

        return statics;
    }
}
