# How an app runs

An app on PegasiOS is a package: a manifest, a layout and a WebAssembly module, which the kernel embeds in its image. Every tile of the home screen opens one: the shell has no screen of its own but Home. This page follows a package from its sources to a tap on one of its buttons. It covers the three choices the design stands on, the parts and where each is in the tree, the build, the loading, the contract between a module and the system, the permissions, how the code is called, what holds an app within bounds, the processes, a game console in an app, the engine, what all of it costs, and what is not there yet.

[Writing an app in C#](writing-an-app.md) is the same subject seen from an app's author.

## Three choices

### An app is a module in an interpreter

A Cosmos kernel is one program in one address space: there is no user mode for an app to be shut in. So the border is drawn by WebAssembly. A module reads and writes its own memory and calls the functions it imports, and it has no way to name anything else. The kernel runs it in an interpreter and compiles nothing to machine code.

### The system draws, the app reacts

An app's screen is a layout file, which the kernel builds with the shell's own controls and draws itself. The code never draws and never runs on its own: the kernel calls it for an event or a timer, and each call returns. The phone has one loop, so a call has to be short, and this keeps it short: the app changes what a few elements show, and the kernel does the rest.

### An interface is a permission

The system's functions are grouped in interfaces, and a package's manifest names the ones the app uses. The module is given those and no other, so the manifest is the whole list of what the app can do outside its own screen.

## The parts

```mermaid
flowchart TB
    subgraph build["Where the kernel is built"]
        sources["apps/Laps/<br/>the code in C#, the layout, the manifest"]
        sdk["apps/sdk/<br/>pegasi.wit and the classes an app calls"]
        netwasm["NetWasm<br/>(make apps)"]
        validator["PegasiOS.WasmValidator<br/>the kernel's engine"]
        package["Resources/Apps/Laps/<br/>main.wasm, the layout, the manifest"]
        sources --> netwasm
        sdk --> netwasm
        netwasm --> validator
        validator --> package
    end
    subgraph kernel["In the kernel"]
        screen["AppScreen<br/>the app on the screen"]
        layout["AppLayout<br/>the shell's controls"]
        app["WasmApp<br/>the app interface, events, timers, limits"]
        interfaces["system, memory, processes, wasm4<br/>what the manifest names"]
        engine["IWasmEngine<br/>WACS"]
        module["the module<br/>its code, its runtime, its memory"]
        screen --> layout
        screen --> app
        app --> engine
        engine --> module
        module -.->|imports| app
        module -.->|imports| interfaces
    end
    package -->|embedded in the image| screen
```

| Path | What it holds |
|---|---|
| `apps/sdk/wit/pegasi.wit` | the contract: every function the system gives an app, and the two it calls in one |
| `apps/sdk/` | the app's side of the contract: `App.props`, which an app's project imports, and the classes its code calls |
| `apps/<Name>/` | an app's sources |
| `scripts/build-apps.sh` | `make apps`: compiles each app and writes its package |
| `src/PegasiOS.WasmValidator/` | validates a module with the kernel's engine, on the machine that builds |
| `src/PegasiOS/Resources/Apps/<Name>/` | a built package, which the kernel embeds |
| `src/PegasiOS/Apps/AppPackage.cs` | reads a manifest |
| `src/PegasiOS/Shell/Layout/` | builds a layout's controls, and the elements the code reaches by `id` |
| `src/PegasiOS/Shell/Screens/AppScreen.cs` | an app on the screen: loads it, stops it, unloads it |
| `src/PegasiOS/Apps/Wasm/WasmApp.cs` | a loaded app: the `app` interface, its events, its timers and its limits |
| `src/PegasiOS/Apps/Wasm/AppAbi.cs`, `WasmText.cs`, `AppWriter.cs` | the border: the names on a module, and how a text or a list crosses |
| `src/PegasiOS/Apps/Wasm/AppInterfaces.cs` and the `*Interface.cs` files | the interfaces a manifest can ask for |
| `src/PegasiOS/Hardware/DeviceFacts.cs`, `src/PegasiOS/Apps/PhoneFacts.cs` | what the kernel found of the machine when it started, which `system` hands out |
| `src/PegasiOS/Processes/` | the phone's processes |
| `src/PegasiOS/Wasm4/` | the WASM-4 console a `Wasm4` of a layout runs a cartridge in |
| `src/PegasiOS/Wasm/` | the engine: two interfaces the rest of the kernel names, and WACS behind them |

## From the sources to the image

`make apps` goes through each folder of `apps/` that has a `package.xml`, in two steps:

1. `dotnet publish` with [NetWasm](https://github.com/zion-sati/netwasm). It writes the C# of the system's interfaces from `pegasi.wit`, compiles the app with the SDK's classes, and links one module. The module carries what the app uses of a core library, of a runtime and of a garbage collector.
2. `PegasiOS.WasmValidator` validates the module with the engine the kernel runs it in, and the cartridges the app comes with: the other `.wasm` files of its folder. A module that is not valid stops here.

The package is then written under `src/PegasiOS/Resources/Apps/<Name>/`: the module as `main.wasm`, the layout, the manifest and the cartridges. A build that fails leaves the package that was there. The packages are committed, so the kernel's own build needs neither NetWasm nor the SDK it asks for.

The kernel's build embeds every file under `Resources/`. Before it does, it validates each one named `*.wasm` again, whatever put it there, and stops on one that is not valid.

Validation is what makes a module safe to run: it proves, before any of its code runs, that the code stays on its own stack and within the functions and the memory the module declares. It is also most of the time a module takes to load, and its result is the same every time. So the kernel does it once, where it is built, and loads the modules of its image without validating them again. Bytes that did not come through the build are validated when they are loaded.

## Opening an app

When the phone starts, the shell reads the manifest of each package it is told of (`s_packages` in `PhoneShell.cs`) and gives each a tile. A package whose manifest cannot be read gets no tile and a line in the log. The phone's own apps are in that list like any other: About, Controls, the game and the Task Manager.

Nothing else happens until the tile is opened. Then `AppScreen` loads the app, in this order:

1. It builds the layout: the controls, and an element for each `id`. A control is the shell's own (a button, a row, a switch, a slider) or one of the UI kit's as Aura draws it (an `AuraButton`, a `TextBox`). A `Wasm4` gets its console here, with the cartridge it names loaded in it.
2. It reads the module from the image.
3. It gathers what the module may import: the `app` interface, which every app gets, and one set of functions for each interface the manifest names.
4. The engine instantiates the module with those imports. An import nobody gave stops the load here, and so does a module that starts with more memory than an app may have.
5. It calls `cm32p2_initialize`, where the module's runtime sets itself up.
6. It puts the controls on the screen and lists the app as a process.
7. It calls `start`, the app's own code: the app fills its screen and says which events and timers it answers.

A failure before `start` leaves the screen with `Not loaded:` and the reason, which is also in the log. The shell goes on, and the next time the tile is opened the load is tried again. A fault in `start` itself stops the app as a fault in any later call does: see [Within bounds](#within-bounds).

An app that is loaded stays loaded when another screen is shown. It keeps its module and its memory and waits.

## The contract

`apps/sdk/wit/pegasi.wit` is written in [WIT](https://github.com/WebAssembly/component-model/blob/main/design/mvp/WIT.md), the interface language of WebAssembly's component model. It declares five interfaces (`app`, `system`, `memory`, `processes`, `wasm4`) and one world, `program`, which imports the five and exports two functions. This is the world, without its comments:

```wit
world program {
  import app;
  import system;
  import memory;
  import processes;
  import wasm4;

  export start: func();
  export run: func(action: u32);
}
```

Both sides are written from that file. NetWasm generates the app's side in C#. The kernel's side is written by hand, under `src/PegasiOS/Apps/Wasm/`.

NetWasm builds a plain module, not a component, and gives the world's parts these names on it:

| In the world | On the module |
|---|---|
| the function `find` of the interface `app` | an import named `find`, from `cm32p2\|pegasi:os/app@0.1` |
| `start` | the export `cm32p2\|\|start` |
| `run` | the export `cm32p2\|\|run` |
| what the caller calls once an export has returned, for the module to tidy up | the exports `cm32p2\|\|start_post` and `cm32p2\|\|run_post` |
| the module's memory | the export `cm32p2_memory` |
| the module's allocator | the export `cm32p2_realloc` |
| what sets the runtime up | the export `cm32p2_initialize` |

A module knows numbers only. The other values cross the border laid out as the component model's [canonical ABI](https://github.com/WebAssembly/component-model/blob/main/design/mvp/CanonicalABI.md) says:

| Value | How it crosses |
|---|---|
| a number, a boolean or a case of an enum, as an argument or a result | one 32-bit integer |
| a set of flags, as the buttons held on a gamepad | one 32-bit integer, a bit for each flag |
| a text | an address in the module's memory and a length in bytes, in UTF-8 |
| a list | an address and a count |
| a record | its fields one after the other. A process is 20 bytes: its id, the address and the length of its name, two bytes for `app` and `running`, its CPU time |
| a text, a list or a record a function returns | the function takes one more argument, the address where the kernel writes it: a text's address and its length, a list's address and its count, a record's fields |

Two things cross as numbers that mean nothing outside the app:

- An element of the layout. `app.find` answers a number, from 1, that only this app's `WasmApp` resolves. A number the app was never given stops it.
- An action. `App.On` and `App.Every` keep the app's delegate in a list of the SDK and give the system its place in it. The kernel calls `run` with that number.

### What the kernel checks

The kernel trusts nothing a module hands it:

- Every address and length is checked against the module's memory before a byte is read.
- A text of more than 4096 bytes and a list of more than 1024 rows are refused, which stops the app. What is read is copied into the kernel's own memory.
- To return a text or a list, the kernel needs room in the module's memory, and it hands back a text of any length: what was typed in a text box, the name of a process. It calls the module's allocator, from inside the function the module called, and checks the address it answers before writing there. The allocator is the app's code, so it is believed no more than the rest.
- The memory is asked for again after each call into the module, which may have grown it.

## Permissions

The `Uses` elements of a manifest are the app's permissions. The Task Manager's manifest has three:

```xml
  <Uses interface="system" />
  <Uses interface="memory" />
  <Uses interface="processes" />
```

For each one the kernel makes the functions of that interface and hands them to the engine under the interface's import name. The engine matches every import of the module against what it was handed. A module that imports a function of an interface its manifest does not name has an import nobody gave: it is not loaded.

This check is the engine's own, and it is made each time a module is loaded, validated at build or not.

NetWasm leaves out an import the code never reaches. So a module's imports are what its code can call, and an app that does not use `Processes` imports nothing of it.

| Interface | What it gives | Who has it |
|---|---|---|
| `app` | the elements of the app's own layout, its events, its timers, a line in the log | every app |
| `system` | the phone's up time, and what the kernel found of the machine when it started: the panel's size and its display, the cores online, the memory, the first disk, the pointer, the kernel's version | an app whose manifest names it |
| `memory` | the page allocator and the collector, in figures | an app whose manifest names it |
| `processes` | what the phone runs and the CPU time of each; ending an app, showing one | an app whose manifest names it |
| `wasm4` | the WASM-4 consoles of the app's layout: running the frames of a cartridge of its package | an app whose manifest names it |

## Calling the code

The kernel has one loop, and everything runs in it. On each pass the shell lets the screen shown take the finger and the keys, then gives it its turn, then draws if something changed.

A tap on a button of an app goes this way:

```mermaid
sequenceDiagram
    participant C as The shell's controls
    participant L as AppLayout
    participant A as WasmApp
    participant M as The module
    C->>L: a tap on Lap, its Click
    L->>A: Raise("lap")
    A->>M: run(0)
    M->>A: app.set-items(3, rows)
    A->>C: the list's new rows
    M-->>A: returns
    Note over A: a fault, an end the app asked for or a control<br/>that changed size is dealt with now
```

1. The button calls the handler the layout gave it for `onClick="lap"`.
2. `WasmApp.Raise` looks up the action the app gave for `lap` and calls `run` with it. An event the app gave no action for is a line in the log.
3. The app's code runs. Each of its calls to the system is a function of the kernel, which changes a control or answers a figure. An event carries no value: for a switch that was turned or a slider that was moved, the code asks the control (`app.checked`, `app.value`).
4. The call returns. Only then does the screen act on what happened during it: the app stopped, the app asked for its own end, or a control wants another size and the others have to move.

A timer goes the same way from step 2. The screen shown ticks its app on each pass, and a timer that is due calls `run` with its action.

Only the app on the screen is called. An app that waits gets no event and no tick, and a timer that came due several times while it waited runs once when it is shown again.

## Within bounds

A module cannot reach outside itself, but it could still take all the memory or never return. Two limits hold it, both constants of `WasmApp`:

| Limit | Value | What happens past it |
|---|---|---|
| The module's memory | 64 pages, 4 MiB | growing fails as it does when memory runs out, and the app's runtime throws an `OutOfMemoryException` |
| One call into the app | 20 million instructions | the call is stopped, and the app with it |

The module declares its own memory, and what it declares is not believed. The Task Manager's module says its memory may grow to 2 GiB: the engine sets the maximum to the kernel's figure whatever the module says, and refuses a module that starts above it.

An app also answers 64 events, has 8 timers and holds 256 elements at most.

A cartridge is a module too, and no more trusted than the app it comes with. [A game console in an app](#a-game-console-in-an-app) has what holds it.

An app is stopped by anything it cannot go on from:

- a trap in its code;
- an exception its code did not catch. The kernel sees only that one was thrown, so the SDK writes the exception's message to the log before it leaves the module;
- a call past its budget;
- a call the system refused: an element the layout does not have, a property an element does not have (the rows of a label, the value of a switch), an address outside the memory, a text too long;
- a cartridge of its own that stopped;
- an allocator that answers an address that is not room in the module's memory.

A stopped app is never called again. Its screen keeps its last picture with `Stopped:` and the reason under it, its process ends, and the shell goes on. Opening the tile again loads it afresh.

## Processes

Every app whose module is loaded is a process, and so is the shell. `ProcessTable` lists them: the shell first, then the others in the order they started. A cartridge has no process of its own: it runs inside a call of its app, and its time is the app's.

They all run on the one loop, which tells the table where its time went. What a pass spends in the screen shown (its controls, its app's code, the drawing of its screen) is that app's. The rest of the pass is the shell's. The time the loop waits is nobody's.

The `processes` interface reads that table and does two things to a process: end it and show it. The shell cannot be ended. An app that asks for its own end is running at that moment, and a module cannot be dropped under its own code: it goes once the call returns.

## A game console in an app

Cosmic Inw4ders is a game for [WASM-4](https://wasm4.org), a small console whose cartridges are WebAssembly modules. The phone runs the cartridge as its author built it, in an app that is the console around it.

```mermaid
flowchart LR
    subgraph package["The package"]
        code["main.wasm<br/>the app's code, in C#"]
        cartridge["cosmic-inw4ders.wasm<br/>the cartridge"]
    end
    subgraph kernel["In the kernel"]
        app["WasmApp"]
        pad["GamePad<br/>a control of the shell"]
        console["Wasm4Console<br/>the memory, the drawing functions"]
        view["GameView<br/>the console's screen on the panel"]
    end
    code -->|runs in| app
    cartridge -->|runs in| console
    app -->|app.buttons| pad
    app -->|wasm4.run| console
    console --> view
```

Three things are in the app's package for it:

- The cartridge, a `.wasm` file beside the app's own module.
- Two elements in the layout: `<Wasm4 id="console" cartridge="cosmic-inw4ders.wasm" />`, the console's screen, and `<GamePad id="pad" a="X" b="Z" />`, four directions and two action buttons.
- `<Uses interface="wasm4" />` in the manifest. A layout with a `Wasm4` in a package that does not ask for the interface is not loaded.

The kernel loads the cartridge when it builds the layout, into a console of its own (`src/PegasiOS/Wasm4/`): 64 KiB of memory, which the console gives the cartridge, and the functions a cartridge imports to draw. The cartridge is in another instance of the engine than the app, and neither reaches the other's memory.

The console does nothing until the app says so. On a timer, the app's code reads the buttons held on its gamepad (`app.buttons`) and has the console run the frames that are due (`wasm4.run`), with those buttons held. The kernel runs the cartridge's `update` for each frame, inside that call, then copies the console's screen to the panel. So the app keeps the time and maps the buttons. The cartridge's code runs in the kernel's engine, and what it draws is drawn by the kernel's own code.

A cartridge is held as an app is:

| Limit | Value | What happens past it |
|---|---|---|
| The cartridge's memory | 1 page, 64 KiB, which the console gives it | a cartridge that defines a memory of its own is not loaded |
| One frame, or the cartridge's start | 3,333,333 instructions | the cartridge is stopped, and the app with it |
| Frames in one call of `wasm4.run` | 6, a tenth of a second of the game | the app is stopped |

Six such frames are 20 million instructions, what one call into an app may run. A cartridge that traps, or that hands the console an address outside its memory, is stopped too. The app then stops, and its reason says `wasm4.run: the cartridge stopped:` and why.

What a cartridge traces goes to the log after the app's name. A finger on the console's screen is the cartridge's pointer. The console has no sound yet, and what a cartridge saves is lost when its app ends.

## The engine

The kernel names two interfaces, `IWasmEngine` and `IWasmInstance`, and nothing of what is behind them. Today that is [WACS](https://github.com/kelnishi/WACS), an interpreter written in C#. The seam is there so that the engine can change, to an interpreter of Cosmos's own when there is one.

WACS has two interpreters, and a host picks one by what it asks for in `WasmLoadOptions`:

| | The switch interpreter | The other one |
|---|---|---|
| Speed | the fastest measured in a Cosmos kernel on ARM64 | slower |
| A function of the kernel calls the module back | no | yes, one call back at a time |
| Counts instructions | no | yes |
| Runs | no module of the phone today | the apps and their cartridges |

An app needs both of what the first one lacks. The kernel calls the module's allocator while the module waits for the function it called, and a call has a budget. A cartridge needs the second: a frame has a budget. So everything the phone runs today is in the slower interpreter, and the faster one is there for a host that trusts its module to return.

## What it costs

Measured on the Task Manager in the PinePhone virtual machine, which emulates the phone's CPU. Nothing here was measured on a real PinePhone.

| | |
|---|---|
| The module | 74 KB, from 331 lines of C# |
| Loading it | 140 to 210 ms |
| Its `start` | 10 to 60 ms |
| A refresh of its screen, once a second | 7 ms |
| The longest refresh | 240 ms, about one in 1350: one in which the app's collector runs |
| Its memory | 320 KiB once started, 1.3 MiB at most |
| A call of 20 million instructions | 2.3 s |

On About and Controls, the two smallest apps of the phone, on Cosmos 3.0.97:

| | About | Controls |
|---|---|---|
| The module | 35 KB, from 38 lines of C# | 38 KB, from 59 lines of C# |
| Loading it, as the first module after a boot | 126 to 210 ms | 134 to 180 ms |
| Loading it, after another module | 79 to 138 ms | 78 to 151 ms |
| Its `start` | 39 to 52 ms as the first module, 5 to 6 ms after another | 36 to 37 ms as the first module, 3 to 4 ms after another |

Both were screens the shell built when it started, and showed at once. As apps, the first one opened after a boot takes about a fifth of a second, its load and its start together, and one opened after another about a tenth. The phone boots in the same time as before: 7.2 to 7.5 s to the home screen, six boots each way.

And on Cosmic Inw4ders, the console and its cartridge. These come from a kernel built against Cosmos with the fix of its collector for types built at runtime ([CosmosOS/Cosmos#3437](https://github.com/CosmosOS/Cosmos/pull/3437)), which a cartridge needs: see [On Cosmos 3.0.97](#on-cosmos-3097).

| | |
|---|---|
| The app's module | 37 KB, from 167 lines of C# |
| The cartridge | 33 KB |
| Loading the cartridge | 117 to 190 ms, 49 to 88 ms when the app is opened again |
| Loading the app's module | 70 to 87 ms |
| Its `start` | 34 to 44 ms, 1 ms when the app is opened again |
| A frame of the cartridge | about 22,000 instructions, 92,000 at most, counted on Linux with the kernel's own files |
| The app's own code in a call | about 600 instructions |
| The game's rate | 60 frames a second, run in 39 to 47 calls a second: over four minutes of play |
| Their memory | 320 KiB for the app, 64 KiB for the cartridge |

### On Cosmos 3.0.97

The release `global.json` pins has a defect in its collector: it does not see an object whose type was built at runtime, and frees what only that object still holds. The engine has such objects, so the defect reaches whatever loads a module. Its fix is merged in Cosmos ([CosmosOS/Cosmos#3437](https://github.com/CosmosOS/Cosmos/pull/3437)) and is in no release yet. Until the pin moves, on that release:

- A cartridge halts the kernel at the first collection after it is loaded: opening the game does, each time.
- About, Controls and the Task Manager ran in each of four boots that opened the three, ended two from the Task Manager and opened them again, through 31 collections each.
- One sequence halted the kernel in each of four boots. It opens an app and then packages made to fail, one after the other, and the halt is at the load of the fifth package's module, inside the engine. The tree before About and Controls became apps ran that sequence three times of three on the same release, with the same packages, and this tree built against Cosmos with the fix ran it three times of three.

So on the pinned release a halt can come from any app, not from the game alone, and which sequence meets it changes from one build of the kernel to the next. Every tile of the phone opens an app, so nothing but Home is out of its reach until the pin moves.

## Not there yet

- Packages are a part of the kernel's image. Nothing installs one while the phone runs, and nothing reads a manifest's `version`, `author` or `description`.
- An app that is not on the screen does no work.
- The system has no interface for the date, for files or for the network.
- A list does not scroll, and the phone has no keyboard on its screen: a `TextBox` takes the keys of a keyboard on the dock.
- Only the module's own memory is limited. What the kernel holds for an app (its controls, its module once decoded) is not counted.
