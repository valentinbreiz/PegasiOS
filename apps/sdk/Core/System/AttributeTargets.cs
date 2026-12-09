// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace System;

/// <summary>What an attribute can be put on.</summary>
public enum AttributeTargets
{
    Class = 0x0004,
    Struct = 0x0008,
    Enum = 0x0010,
    Constructor = 0x0020,
    Method = 0x0040,
    Property = 0x0080,
    Field = 0x0100,
    All = 0x7FFF,
}
