// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using PegasiOS.Sdk;

namespace Browser;

/// <summary>
/// The Browser: a web page the system downloads, runs and paints (the WebView of Browser.xml),
/// under a bar with Reload and the page's address. The page needs nothing of this code: the
/// system opens Google when the app starts, and a finger taps and scrolls it.
/// </summary>
internal static class Program
{
    /// <summary>Where words that are not an address are looked for.</summary>
    private const string Search = "https://www.google.com/search?q=";

    private static Element s_page;
    private static Element s_address;

    /// <summary>What the system calls once, when the app is loaded.</summary>
    public static void Start()
    {
        s_page = App.Find("page");
        s_address = App.Find("address");
        s_address.SetText(s_page.GetText());

        App.On("reload", OnReload);
        App.On("go", OnGo);
        App.On("moved", OnMoved);
    }

    private static void OnReload()
    {
        s_page.SetText(s_page.GetText());
    }

    /// <summary>The page is at another address: the bar shows it.</summary>
    private static void OnMoved()
    {
        s_address.SetText(s_page.GetText());
    }

    /// <summary>
    /// Enter in the bar. What has no scheme is taken as https, and words that are no address
    /// are looked for with Google.
    /// </summary>
    private static void OnGo()
    {
        string text = s_address.GetText().Trim();
        if (text.Length == 0)
        {
            s_address.SetText(s_page.GetText());
            return;
        }

        string address;
        if (text.Contains("://"))
        {
            address = text;
        }
        else if (text.Contains('.') && !text.Contains(' '))
        {
            address = $"https://{text}";
        }
        else
        {
            address = Search + Escape(text);
        }

        App.Log($"open {address}");
        s_address.SetText(address);
        s_page.SetText(address);
    }

    /// <summary>
    /// Words as a query of an address: a space is a plus, and what is not a letter, a digit or
    /// "-_.~" is its UTF-8 bytes in %XX. Written out in an array rather than with .NET's encoder
    /// or a StringBuilder, either of which doubles the module.
    /// </summary>
    private static string Escape(string text)
    {
        // A character takes 12 at most: two of UTF-16 are four bytes of UTF-8, each in %XX.
        char[] query = new char[text.Length * 6];
        int length = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '-' or '_' or '.' or '~')
            {
                query[length++] = c;
            }
            else if (c == ' ')
            {
                query[length++] = '+';
            }
            else if (c < 0x80)
            {
                length = Escaped(query, length, c);
            }
            else if (c < 0x800)
            {
                length = Escaped(query, length, 0xC0 | (c >> 6));
                length = Escaped(query, length, 0x80 | (c & 0x3F));
            }
            else if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                int point = 0x10000 + ((c - 0xD800) << 10) + (text[i + 1] - 0xDC00);
                i++;
                length = Escaped(query, length, 0xF0 | (point >> 18));
                length = Escaped(query, length, 0x80 | ((point >> 12) & 0x3F));
                length = Escaped(query, length, 0x80 | ((point >> 6) & 0x3F));
                length = Escaped(query, length, 0x80 | (point & 0x3F));
            }
            else
            {
                length = Escaped(query, length, 0xE0 | (c >> 12));
                length = Escaped(query, length, 0x80 | ((c >> 6) & 0x3F));
                length = Escaped(query, length, 0x80 | (c & 0x3F));
            }
        }

        return new string(query, 0, length);
    }

    /// <summary>Writes a byte as %XX at a place of the query.</summary>
    /// <returns>The place after it.</returns>
    private static int Escaped(char[] query, int at, int value)
    {
        const string Digits = "0123456789ABCDEF";
        query[at] = '%';
        query[at + 1] = Digits[value >> 4];
        query[at + 2] = Digits[value & 0xF];
        return at + 3;
    }
}
