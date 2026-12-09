// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace PegasiOS.Sdk;

/// <summary>What became of a request to end or to show a process.</summary>
public enum ProcessRequestResult
{
    Done = 0,

    /// <summary>No process has that id any more.</summary>
    NotFound = 1,

    /// <summary>The process has no screen and runs as long as the phone.</summary>
    PartOfSystem = 2,
}
