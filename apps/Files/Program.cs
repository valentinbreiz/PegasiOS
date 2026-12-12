// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Collections.Generic;
using PegasiOS.Sdk;

namespace Files;

/// <summary>
/// Files: the folders and the files of the phone's storage. A tap on a row opens a folder or
/// selects a file, Up goes to the folder above, New folder makes one, and Delete removes a
/// file or an empty folder once it is confirmed. On a disk with no volume, the second button
/// says Set up and makes one. The screen is Files.xml; this class fills it and answers its
/// buttons.
/// <para>
/// Nothing on the disk changes at the first tap: Delete and Set up both ask for a second one,
/// and any other tap in between calls it off.
/// </para>
/// </summary>
internal static class Program
{
    /// <summary>How many rows the list shows: the rows of the ListBox in Files.xml.</summary>
    private const int PageRows = 9;

    /// <summary>How many characters of the phone's font a label has room for across the screen.</summary>
    private const int LabelColumns = 42;

    /// <summary>How many a row of the list has room for, its name and its detail together.</summary>
    private const int RowColumns = 39;

    /// <summary>The fewest characters between a row's name and its detail.</summary>
    private const int RowGap = 2;

    private const string RootTitle = "Phone storage";
    private const string FolderDetail = "Folder";
    private const string NewFolderName = "New folder";

    /// <summary>How many names New folder tries: "New folder", then "New folder 2" and so on.</summary>
    private const int MaxNewFolderTries = 100;

    private const string NewFolderText = "New folder";
    private const string SetUpText = "Set up";
    private const string DeleteText = "Delete";
    private const string CancelText = "Cancel";
    private const string ConfirmText = "Confirm";

    /// <summary>What the folder shown holds: its folders by name, then its files by name.</summary>
    private static readonly List<FolderEntry> s_entries = [];

    // The elements of the layout.
    private static Element s_pathLabel;
    private static Element s_list;
    private static Element s_action;
    private static Element s_delete;
    private static Element s_status;

    private static StorageState s_state;

    /// <summary>The path of the folder shown.</summary>
    private static string s_path = Storage.Root;

    /// <summary>The entry the first row of the list shows.</summary>
    private static int s_first;

    /// <summary>The folder holds more entries than the system lists.</summary>
    private static bool s_truncated;

    private static Pending s_pending;

    /// <summary>The name of the entry Delete waits to be confirmed for.</summary>
    private static string s_target = string.Empty;

    /// <summary>What the system calls once, when the app is loaded.</summary>
    public static void Start()
    {
        s_pathLabel = App.Find("path");
        s_list = App.Find("entries");
        s_action = App.Find("action");
        s_delete = App.Find("delete");
        s_status = App.Find("status");

        App.On("select", OnSelect);
        App.On("up", OnUp);
        App.On("action", OnAction);
        App.On("delete", OnDelete);
        App.On("previous", OnPrevious);
        App.On("next", OnNext);

        ReadState();
        if (IsReady())
        {
            Open(Storage.Root);
        }
        else
        {
            ShowNotReady();
        }
    }

    /// <summary>A tap on a row: it opens a folder, selects a file, or names what Delete asked for.</summary>
    private static void OnSelect()
    {
        int index = SelectedEntry();
        if (index < 0)
        {
            return;
        }

        FolderEntry entry = s_entries[index];
        if (s_pending == Pending.PickToDelete)
        {
            AskToDelete(entry);
            return;
        }

        int row = s_list.SelectedIndex;
        CallOff();
        if (entry.Folder)
        {
            Open(Join(s_path, entry.Name));
            return;
        }

        // Calling a delete off may have cleared the selection: this file is the one selected now.
        s_list.SelectedIndex = row;
        Say($"{entry.Name}: a file of {TextFormats.Size(entry.Size)}.");
    }

    private static void OnUp()
    {
        CallOff();
        if (!IsReady())
        {
            ShowNotReady();
            return;
        }

        if (s_path == Storage.Root)
        {
            Say("This is the top folder of the storage.");
            return;
        }

        Open(Parent(s_path));
    }

    /// <summary>The second button: New folder, or Set up on a disk with no volume.</summary>
    private static void OnAction()
    {
        if (s_state == StorageState.Blank)
        {
            SetUp();
            return;
        }

        CallOff();
        if (!IsReady())
        {
            ShowNotReady();
            return;
        }

        MakeFolder();
    }

    private static void OnDelete()
    {
        if (!IsReady())
        {
            CallOff();
            ShowNotReady();
            return;
        }

        switch (s_pending)
        {
            case Pending.ConfirmDelete:
                Delete();
                break;
            case Pending.PickToDelete:
                CallOff();
                ShowSummary();
                break;
            default:
                CallOff();
                int index = SelectedEntry();
                if (index >= 0)
                {
                    AskToDelete(s_entries[index]);
                }
                else if (s_entries.Count == 0)
                {
                    Say("This folder holds nothing to delete.");
                }
                else
                {
                    s_pending = Pending.PickToDelete;
                    s_delete.SetText(CancelText);
                    Say("Tap the file or the folder to delete.");
                }

                break;
        }
    }

    private static void OnPrevious()
    {
        CallOff();
        if (!IsReady())
        {
            ShowNotReady();
            return;
        }

        if (s_first == 0)
        {
            Say("This is the first page.");
            return;
        }

        s_first = Math.Max(0, s_first - PageRows);
        ShowList();
        ShowSummary();
    }

    private static void OnNext()
    {
        CallOff();
        if (!IsReady())
        {
            ShowNotReady();
            return;
        }

        if (s_first + PageRows >= s_entries.Count)
        {
            Say("This is the last page.");
            return;
        }

        s_first += PageRows;
        ShowList();
        ShowSummary();
    }

    /// <summary>Sets the disk up at the second tap on Set up.</summary>
    private static void SetUp()
    {
        if (s_pending != Pending.ConfirmSetUp)
        {
            CallOff();
            s_pending = Pending.ConfirmSetUp;
            Say("Set up erases the disk and makes the phone's volume on it. Tap Set up again to go on.");
            return;
        }

        CallOff();
        FileResult result = Storage.SetUp();
        App.Log($"set up: {Outcome(result)}");
        ReadState();
        if (IsReady())
        {
            Open(Storage.Root);
            Say("The storage is set up.");
        }
        else
        {
            ShowNotReady();
        }
    }

    /// <summary>Makes a folder under the first name that is free: "New folder", "New folder 2".</summary>
    private static void MakeFolder()
    {
        FileResult result = FileResult.AlreadyExists;
        string name = NewFolderName;
        for (int number = 1; number <= MaxNewFolderTries && result == FileResult.AlreadyExists; number++)
        {
            name = number == 1 ? NewFolderName : $"{NewFolderName} {number}";
            if (IndexOf(name) < 0)
            {
                result = Storage.CreateFolder(Join(s_path, name));
            }
        }

        if (result != FileResult.Done)
        {
            Say(result == FileResult.AlreadyExists ? "This folder has too many new folders already." : $"The folder was not made: {Reason(result)}.");
            return;
        }

        App.Log($"made {Join(s_path, name)}");
        if (!Load())
        {
            return;
        }

        // The page that shows it. Its row is not selected: see CallOff.
        int index = IndexOf(name);
        if (index >= 0)
        {
            s_first = index / PageRows * PageRows;
        }

        ShowList();
        Say($"{name} made.");
    }

    /// <summary>Names what Delete would remove, and waits for the second tap.</summary>
    private static void AskToDelete(FolderEntry entry)
    {
        s_pending = Pending.ConfirmDelete;
        s_target = entry.Name;
        s_delete.SetText(ConfirmText);
        Say($"Delete {entry.Name}? Tap Confirm, or anything else to keep it.");
    }

    private static void Delete()
    {
        string name = s_target;
        CallOff();

        FileResult result = Storage.Delete(Join(s_path, name));
        App.Log($"delete {Join(s_path, name)}: {Outcome(result)}");
        int first = s_first;
        if (!Load())
        {
            return;
        }

        // The same page, or the last one when that page is gone.
        s_first = first < s_entries.Count ? first : Math.Max(0, (s_entries.Count - 1) / PageRows * PageRows);
        ShowList();

        switch (result)
        {
            case FileResult.Done:
                Say($"{name} deleted.");
                break;
            case FileResult.NotEmpty:
                Say($"{name} still holds something: a folder is deleted once it is empty.");
                break;
            case FileResult.NotFound:
                Say($"{name} was already gone.");
                break;
            default:
                Say($"{name} was not deleted: {Reason(result)}.");
                break;
        }
    }

    /// <summary>Shows a folder, from its first page.</summary>
    private static void Open(string path)
    {
        s_path = path;
        s_first = 0;
        if (!Load())
        {
            return;
        }

        ShowList();
        ShowSummary();
    }

    /// <summary>
    /// Reads the folder shown into the entries. A folder that is no longer there gives way to
    /// the top one, and a storage that stopped answering to what it says of itself.
    /// </summary>
    /// <returns>False when the screen was filled another way.</returns>
    private static bool Load()
    {
        FolderListing listing = Storage.ReadFolder(s_path);
        if (listing.Result == FileResult.NotFound && s_path != Storage.Root)
        {
            string gone = s_path;
            Open(Storage.Root);
            Say($"{TextFormats.Tail(gone, LabelColumns)} is no longer there.");
            return false;
        }

        s_entries.Clear();
        s_truncated = false;
        if (listing.Result != FileResult.Done)
        {
            ReadState();
            ShowList();
            if (IsReady())
            {
                Say($"This folder was not read: {Reason(listing.Result)}.");
            }
            else
            {
                ShowNotReady();
            }

            return false;
        }

        s_entries.AddRange(listing.Entries);
        s_entries.Sort(Compare);
        s_truncated = listing.Truncated;
        return true;
    }

    /// <summary>Folders before files, then by name without regard to case.</summary>
    private static int Compare(FolderEntry left, FolderEntry right)
    {
        if (left.Folder != right.Folder)
        {
            return left.Folder ? -1 : 1;
        }

        return string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The path and the page of the list.</summary>
    private static void ShowList()
    {
        s_pathLabel.SetText(s_path == Storage.Root ? RootTitle : TextFormats.Tail(s_path, LabelColumns));

        List<string> rows = [];
        for (int i = s_first; i < s_entries.Count && i < s_first + PageRows; i++)
        {
            FolderEntry entry = s_entries[i];
            string detail = entry.Folder ? FolderDetail : TextFormats.Size(entry.Size);

            // A tab separates the left of a row from its right.
            rows.Add($"{TextFormats.Head(entry.Name, RowColumns - RowGap - detail.Length)}\t{detail}");
        }

        s_list.SetItems(rows);
    }

    /// <summary>What the folder shown holds, in a line, and which of it the page shows.</summary>
    private static void ShowSummary()
    {
        if (s_entries.Count == 0)
        {
            Say("This folder is empty.");
            return;
        }

        int folders = 0;
        foreach (FolderEntry entry in s_entries)
        {
            if (entry.Folder)
            {
                folders++;
            }
        }

        string summary = $"{TextFormats.Count(folders, "folder")}, {TextFormats.Count(s_entries.Count - folders, "file")}.";
        if (s_entries.Count > PageRows)
        {
            int last = Math.Min(s_first + PageRows, s_entries.Count);
            summary = $"{summary} Showing {s_first + 1} to {last}.";
        }

        if (s_truncated)
        {
            summary = $"{summary} The folder holds more: these are the first {s_entries.Count}.";
        }

        Say(summary);
    }

    private static void ReadState()
    {
        s_state = Storage.State;
        s_action.SetText(s_state == StorageState.Blank ? SetUpText : NewFolderText);
    }

    private static bool IsReady()
    {
        return s_state == StorageState.Ready;
    }

    /// <summary>The screen of a storage with no volume to show: no rows, and why.</summary>
    private static void ShowNotReady()
    {
        s_path = Storage.Root;
        s_first = 0;
        s_entries.Clear();
        ShowList();

        switch (s_state)
        {
            case StorageState.NoDisk:
                Say("The phone has no disk.");
                break;
            case StorageState.Blank:
                Say("The disk has no volume yet. Set up makes one, with the phone's folders.");
                break;
            default:
                Say("The disk holds something the phone does not read. It is left as it is.");
                break;
        }
    }

    /// <summary>
    /// Forgets what the next tap would have confirmed. The row named for a delete is no longer
    /// selected: the list says nothing of a tap on the row that is, so a folder left selected
    /// would not open.
    /// </summary>
    private static void CallOff()
    {
        if (s_pending == Pending.ConfirmDelete)
        {
            s_list.SelectedIndex = -1;
        }

        if (s_pending == Pending.PickToDelete || s_pending == Pending.ConfirmDelete)
        {
            s_delete.SetText(DeleteText);
        }

        s_pending = Pending.None;
        s_target = string.Empty;
    }

    /// <summary>The entry of the row selected in the list, or -1 for none.</summary>
    private static int SelectedEntry()
    {
        int row = s_list.SelectedIndex;
        int index = s_first + row;
        return row >= 0 && index < s_entries.Count ? index : -1;
    }

    /// <summary>The entry of that name in the folder shown, without regard to case, or -1.</summary>
    private static int IndexOf(string name)
    {
        for (int i = 0; i < s_entries.Count; i++)
        {
            if (string.Equals(s_entries[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private static string Join(string folder, string name)
    {
        return folder == Storage.Root ? $"{Storage.Root}{name}" : $"{folder}/{name}";
    }

    private static string Parent(string path)
    {
        int last = path.LastIndexOf('/');
        return last <= 0 ? Storage.Root : path.Substring(0, last);
    }

    /// <summary>
    /// Why a folder was not made or not read, or an entry not deleted, in words that end a
    /// sentence. The results that have a sentence of their own are told where they come up.
    /// </summary>
    private static string Reason(FileResult result)
    {
        switch (result)
        {
            case FileResult.NotFound:
                return "the folder it is in is no longer there";
            case FileResult.BadPath:
                return "the volume cannot hold that name";
            case FileResult.NotReady:
                return "the storage is not ready";
            default:
                return "the disk refused";
        }
    }

    /// <summary>What became of a request, for a line of the log.</summary>
    private static string Outcome(FileResult result)
    {
        switch (result)
        {
            case FileResult.Done:
                return "done";
            case FileResult.NotFound:
                return "not found";
            case FileResult.AlreadyExists:
                return "already exists";
            case FileResult.NotEmpty:
                return "not empty";
            case FileResult.BadPath:
                return "bad path";
            case FileResult.NotReady:
                return "not ready";
            default:
                return "failed";
        }
    }

    private static void Say(string text)
    {
        s_status.SetText(TextFormats.Wrap(text, LabelColumns));
    }
}
