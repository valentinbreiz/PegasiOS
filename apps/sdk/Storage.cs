// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace PegasiOS.Sdk;

/// <summary>
/// The phone's storage, the folders and the files of its volume: the "storage" interface. An
/// app has it when its package.xml asks, with &lt;Uses interface="storage" /&gt;; without it,
/// the app is not loaded.
/// <para>
/// A path names a place of the volume from its root, "/", with one "/" before each name
/// ("/Documents/Notes"). What goes wrong on a volume is the answer of a request, a
/// <see cref="FileResult" />, and no exception: a folder that is gone, a name that is taken,
/// a text that is no path.
/// </para>
/// </summary>
public static class Storage
{
    /// <summary>The path of the volume's root.</summary>
    public const string Root = "/";

    /// <summary>What the storage is ready for now. The other members need <see cref="StorageState.Ready" />.</summary>
    public static StorageState State => StorageImports.State();

    /// <summary>
    /// Lays a volume on a blank disk, with the phone's folders in it. A disk in any other state
    /// is left as it is, and the answer is <see cref="FileResult.NotReady" />.
    /// </summary>
    public static FileResult SetUp()
    {
        return StorageImports.SetUp();
    }

    /// <summary>
    /// What a folder holds, in the order the volume keeps it, 1024 entries at most. The
    /// listing's result is <see cref="FileResult.NotFound" /> for a path no folder has.
    /// </summary>
    public static FolderListing ReadFolder(string path)
    {
        return StorageImports.ReadFolder(path);
    }

    /// <summary>
    /// Makes an empty folder. The folder it goes in must be there. The answer is
    /// <see cref="FileResult.BadPath" /> for a name the phone's volume does not keep as it is
    /// written: one with any of " * : &lt; &gt; ? | in it, with a space at either end or with a
    /// dot at the end.
    /// </summary>
    public static FileResult CreateFolder(string path)
    {
        return StorageImports.CreateFolder(path);
    }

    /// <summary>Deletes a file, or a folder that holds nothing.</summary>
    public static FileResult Delete(string path)
    {
        return StorageImports.Delete(path);
    }
}
