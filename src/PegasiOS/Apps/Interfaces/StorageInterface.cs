// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Collections.Generic;
using PegasiOS.Apps.Abi;
using PegasiOS.Storage;
using PegasiOS.Wasm;

namespace PegasiOS.Apps.Interfaces;

/// <summary>
/// The "storage" interface: the folders and the files of the phone's volume, and setting up a
/// disk that has none. An app names a place by a path from the volume's root, which is checked
/// here (<see cref="FilePath.IsValid"/>): a text that is no such path is answered
/// <see cref="FileResult.BadPath"/>, and the store never sees it.
/// <para>
/// A folder is listed a part at a time, in an order the system sorts it in: an app's code is
/// slow next to the kernel's, and a folder can hold more than an app has the time to take in
/// one call.
/// </para>
/// <para>
/// What goes wrong on a volume (a folder that is gone, a name that is taken) is the answer of
/// a request, not a mistake of the app: the app goes on. A text outside the app's memory
/// stops it, as for any interface.
/// </para>
/// </summary>
internal static class StorageInterface
{
    public const string Name = "storage";

    /// <summary>The most entries of a folder an app is given at a time.</summary>
    public const int MaxEntries = 1024;

    /// <summary>How many cases "folder-order" has.</summary>
    private const int FolderOrders = 2;

    // An entry as the world's record lays it in the app's memory: name (an address and a
    // length), folder, size. The size is 64 bits, which the record is aligned on.
    private const int EntrySize = 24;
    private const int EntryAlignment = 8;
    private const int EntryNameOffset = 0;
    private const int EntryFolderOffset = 8;
    private const int EntrySizeOffset = 16;

    // A listing: result, entries (an address and a count), total.
    private const int ListingSize = 16;
    private const int ListingResultOffset = 0;
    private const int ListingEntriesOffset = 4;
    private const int ListingTotalOffset = 12;

    /// <param name="store">The phone's storage.</param>
    /// <param name="writer">Writes what a function returns into the app's memory.</param>
    public static WasmImports Create(IFileStore store, AppWriter writer)
    {
        WasmImports imports = new(AppAbi.Interface(Name));

        // state(): what the storage is ready for, as the state's place in the enum.
        imports.AddFunction("state", 0, (memory, arguments) => (int)store.State);

        // set-up(): a volume on a blank disk. A result, as its place in the enum.
        imports.AddFunction("set-up", 0, (memory, arguments) => (int)store.SetUp());

        // read-folder(path, length, order, first, count, result): the listing is written at "result".
        imports.AddAction("read-folder", 6, (memory, arguments) => ReadFolder(
            store,
            writer,
            AppReader.Read(memory, arguments[0], arguments[1], "storage.read-folder"),
            new FolderPart(arguments[2], arguments[3], arguments[4]),
            arguments[5]));

        // create-folder(path, length) and delete(path, length): a result.
        imports.AddFunction("create-folder", 2, (memory, arguments) =>
            (int)CreateFolder(store, AppReader.Read(memory, arguments[0], arguments[1], "storage.create-folder")));
        imports.AddFunction("delete", 2, (memory, arguments) =>
            (int)Delete(store, AppReader.Read(memory, arguments[0], arguments[1], "storage.delete")));

        // rename(path, length, name, length): a result.
        imports.AddFunction("rename", 4, (memory, arguments) => (int)Rename(
            store,
            AppReader.Read(memory, arguments[0], arguments[1], "storage.rename"),
            AppReader.Read(memory, arguments[2], arguments[3], "storage.rename")));
        return imports;
    }

    private static int ReadFolder(IFileStore store, AppWriter writer, string path, FolderPart part, int result)
    {
        const string Function = "storage.read-folder";

        writer.Require(result, ListingSize, Function);
        if (part.Order < 0 || part.Order >= FolderOrders)
        {
            throw new WasmException($"{Function}: the order {part.Order}, and the system has {FolderOrders}.");
        }

        // The folder is read whole and sorted before a byte is written: the app's allocator
        // runs between two entries, and is code.
        List<FileEntry> entries = [];
        FileResult outcome = FilePath.IsValid(path) ? store.ReadFolder(path, entries) : FileResult.BadPath;
        if (outcome != FileResult.Done)
        {
            entries.Clear();
        }

        entries.Sort((FolderOrder)part.Order == FolderOrder.Size ? CompareBySize : CompareByName);

        // The part asked for, as far as the folder goes. Both numbers are unsigned in the world.
        int first = part.First < 0 ? entries.Count : Math.Min(part.First, entries.Count);
        int wanted = part.Count < 0 ? MaxEntries : Math.Min(part.Count, MaxEntries);
        int count = Math.Min(wanted, entries.Count - first);

        int list = writer.Allocate(EntryAlignment, count * EntrySize, Function);
        for (int i = 0; i < count; i++)
        {
            FileEntry entry = entries[first + i];
            int record = list + (i * EntrySize);
            writer.WriteText(record + EntryNameOffset, entry.Name, Function);
            writer.WriteBoolean(record + EntryFolderOffset, entry.IsFolder, Function);
            writer.WriteInt64(record + EntrySizeOffset, (long)entry.Size, Function);
        }

        writer.WriteByte(result + ListingResultOffset, (byte)outcome, Function);
        writer.WriteList(result + ListingEntriesOffset, list, count, Function);
        writer.WriteInt32(result + ListingTotalOffset, entries.Count, Function);
        return 0;
    }

    /// <summary>Folders before files, then by name without regard to case.</summary>
    private static int CompareByName(FileEntry left, FileEntry right)
    {
        if (left.IsFolder != right.IsFolder)
        {
            return left.IsFolder ? -1 : 1;
        }

        // Two names a volume tells apart by their case alone keep one order.
        int order = string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase);
        return order != 0 ? order : string.CompareOrdinal(left.Name, right.Name);
    }

    /// <summary>Folders before files, the largest files first, then by name.</summary>
    private static int CompareBySize(FileEntry left, FileEntry right)
    {
        if (left.IsFolder == right.IsFolder && left.Size != right.Size)
        {
            return left.Size > right.Size ? -1 : 1;
        }

        return CompareByName(left, right);
    }

    private static FileResult CreateFolder(IFileStore store, string path)
    {
        return FilePath.IsValid(path) ? store.CreateFolder(path) : FileResult.BadPath;
    }

    private static FileResult Delete(IFileStore store, string path)
    {
        // The root is a path, and not one to delete.
        return FilePath.IsValid(path) && path != FilePath.Root ? store.Delete(path) : FileResult.BadPath;
    }

    private static FileResult Rename(IFileStore store, string path, string name)
    {
        // The root has no name to change, and a name is one name: no path.
        bool valid = FilePath.IsValid(path) && path != FilePath.Root && FilePath.IsName(name);
        return valid ? store.Rename(path, name) : FileResult.BadPath;
    }
}
