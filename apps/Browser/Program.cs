// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using PegasiOS.Sdk;

namespace Browser;

/// <summary>
/// The Browser: a web page the system downloads, runs and paints (the WebView of Browser.xml),
/// and a bar that loads it again or opens another address. The page needs nothing of this
/// code: the system opens Google when the app starts, and a finger taps and scrolls it.
/// </summary>
internal static class Program
{
    /// <summary>Where words that are not an address are looked for.</summary>
    private const string Search = "https://www.google.com/search?q=";

    private static Element s_page;
    private static Element s_addressDialog;
    private static Element s_addressField;

    /// <summary>What the system calls once, when the app is loaded.</summary>
    public static void Start()
    {
        s_page = App.Find("page");
        s_addressDialog = App.Find("address-dialog");
        s_addressField = App.Find("address-field");

        App.On("reload", OnReload);
        App.On("address", OnAddress);
        App.On("go", OnGo);
    }

    private static void OnReload()
    {
        s_page.SetText(s_page.GetText());
    }

    private static void OnAddress()
    {
        s_addressField.SetText(s_page.GetText());
        s_addressDialog.Show();
    }

    /// <summary>
    /// An address was given. One without a scheme is taken as https, and words that are no
    /// address are looked for with Google.
    /// </summary>
    private static void OnGo()
    {
        string text = s_addressField.GetText().Trim();
        if (text.Length == 0)
        {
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
            address = Search + text.Replace(' ', '+');
        }

        App.Log($"open {address}");
        s_page.SetText(address);
    }
}
