// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace PegasiOS.Apps;

/// <summary>
/// The picture on the left of a row of a list, as an app's code names it: the cases of the
/// "row-icon" enum of apps/sdk/wit/pegasi.wit, in that order.
/// </summary>
internal enum RowIcon
{
    None,
    Folder,

    /// <summary>A file that is none of the kinds after it.</summary>
    File,
    Document,
    Music,
    Picture,
    Text,
    Video,
    App,

    /// <summary>A painter's palette: the phone's colors and how Start looks.</summary>
    Personalization,

    /// <summary>A clock: the date and the time.</summary>
    Time,

    /// <summary>The globe: the network.</summary>
    Network
}
