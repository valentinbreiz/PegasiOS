// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Collections.Generic;
using System.IO;
using Cosmos.Kernel.HAL.Devices.Storage;
using Cosmos.Kernel.System.Diagnostics;
using Cosmos.Kernel.System.FileSystem;
using Cosmos.Kernel.System.FileSystem.Fat;
using Cosmos.Kernel.System.Storage;
using PegasiOS.Apps;

namespace PegasiOS.Storage;

/// <summary>
/// The phone's storage: the first partition of the first disk the kernel found, a FAT volume
/// the kernel mounts when it starts. An app reaches it through the "storage" interface, by
/// paths from the volume's root: where the volume is mounted in the kernel is known here only.
/// <para>
/// The kernel never writes to a disk on its own. A blank disk, one with no partition and
/// nothing but zeros before the place a first partition starts, stays blank until an app's
/// user has it set up (<see cref="SetUp"/>): a table with one partition, FAT32, and the
/// phone's folders. A disk that holds anything else is left as it is.
/// </para>
/// </summary>
internal sealed class PhoneStorage : IFileStore
{
    /// <summary>The name the FAT driver is registered under.</summary>
    private const string DriverName = "fat";

    /// <summary>Where the volume is mounted in the kernel's own tree.</summary>
    private const string MountPoint = "/storage";

    /// <summary>
    /// Where the partition starts on a disk the phone sets up: one mebibyte in, where
    /// partitioning tools put the first one.
    /// </summary>
    private const ulong PartitionOffsetBytes = 1024 * 1024;

    /// <summary>The system id of a FAT32 partition addressed by sector, in an MBR.</summary>
    private const byte Fat32SystemId = 0x0C;

    /// <summary>The most sectors a partition of an MBR counts: 2 TiB of 512-byte sectors.</summary>
    private const ulong MaxPartitionSectors = uint.MaxValue;

    private const ulong BytesPerMegabyte = 1024 * 1024;

    /// <summary>How much of a disk is read at a time to see whether it is blank.</summary>
    private const ulong BlankReadBytes = 64 * 1024;

    /// <summary>The characters FAT keeps in no name. "/" and "\" are not in a name of a path either.</summary>
    private const string FatReservedCharacters = "\"*:<>?|";

    /// <summary>What a folder of the volume may be done with. FAT keeps none of it.</summary>
    private const VfsMode FolderMode = VfsMode.OwnerRead | VfsMode.OwnerWrite | VfsMode.OwnerExecute
        | VfsMode.GroupRead | VfsMode.GroupExecute | VfsMode.OtherRead | VfsMode.OtherExecute;

    /// <summary>The folders a volume the phone sets up starts with.</summary>
    private static readonly string[] s_folders = ["Documents", "Downloads", "Music", "Pictures", "Videos"];

    private readonly IBlockDevice? _disk;

    public StorageState State { get; private set; }

    private PhoneStorage(IBlockDevice? disk)
    {
        _disk = disk;
        State = disk is null ? StorageState.NoDisk : StorageState.Unreadable;
    }

    /// <summary>
    /// Finds the phone's disk and mounts its volume when it has one. Called once, when the
    /// kernel starts: whatever the disk holds, the phone goes on.
    /// </summary>
    public static PhoneStorage Open()
    {
        IBlockDevice? disk = StorageManager.PrimaryDevice;
        PhoneStorage storage = new(disk);
        if (disk is null)
        {
            Log.WriteString("[PegasiOS] storage: no disk\n");
            return storage;
        }

        try
        {
            VfsManager.RegisterFileSystem(DriverName, new FatFileSystemType());
            storage.State = Mount(disk);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException)
        {
            // A disk that fails a read: its driver's exception.
            Report(disk, $"not read: {ex.Message}");
            return storage;
        }

        switch (storage.State)
        {
            case StorageState.Ready:
                Report(disk, "volume mounted");
                break;
            case StorageState.Blank:
                Report(disk, "blank");
                break;
            default:
                Report(disk, "no volume the phone reads");
                break;
        }

        return storage;
    }

    public FileResult SetUp()
    {
        IBlockDevice? disk = _disk;
        if (disk is null || State != StorageState.Blank)
        {
            return FileResult.NotReady;
        }

        try
        {
            ulong start = PartitionOffsetBytes / disk.BlockSize;
            if (disk.BlockCount <= start)
            {
                Report(disk, "set up failed: the disk is smaller than a partition's offset");
                return FileResult.Failed;
            }

            ulong sectors = Math.Min(disk.BlockCount - start, MaxPartitionSectors);
            Mbr.Create(disk);
            bool created = PartitionManager.Create(disk, start, sectors, Fat32SystemId, Gpt.BasicDataPartitionType);
            StorageManager.RescanPartitions(disk);

            IReadOnlyList<Partition> partitions = StorageManager.GetPartitions(disk);
            // No label: the driver would write one in the volume's first sector and none in
            // its root folder, which a check of the volume reports as a fault.
            FatFormatOptions options = new() { Type = FatType.Fat32 };
            if (!created || partitions.Count == 0 || !VfsManager.TryFormat(DriverName, partitions[0], options))
            {
                // The disk now has a table, and maybe no volume: it is no longer blank.
                State = Mount(disk);
                Report(disk, "set up failed: the disk took no FAT32 volume");
                return FileResult.Failed;
            }

            State = Mount(disk);
            if (State != StorageState.Ready)
            {
                Report(disk, "set up failed: the new volume was not mounted");
                return FileResult.Failed;
            }

            foreach (string folder in s_folders)
            {
                VfsManager.TryCreateDirectory($"{MountPoint}/{folder}", FolderMode);
            }

            Report(disk, $"set up, a FAT32 volume of {sectors * disk.BlockSize / BytesPerMegabyte} MB");
            return FileResult.Done;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ArgumentException)
        {
            // The disk refused a write, or is too small for a table. What it holds now is not known.
            State = StorageState.Unreadable;
            Report(disk, $"set up failed: {ex.Message}");
            return FileResult.Failed;
        }
    }

    public FileResult ReadFolder(string path, int limit, List<FileEntry> entries, out bool truncated)
    {
        truncated = false;
        if (State != StorageState.Ready)
        {
            return FileResult.NotReady;
        }

        try
        {
            if (!VfsManager.TryOpenDirectory(FullPath(path), out IVfsDirectoryHandle? opened))
            {
                return FileResult.NotFound;
            }

            using IVfsDirectoryHandle folder = opened;
            if (!folder.TryReadDir(out IReadOnlyList<IVfsInode> inodes))
            {
                return FileResult.Failed;
            }

            for (int i = 0; i < inodes.Count && !truncated; i++)
            {
                IVfsInode inode = inodes[i];
                if (entries.Count == limit)
                {
                    truncated = true;
                }
                else if (inode.InodeOperations.GetAttr(inode, out VfsStat stat))
                {
                    entries.Add(new FileEntry(inode.Name, stat.IsDirectory, stat.IsDirectory ? 0 : stat.Size));
                }
            }

            return FileResult.Done;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException)
        {
            return Refused("read", path, ex);
        }
    }

    public FileResult CreateFolder(string path)
    {
        if (State != StorageState.Ready)
        {
            return FileResult.NotReady;
        }

        try
        {
            string full = FullPath(path);
            if (VfsManager.TryStat(full, out _))
            {
                return FileResult.AlreadyExists;
            }

            // The driver writes any name: the ones FAT does not keep are refused here.
            if (!IsFatName(FilePath.Name(path)))
            {
                return FileResult.BadPath;
            }

            if (!VfsManager.TryStat(FullPath(FilePath.Parent(path)), out VfsStat parent) || !parent.IsDirectory)
            {
                return FileResult.NotFound;
            }

            return VfsManager.TryCreateDirectory(full, FolderMode) ? FileResult.Done : FileResult.Failed;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException)
        {
            return Refused("create", path, ex);
        }
    }

    public FileResult Delete(string path)
    {
        if (State != StorageState.Ready)
        {
            return FileResult.NotReady;
        }

        // The interface does not ask for the root. Were it asked, the mount point is not an entry to remove.
        if (path == FilePath.Root)
        {
            return FileResult.BadPath;
        }

        try
        {
            string full = FullPath(path);
            if (!VfsManager.TryStat(full, out VfsStat stat))
            {
                return FileResult.NotFound;
            }

            if (!stat.IsDirectory)
            {
                return VfsManager.TryUnlink(full) ? FileResult.Done : FileResult.Failed;
            }

            if (VfsManager.TryRemoveDirectory(full))
            {
                return FileResult.Done;
            }

            // The volume says no and not why: a folder that holds something is the usual reason.
            return HoldsSomething(full) ? FileResult.NotEmpty : FileResult.Failed;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException)
        {
            return Refused("delete", path, ex);
        }
    }

    /// <summary>
    /// Mounts the disk's first partition, and says what the disk is ready for. A disk with no
    /// partition is blank only when its start holds nothing: a table with no partition was put
    /// there by someone, and so was a volume laid on a disk with no table.
    /// </summary>
    private static StorageState Mount(IBlockDevice disk)
    {
        IReadOnlyList<Partition> partitions = StorageManager.GetPartitions(disk);
        if (partitions.Count == 0)
        {
            return StartsWithZeros(disk) ? StorageState.Blank : StorageState.Unreadable;
        }

        return VfsManager.TryMount(DriverName, partitions[0], MountFlags.None, MountPoint, out _)
            ? StorageState.Ready
            : StorageState.Unreadable;
    }

    /// <summary>
    /// Whether a disk holds nothing but zeros before the place the phone starts a partition
    /// at. A partition table is there, and so is what names a volume or a container laid on a
    /// disk with no table.
    /// </summary>
    private static bool StartsWithZeros(IBlockDevice disk)
    {
        ulong blockSize = disk.BlockSize;
        ulong blocks = Math.Min(disk.BlockCount, PartitionOffsetBytes / blockSize);
        ulong step = Math.Max(1, BlankReadBytes / blockSize);
        byte[] buffer = new byte[step * blockSize];
        for (ulong block = 0; block < blocks; block += step)
        {
            ulong count = Math.Min(step, blocks - block);
            Span<byte> read = buffer.AsSpan(0, (int)(count * blockSize));
            disk.ReadBlock(block, count, read);
            if (read.ContainsAnyExcept((byte)0))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Whether a FAT volume keeps a name as it is written: none of the characters FAT
    /// reserves, no space at either end and no dot at the end, which FAT drops.
    /// </summary>
    private static bool IsFatName(string name)
    {
        return name.Length > 0
            && name[0] != ' '
            && name[^1] != ' '
            && name[^1] != '.'
            && name.AsSpan().IndexOfAny(FatReservedCharacters) < 0;
    }

    private static bool HoldsSomething(string fullPath)
    {
        if (!VfsManager.TryOpenDirectory(fullPath, out IVfsDirectoryHandle? opened))
        {
            return false;
        }

        using IVfsDirectoryHandle folder = opened;
        return folder.TryReadDir(out IReadOnlyList<IVfsInode> inodes) && inodes.Count > 0;
    }

    /// <summary>Where a path of the volume is in the kernel's own tree.</summary>
    private static string FullPath(string path)
    {
        return path == FilePath.Root ? MountPoint : $"{MountPoint}{path}";
    }

    private static FileResult Refused(string request, string path, Exception ex)
    {
        Log.WriteString("[PegasiOS] storage: ");
        Log.WriteString(request);
        Log.WriteString(" ");
        Log.WriteString(path);
        Log.WriteString(": ");
        Log.WriteString(ex.Message);
        Log.WriteString("\n");
        return FileResult.Failed;
    }

    private static void Report(IBlockDevice disk, string what)
    {
        Log.WriteString("[PegasiOS] storage ");
        Log.WriteString(disk.Name);
        Log.WriteString(": ");
        Log.WriteString(what);
        Log.WriteString("\n");
    }
}
