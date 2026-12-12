![The sky around the star 51 Pegasi](docs/images/51-pegasi.jpg)<br>
<sub>The sky around the star 51 Pegasi. Credit: [ESO/Digitized Sky Survey 2](https://www.eso.org/public/images/eso1517c/)</sub>

# PegasiOS

A phone operating system written in C# on [Cosmos](https://github.com/CosmosOS/Cosmos) gen3. The first target is the [PinePhone Beta Edition with Convergence Package](docs/pinephone.md).

PegasiOS is at its first steps: a kernel that boots in a virtual machine shaped like the phone and runs a small touch shell, whose apps are WebAssembly modules. It comes with two, About and a Store, and the Store installs the others from an online repository: a game, a task manager and a file manager. It does not run on a real PinePhone yet.

<p align="center">
  <img src="docs/images/pegasios-in-qemu.png" alt="PegasiOS in the PinePhone virtual machine" width="640"><br>
  <sub>PegasiOS in the PinePhone virtual machine: the home screen on the phone's panel, and the boot log on the firmware's framebuffer.</sub>
</p>

## What works

- The kernel builds for ARM64 against Cosmos 3.0.101 from nuget.org.
- It boots in QEMU on a machine with the phone's CPU model, memory, panel size and storage size.
- It runs a shell on the 720x1440 panel: a status bar, a navigation bar with Back and Home, and a home screen with the clock and a tile for each app over a wallpaper. Every tile opens an app. The phone comes with About, which lists the hardware the kernel found and how the network is set, and with the Store. The Store installs the others: Inw4ders, a game, Tasks, a Task Manager, and Files, a file manager.
- The shell is built on [Aura.UI](https://github.com/aura-systems/Aura.UI), the UI kit of Aura Operating System: a library with a repository of its own, which other Cosmos kernels can reference too. The touch components (the buttons, the lists, the bars of commands, the dialogs, the keyboard) are the kit's, and the shell adds the phone's own: the two bars, the tiles, the gamepad. All are drawn from a skin in the kit's format: see [The skin](#the-skin).
- Its apps come as packages: a layout the system draws, and code in WebAssembly, written in C#, that reaches only the interfaces of the system its manifest names. The shell has no screen of its own but Home, and the phone's own apps are built as anyone's would be. See [Apps](#apps).
- It has a Store: an app that lists the packages of an online repository, downloads one over https, and installs it on the phone's storage once the kernel has checked it. An installed app has a tile, and is there the next time the phone starts. See [The Store](#the-store).
- It runs a game as its author built it: [Cosmic Inw4ders](https://wasm4.org/play/cosmic-inw4ders), a cartridge for the [WASM-4](https://wasm4.org) console, plays in one of those apps, which is the console around it. See [The game](#the-game).
- It has a storage: a FAT32 volume on the phone's disk, which the kernel mounts when it starts and which any other system reads. Files shows its folders and its files in a list a finger scrolls, makes a folder under a name typed on the screen, renames, and deletes what is selected. The kernel never writes to a disk on its own: a blank disk stays blank until the Store or Files is told to set it up. See [The storage](#the-storage).
- Its components are made for a finger: a list follows it and goes on a little after it lifts, a bar of commands is at the bottom of the screen, a dialog asks before anything is deleted, and a keyboard on the screen types in a dialog's field.
- The mouse stands in for the finger: the pointer is where the finger is, a click is a tap. Escape is Back.

Do not build it against an older Cosmos: the collector of the releases before 3.0.101 has a defect that can halt the kernel once a module is loaded. On 3.0.97, opening the game did, each time. [On Cosmos 3.0.101](docs/app-architecture.md#on-cosmos-30101) has what was measured.

[docs/pinephone.md](docs/pinephone.md) has the phone's specifications, what the virtual machine reproduces of them, and what the real device still needs.

## Requirements

- The [.NET 10 SDK](https://dotnet.microsoft.com/download).
- The Cosmos tools (clang, lld, xorriso, QEMU with the ARM64 firmware): `dotnet tool install -g Cosmos.Tools`, then `cosmos install`.
- The Aura.UI repository cloned next to this one, as `../Aura.UI`: the kernel builds the UI kit from that clone. A build without it stops with a message that says so.
- To build the apps again (`make apps`), and only for that: the .NET SDK 10.0.303 or later. See [Writing an app](#writing-an-app).

## Build and run

```bash
make build    # output-arm64/PegasiOS.iso
make run      # build, then boot it in a QEMU window
make shot     # build, boot without a window, save the screen to out/home.png
make skin     # draw the shell's skin again, after a change to scripts/make-skin.py
make apps     # build the apps' packages again, after a change under apps/
```

The first build installs the Cosmos IL patcher of the pinned version under `.tools/`, so the global tools of the machine are not touched.

QEMU opens two windows: the tall one is the phone's panel, the other is the firmware's framebuffer, where the boot log is drawn. Click the panel to give it the mouse, and press Ctrl+Alt+G to take it back. The kernel log is on the terminal.

`scripts/vm-drive.py` boots the kernel without a window and plays steps on it (move the finger, tap, type a key, take a screenshot). It is how a change to the shell is checked. The finger starts at the center of the panel and `move` is relative, so this opens the About tile and saves what it shows:

```bash
python3 -I scripts/vm-drive.py --out out sleep=1 move=-248,-272 sleep=0.4 tap sleep=0.8 shot=about
```

The shell and the apps write what they do on the serial line (`[PegasiOS] screen About`, `[TaskManager] end About`), which lands in `out/uart.log`.

The phone's disk is `emmc.img`, a sparse file of 32 GB at the root of the repository. `make run` and `vm-drive.py` create it blank when it is not there, and it keeps what the phone writes: delete it to start from a blank disk again. `--emmc PATH` gives either of them another image, which is how a check starts from a disk it knows.

The virtual machine has a network, behind QEMU's own NAT: the Store reaches the online repository through it. `--offline` boots either of them without one, as the phone itself is today.

## The skin

The phone's components (the buttons, the tiles, the cards and their rows, the lists, the bars of commands, the dialogs, the keyboard, the two bars) are not drawn in code. Each one asks the shell's skin for its frames by name (`button.normal`) and the UI kit draws them, stretching what has to stretch. The shell reads the skin when it starts and gives it to the kit's touch components (`ShellSkin.Load`). The skin is two files in the kit's format, under `src/PegasiOS/Resources/Themes/`:

| File | What it holds |
|---|---|
| `PegasiSheet.bmp` | every picture, on one sheet |
| `Pegasi.skin.xml` | the frames: where each picture is on the sheet and how it stretches |

`scripts/make-skin.py` writes both, and the colors, the sizes and the shapes are in it. To change how a component looks, change the script, run `make skin`, build, and commit the script with the two files. The kernel build does not run the script.

The kit keeps its own skin for its desktop components. A frame a component asks for and the skin does not have stops the shell at boot, with a line on the serial log that names it.

## The game

<p align="center">
  <img src="docs/images/cosmic-inw4ders.png" alt="Cosmic Inw4ders running in PegasiOS" width="320"><br>
  <sub>Cosmic Inw4ders, a WASM-4 game by Pierro, in the PinePhone virtual machine.</sub>
</p>

Apps on PegasiOS are WebAssembly modules: code the kernel can run without trusting it, because a module reaches nothing but the functions its host hands it. So a game written for another machine runs as its author built it. The Inw4ders tile opens [Cosmic Inw4ders](https://wasm4.org/play/cosmic-inw4ders), a cartridge for [WASM-4](https://wasm4.org), a small console whose games are WebAssembly modules that draw on a screen of 160 by 160 pixels in four colors.

The game is not ported: its cartridge is the file wasm4.org plays. It comes in an app like any other (see [Apps](#apps)), whose own code, in C#, is the console around it: the gamepad, and what has the cartridge run. Three pieces make it:

| Path | What it holds |
|---|---|
| `src/PegasiOS/Wasm/` | the engine: what loads a module, hands it its imports and calls its exports. The rest of the kernel names two interfaces only (`IWasmEngine`, `IWasmInstance`); behind them is [WACS](https://github.com/kelnishi/WACS), an interpreter written in C# |
| `src/PegasiOS/Wasm4/` | the console: its memory, its drawing functions and its font, over any engine |
| `apps/CosmicInw4ders/` | the app: the cartridge, a layout with the console's screen (a `Wasm4` element) and a gamepad under it (a `GamePad`), and `Program.cs`, which reads the gamepad and has the console run a frame sixty times a second |

Play with a finger on the gamepad, or on a keyboard: the arrows, X or the space bar, Z or C. Back leaves the game, which waits where it was.

The app's code is about 170 lines of C#, which make a module of 37 KB beside a cartridge of 33 KB. The console has no sound yet, and what a cartridge saves is lost when its app ends. Another cartridge is another app of the same shape: a folder under `apps/` with the `.wasm` file in it, which `make apps` makes a package of.

## The storage

<p align="center">
  <img src="docs/images/files-app.png" alt="Files running in PegasiOS" width="320"><br>
  <sub>Files, on a folder of the phone's storage, in the PinePhone virtual machine.</sub>
</p>

The phone's storage is the first partition of its disk: a FAT volume, which the kernel mounts when it starts. FAT32 is what a memory card is sold with and what every other system reads, so what is on the phone is not shut in it. This puts a file in the phone's Pictures from Linux, with [mtools](https://www.gnu.org/software/mtools/), while the virtual machine is off:

```bash
mcopy -i emmc.img@@1M Sunset.jpg ::/Pictures/
```

The kernel never writes to a disk on its own. What it does depends on what the disk holds:

| The disk | What the phone does |
|---|---|
| has a FAT volume in its first partition | mounts it |
| is blank: no partition, and nothing but zeros in its first mebibyte | leaves it blank. Files offers Set up, which asks first, then makes a partition table with one partition, a FAT32 volume in it and the phone's five folders. The Store offers the same before it installs its first app |
| holds anything else | leaves it as it is, and Files says so |

Files is behind the Files tile, once the Store has installed it. It lists a folder with its folders first, by name or by size, each entry with a picture of its kind, and a finger scrolls the list. A tap on a row opens a folder or tells of a file, and Back goes to the folder above. New folder asks for a name, which the keyboard on the screen types. A finger that stays on a row, or Select, starts a selection: a tap then marks a row, and the bar under the list renames what is marked or deletes it, a folder with all it holds. Nothing is deleted before a dialog has said what will be and was answered. Its code is under `apps/Files/`: about 900 lines of C#, which make a module of 112 KB.

Files is an app like the others, with nothing of its own in the kernel. What it reaches is the `storage` interface, which any app has once its manifest asks for it (see [Apps](#apps)). An app names a place by a path from the volume's root, as `/Documents/Notes`, so it has no name for anything outside the volume. The interface lists a folder a part at a time, in an order the system sorts it in, makes a folder, renames an entry, deletes a file or a folder with all it holds, and sets up a blank disk. It does not read or write what a file holds yet, and it has no dates: [The storage](docs/app-architecture.md#the-storage) has the rest.

Three pieces make it:

| Path | What it holds |
|---|---|
| `src/PegasiOS/Storage/PhoneStorage.cs` | the phone's volume over Cosmos's file systems: what mounts it, what sets a blank disk up, and where a path of an app is in the kernel's own tree |
| `src/PegasiOS/Apps/Interfaces/StorageInterface.cs`, `src/PegasiOS/Storage/FilePath.cs` | the `storage` interface, and the check every path an app gives goes through |
| `apps/Files/` | the app |

## The Store

<p align="center">
  <img src="docs/images/store-app.png" alt="The Store running in PegasiOS" width="320"><br>
  <sub>The Store's page of Files, as it installs, in the PinePhone virtual machine.</sub>
</p>

The phone comes with two apps, About and the Store. Every other app is installed by the Store from an online repository, `https://aura.valentin.bzh/pegasi`: a list, `repository.json`, and one file for each package, in the format of [Aura's repository](https://github.com/aura-systems/Aura-Operating-System/tree/main/SRC/Packages).

The Store is behind the Store tile. It lists the repository's apps and the ones the phone has. A tap on a row opens the app's page: what the app is, its version, its size, its author, whether the phone has it, and what it can reach of the system. The button at the top of the page installs the app, updates it or opens it, and Remove is at the bottom while the app is installed. Before anything is installed, a dialog says what the app can reach of the system: the interfaces its package asks for. The button then fills from the left as the install goes. An installed app is one file of the phone's storage, `/Apps/<Name>.pkg`. It gets a tile at once, and is there the next time the phone starts. On a blank disk, the Store offers to set the disk up first. Its code is under `apps/Store/`: about 650 lines of C#, which make a module of 67 KB. Installing an app takes three to five seconds in the virtual machine, nearly all of it the validation of its code.

A download is not trusted. Over https, the server proves itself with a certificate that leads to one of Mozilla's roots and names the host. A package is a zip archive, and the kernel takes nothing of it on its word:

- every place and every size the archive gives is checked against the bytes there are, each file against the CRC-32 the archive keeps of it, and a file's name is one name, with no folder in it;
- the package is the one the list tells of: the same name, and the same interfaces as the list said and the dialog showed;
- each of its modules is validated by the kernel's engine before the package is written to the storage.

A package that fails any of it leaves the phone as it was. The files of a package are stored in its archive as they are, not compressed: the kernel has nothing to inflate them with. Packages are not signed: the phone trusts the one repository whose address is built in its kernel, as far as TLS proves it.

The Store is an app like the others. What it reaches is the `packages` interface, which any app has once its manifest asks for it (see [Apps](#apps)): the list, installing, removing and opening. The app gives no address: the system downloads from the repository it has. [Packages and the Store](docs/app-architecture.md#packages-and-the-store) has the rest.

The network is the virtual machine's: the kernel has no driver for the phone's Wi-Fi or its modem yet. Without a network, the Store says so and lists what is installed.

`make apps` builds the packages, and `scripts/publish-apps.sh <destination>` publishes the ones the phone does not come with: it zips each to `packages/<Name>.pkg` and writes `repository.json` from their manifests, into a folder or over rsync.

| Path | What it holds |
|---|---|
| `src/PegasiOS/Network/` | what downloads: an http or https GET, with a bound on what it takes, over [Cosmos.Network.Http](https://github.com/CosmosOS/Cosmos.Network.Http) |
| `src/PegasiOS/Packages/` | the repository's list, the archive a package travels in, and the package manager: what installs a package, removes one, and reads the installed ones when the phone starts |
| `src/PegasiOS/Apps/Interfaces/PackagesInterface.cs` | the `packages` interface |
| `apps/Store/` | the app |
| `packages/`, `scripts/publish-apps.sh` | the built packages of the apps the phone does not come with, and what publishes them |

## Apps

<p align="center">
  <img src="docs/images/task-manager.png" alt="The Task Manager running in PegasiOS" width="320"><br>
  <sub>The Task Manager, an app in WebAssembly, in the PinePhone virtual machine. The game waits while another app is shown.</sub>
</p>

[How an app runs](docs/app-architecture.md) follows a package from its sources to a tap on one of its buttons: the build, the loading, the contract, the limits and what they cost. This section is the short of it.

An app is a package: a folder of three files, laid out as [Aura's packages](https://github.com/aura-systems/Aura-Operating-System/tree/main/SRC/Packages) are, with a WebAssembly module where Aura has a Lua file. The game's has a fourth, its cartridge.

| File | What it holds |
|---|---|
| `package.xml` | the manifest: the app's name, its two other files, and the interfaces of the system it uses |
| a layout (`TaskManager.xml`) | the app's screen: cards of rows, lists, buttons, labels, bars of commands, dialogs |
| `main.wasm` | the app's code |
| a cartridge (`cosmic-inw4ders.wasm`) | for an app that is a game console: the game, a module of its own that a `Wasm4` of the layout names |

The system draws, the app reacts. The kernel builds the layout with the phone's components and draws it: an app's code never draws, and runs only to answer an event or a timer. The kernel calls two functions the module exports: `start` once, then `run` for each event of the layout the app asked for (`onClick="endTask"` raises `endTask`) and for each of its timers. Each call changes what the elements of the layout show, and returns.

The module reaches nothing but the functions it imports, and it can import only from the interfaces its manifest names. That list is everything the app can do outside its own screen:

| Interface | What it gives | Which apps |
|---|---|---|
| `app` | the elements of the app's own layout, its events, its timers and a line in the log | all |
| `system` | the phone's up time, how its network is set, and what the kernel found of the machine: its panel, its cores, its memory, its storage, its pointer | those whose manifest names it |
| `memory` | the page allocator and the collector, in figures | those whose manifest names it |
| `processes` | what the phone runs and the CPU time of each; ending an app, showing one | those whose manifest names it |
| `storage` | the folders and the files of the phone's volume: listing a folder, making one, renaming and deleting; setting up a blank disk | those whose manifest names it |
| `packages` | the apps an online repository offers and the ones the phone has: installing, removing and opening one | those whose manifest names it |
| `wasm4` | the WASM-4 consoles of the app's layout: running the frames of a cartridge of its package | those whose manifest names it |

The interfaces are written in [WIT](https://github.com/WebAssembly/component-model/blob/main/design/mvp/WIT.md), in `apps/sdk/wit/pegasi.wit`: that file is the contract between an app and the system. A text, a list and a record cross the border laid out as the component model's [canonical ABI](https://github.com/WebAssembly/component-model/blob/main/design/mvp/CanonicalABI.md) says.

A module that imports from an interface its manifest does not name is not loaded. A call the system cannot make sense of (an address outside the app's memory, an element the app never found) stops the app, with the reason on its screen and in the log, and the shell goes on. So does an exception the app's code does not catch. Opening the app again starts it again.

An app has a memory of its own, which the kernel holds to 4 MiB: past it, the app gets an `OutOfMemoryException`. The phone waits while a call into an app runs, so a call may run 20 million instructions and no more: one that goes past stops the app. In the virtual machine that is a little over two seconds, and the longest call of the Task Manager takes a tenth of it. A cartridge is held the same way: its memory is the console's 64 KiB, and a frame of it may run 3.3 million instructions.

A module is validated before any of its code runs: the check that its code stays on its own stack and within the functions and the memory the module declares, which the rest stands on. It is also most of the time a module takes to load, so it is done once, where the kernel is built. The build validates every `.wasm` file it embeds, with the kernel's own engine (`src/PegasiOS.WasmValidator`), and stops on one that is not valid. The kernel loads those files without validating them again. A module that did not come through the build is validated on the phone: the modules of a package the Store installs are validated before the package is written to the storage, and again the first time each is read after the phone starts, since a disk can be written from outside. The imports of every module are matched each time it is loaded.

Every app whose code is loaded is a process, and so is the shell. They all run on the kernel's one loop, which counts the time it spends in each. Only the app on the screen runs: the others wait where they were. A cartridge runs inside its app, and its time is the app's.

The Task Manager is behind the Tasks tile. It shows the CPU's load, the memory, the up time and the processes with their share of the CPU, once a second. Tap a process to select it: End task ends an app, which starts afresh the next time its tile is opened, and Switch to shows it. Its code is under `apps/TaskManager/`: about 330 lines of C#, which make a module of 74 KB with the runtime it carries.

About is an app of the same kind, and the shortest to read: `apps/About/`, 53 lines of C# that make a module of 37 KB. It shows what the kernel found of the machine and how the phone's network is set (its device, its hardware address, and the address, the subnet mask, the gateway and the DNS server the phone has), which it asks the `system` interface for, and who the wallpaper is credited to. The phone takes its address from a DHCP server the first time something needs it: that is About, when nothing was downloaded before it was opened.

Files, the largest of the five, is told of in [The storage](#the-storage), and the Store in [The Store](#the-store).

### Writing an app

[Writing an app in C#](docs/writing-an-app.md) writes one from an empty folder, builds it and opens it in the virtual machine, then goes through what the code has to work with. This section is the short of it.

`apps/<Name>/` holds an app's sources: its `package.xml`, its layout and its code in C#. The code has .NET's own types: `string`, `List<T>`, `Dictionary<TKey, TValue>`, exceptions, lambdas, a garbage collector. [NetWasm](https://github.com/zion-sati/netwasm) compiles it ahead of time into one module, which carries what the app uses of a core library, a runtime and a collector. A module starts at about 19 KB.

The project is three lines, which import `apps/sdk/App.props`, and the app starts in the `Start` method of its `Program` class:

```csharp
using System.Collections.Generic;
using PegasiOS.Sdk;

namespace Hello;

internal static class Program
{
    private static readonly List<uint> s_taps = [];

    public static void Start()
    {
        Element status = App.Find("status");
        status.SetText("Tap the button.");
        App.On("tapped", () =>
        {
            s_taps.Add(Phone.Uptime);
            status.SetText($"{s_taps.Count} taps, the first after {s_taps[0] / 1000} s");
        });
        App.Every(60000, () => App.Log($"{s_taps.Count} taps so far"));
    }
}
```

`apps/sdk` is what an app calls: `App` and `Element`, which every app has, and a class for each interface its manifest asks for (`Phone` for `system`, `Memory`, `Processes`, `Storage`, `Packages`; `wasm4` is `Element.RunFrames`). An element has what its kind has: a text to set and to read, the rows of a list and the ones that are marked, whether a bar or a dialog is shown. NetWasm writes the code under them from `pegasi.wit`.

What it means for the code:

- The app runs when the system calls it: `Start` once, then what it gave `App.On` for an event of its layout and `App.Every` for a timer. Each should return soon, since the phone waits for it.
- An app's project compiles with unsafe code off.
- NetWasm is not at its version 1.0 and has part of .NET's library: no threads, little reflection. A call to a member it lacks is a build error.
- An app answers 64 events and has 8 timers at most. A text it gives the system has 4096 bytes at most, and a list takes 1024 rows at a time.

`make apps` compiles each app, validates its module and its cartridges, and writes its package. The package of an app the phone comes with goes under `src/PegasiOS/Resources/Apps/<Name>/`, which the kernel embeds: those apps are named in `scripts/build-apps.sh` (`BUILT_IN`) and in `src/PegasiOS/Packages/BuiltInPackages.cs`. Every other package goes under `packages/<Name>/`, which `scripts/publish-apps.sh` publishes to the repository the Store installs from. `make apps` writes `NOTICES.txt` beside the packages: the notices of what the modules carry.

`make apps` needs the .NET SDK 10.0.303 or later, which NetWasm asks for, and fetches NetWasm from nuget.org the first time: 1.2 GB of packages. The kernel's own build compiles no app and needs neither: the built packages are in the repository, so commit them with the change that built them.

NetWasm's compiler is not open source. It is under the NetWasm Community License, which makes it free of charge for a person, for an open source project that is not commercial and for a small organization, and asks the others for a commercial agreement: read it (`LICENSE.txt` in the `NetWasm.Sdk` package) before building an app with it. What the compiler puts in a module is under the MIT and Apache-2.0 licenses.

A layout is in the format of Aura's layout files, with a `Screen` where Aura has a `Window`, and the phone's components:

| Element | Attributes | Events |
|---|---|---|
| `Screen`, the root | `title` | `onBack`: Back runs the app's code, which leaves the screen when it wants to |
| `Page`, of elements of the screen: a screen shows one of its pages at a time | `id`, `title` (what the top of the screen says while the page is shown) | |
| `Label` | `id`, `text`, `color` (`text` or `dim`), `wrap` (a long text goes on several lines), `fill` (it takes the height that is left) | |
| `Button` | `id`, `text` | `onClick` |
| `Card`, of `Row` elements | | |
| `Row` | `id`, `label` (on the left), `text` (the value, on the right) | |
| `ListBox`, which a finger scrolls | `id`, `rows` (how many it has room for) or `fill` (it takes the height that is left) | `onChange`, `onTap`, `onHold`, `onMark`, `onEnd` |
| `CommandBar`, of one to five `Command` elements | `id`, `hidden` (until the code shows it) | |
| `Command`, a picture over a word | `id`, `icon`, `text` | `onClick` |
| `Dialog`, over the screen when the code opens it | `id`, `title`, `text`, `accept` and `cancel` (what its two buttons say) | `onAccept` |
| `TextField`, in a `Dialog`, which the keyboard on the screen types in | `id` | |
| `Stack`, of labels and buttons | `orientation` (`vertical` or `horizontal`), `spacing` | |
| `Wasm4`, the screen of a WASM-4 console | `id`, `cartridge` (a `.wasm` file of the package), `scale` | |
| `GamePad`, four directions and two action buttons | `id`, `a` and `b` (what the two action buttons say) | |

An element or an attribute the loader does not know is an error that names it.

Not there yet: reading and writing what a file holds, and copying or moving one. The keyboard on the screen types in a dialog's field only.

## Layout

| Path | What it holds |
|---|---|
| `src/PegasiOS/` | the kernel: `Kernel.cs`, which runs the shell, and `EmbeddedFiles.cs`, which reads what is under `Resources/` |
| `src/PegasiOS/Shell/` | the phone's interface: `PhoneShell.cs`, its skin and the colors of its text, the screens under `Screens/`, the phone's own components under `Components/` (the two bars, a tile, the gamepad, a console's screen) and what builds an app's screen from its layout under `Layout/` |
| `src/PegasiOS/Apps/` | what an app is to the system: its package, the loaded app and its screen as its code reaches it, how a value crosses to a module under `Abi/`, and the interfaces a module imports under `Interfaces/` |
| `src/PegasiOS/Storage/`, `Processes/`, `Hardware/` | the phone's volume, its processes, and what the kernel found of the machine |
| `src/PegasiOS/Packages/`, `Network/` | the phone's packages and the repository more come from, and what downloads |
| `src/PegasiOS/Wasm/`, `Wasm4/` | the WebAssembly engine, and the WASM-4 console |
| `src/PegasiOS/Resources/` | the wallpaper, the skin and the built packages of the apps the phone comes with, which the kernel embeds |
| `packages/` | the built packages of the other apps, which the Store installs once they are published |
| `src/PegasiOS.WasmValidator/` | validates a module with the kernel's engine, where the kernel is built |
| `../Aura.UI` | the UI kit, in a repository of its own: the touch components the shell and the apps' screens are made of are under its `src/Aura.UI/Touch/` |
| `apps/` | the sources of the apps that come as packages, the game's with its cartridge, and `sdk/`, what their code is compiled with: the system's interfaces in WIT and the classes an app calls |
| `scripts/` | build, the PinePhone virtual machine, the screen driver, the script that draws the skin, the one that builds the apps, the one that publishes them |
| `docs/pinephone.md` | the device and its virtual machine |
| `docs/app-architecture.md` | how an app runs, from its sources to a tap |
| `docs/writing-an-app.md` | writing an app in C#, with one built from an empty folder |
| `global.json` | the Cosmos version everything builds against, and the NetWasm version the apps are compiled with |

## License

BSD 3-Clause, see [LICENSE](LICENSE).

The banner and the home screen's wallpaper (`src/PegasiOS/Resources/51-pegasi.png`) are crops of an [ESO image](https://www.eso.org/public/images/eso1517c/), credit ESO/Digitized Sky Survey 2, under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The About app shows the credit.

The console's drawing code and its font are ported from [WASM-4](https://github.com/aduros/wasm4), which is under the ISC license: [src/PegasiOS/Wasm4/LICENSE.md](src/PegasiOS/Wasm4/LICENSE.md) has the notice. The cartridge comes from the same repository: [apps/CosmicInw4ders/LICENSE.md](apps/CosmicInw4ders/LICENSE.md) has the notice and where the file is from. The kernel links [WACS](https://github.com/kelnishi/WACS), under the Apache-2.0 license, from nuget.org.

The kernel also links [Cosmos.Network.Http](https://github.com/CosmosOS/Cosmos.Network.Http), under the BSD 3-Clause license, from nuget.org: a port of .NET nanoFramework's System.Net.Http, which is under the MIT license, with Mozilla's root certificates in it, under the Mozilla Public License 2.0. It brings [BouncyCastle.Cryptography](https://github.com/bcgit/bc-csharp), under the MIT license. `THIRD-PARTY-NOTICES.txt`, in the Cosmos.Network.Http package, has their notices.

An app's module carries parts of [NetWasm](https://github.com/zion-sati/netwasm)'s runtime, under the MIT license, of its collector, under the Apache-2.0 license, and of the libraries that runtime is built on (musl, LLVM's compiler-rt, Emscripten): [src/PegasiOS/Resources/Apps/NOTICES.txt](src/PegasiOS/Resources/Apps/NOTICES.txt) has their notices, and so has each package that is published. NetWasm's compiler is not in this repository: `make apps` fetches it, and it has a license of its own, which [Writing an app](#writing-an-app) tells of.
