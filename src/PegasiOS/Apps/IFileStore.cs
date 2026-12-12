// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Collections.Generic;

namespace PegasiOS.Apps;

/// <summary>
/// The phone's storage as the "storage" interface reaches it: one volume, its folders and its
/// files. A path names a place of that volume and nothing outside it. The interface checks
/// every path an app gives (<see cref="FilePath.IsValid"/>) before a store sees it.
/// </summary>
internal interface IFileStore
{
    /// <summary>What the storage is ready for now.</summary>
    StorageState State { get; }

    /// <summary>
    /// Lays a volume on a blank disk, with the phone's folders in it, and mounts it. A disk in
    /// any other state is left as it is.
    /// </summary>
    /// <returns>
    /// <see cref="FileResult.Done"/>, <see cref="FileResult.NotReady"/> when the disk is not
    /// blank, or <see cref="FileResult.Failed"/>.
    /// </returns>
    FileResult SetUp();

    /// <summary>Reads what a folder holds, in the order the volume keeps it.</summary>
    /// <param name="path">The folder's path.</param>
    /// <param name="limit">The most entries to read.</param>
    /// <param name="entries">Takes the entries.</param>
    /// <param name="truncated">True when the folder holds more than <paramref name="limit"/> entries.</param>
    /// <returns>
    /// <see cref="FileResult.Done"/>, <see cref="FileResult.NotFound"/> when no folder has that
    /// path, <see cref="FileResult.NotReady"/> or <see cref="FileResult.Failed"/>.
    /// </returns>
    FileResult ReadFolder(string path, int limit, List<FileEntry> entries, out bool truncated);

    /// <summary>Makes an empty folder. The folder it goes in must be there.</summary>
    /// <returns>
    /// <see cref="FileResult.Done"/>, <see cref="FileResult.AlreadyExists"/>,
    /// <see cref="FileResult.NotFound"/> when the folder it would be in is not there,
    /// <see cref="FileResult.BadPath"/> for a name the volume does not keep as it is written,
    /// <see cref="FileResult.NotReady"/> or <see cref="FileResult.Failed"/>.
    /// </returns>
    FileResult CreateFolder(string path);

    /// <summary>Deletes a file, or a folder that holds nothing.</summary>
    /// <param name="path">The entry's path. The interface answers for the root itself: a store is not asked.</param>
    /// <returns>
    /// <see cref="FileResult.Done"/>, <see cref="FileResult.NotFound"/>,
    /// <see cref="FileResult.NotEmpty"/> for a folder that holds something,
    /// <see cref="FileResult.NotReady"/> or <see cref="FileResult.Failed"/>.
    /// </returns>
    FileResult Delete(string path);
}
