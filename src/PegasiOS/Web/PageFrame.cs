// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace PegasiOS.Web;

/// <summary>
/// A picture of a page, in pixels of 0xAARRGGBB, a row after the other: what the page's thread
/// painted and the shell puts on the screen.
/// </summary>
internal sealed class PageFrame
{
    /// <summary>The pixels, <see cref="Width"/> times <see cref="Height"/> of them; the array may be longer.</summary>
    public int[] Pixels { get; private set; } = [];

    public int Width { get; private set; }

    public int Height { get; private set; }

    /// <summary>Gives the picture that size, and its array room for it when it had less.</summary>
    public void Fit(int width, int height)
    {
        if (Pixels.Length < width * height)
        {
            Pixels = new int[width * height];
        }

        Width = width;
        Height = height;
    }
}
