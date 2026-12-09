// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace System.Runtime.CompilerServices;

/// <summary>
/// What the compiler puts in front of the static fields of a type whose initializers have
/// still to run: where their code is, then zero once it ran.
/// </summary>
internal struct StaticClassConstructionContext
{
    public nint Initializer;
}
