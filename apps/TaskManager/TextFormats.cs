// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using PegasiOS.Sdk;

namespace TaskManager;

/// <summary>How the Task Manager writes a share and a duration.</summary>
internal static class TextFormats
{
    /// <summary>A share in thousandths as a percentage, with one decimal under 10: "0.4%", "12%".</summary>
    public static void AppendPercent(this ref TextBuilder text, uint thousandths)
    {
        text.Append(thousandths / 10);
        if (thousandths < 100)
        {
            text.Append("."u8);
            text.Append(thousandths % 10);
        }

        text.Append("%"u8);
    }

    /// <summary>Hours, minutes and seconds: "0:01:05".</summary>
    public static void AppendClock(this ref TextBuilder text, uint seconds)
    {
        text.Append(seconds / 3600);
        text.Append(":"u8);
        text.AppendTwoDigits(seconds / 60 % 60);
        text.Append(":"u8);
        text.AppendTwoDigits(seconds % 60);
    }

    private static void AppendTwoDigits(this ref TextBuilder text, uint value)
    {
        text.Append(value / 10 % 10);
        text.Append(value % 10);
    }
}
