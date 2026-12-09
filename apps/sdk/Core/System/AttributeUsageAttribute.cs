// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace System;

/// <summary>Says what an attribute can be put on.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class AttributeUsageAttribute : Attribute
{
    public bool AllowMultiple { get; set; }

    public bool Inherited { get; set; }

    public AttributeUsageAttribute(AttributeTargets validOn)
    {
    }
}
