// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace Files;

/// <summary>What Files waits for before it changes anything on the disk.</summary>
internal enum Pending
{
    /// <summary>Nothing: a tap on a row opens a folder or selects a file.</summary>
    None,

    /// <summary>Delete was tapped with nothing selected: the next tap on a row says what to delete.</summary>
    PickToDelete,

    /// <summary>An entry is named: a second tap on Delete, which says Confirm, deletes it.</summary>
    ConfirmDelete,

    /// <summary>Set up was tapped once: a second tap sets the disk up.</summary>
    ConfirmSetUp
}
