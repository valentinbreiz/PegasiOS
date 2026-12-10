# How an app runs

An app on PegasiOS is a package: a manifest, a layout and a WebAssembly module, which the kernel embeds in its image. This page follows one from its sources to a tap on one of its buttons. It covers the three choices the design stands on, the parts and where each is in the tree, the build, the loading, the contract between a module and the system, the permissions, how the code is called, what holds an app within bounds, the processes, the engine, what all of it costs, and what is not there yet.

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
        interfaces["system, memory, processes<br/>what the manifest names"]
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
| `src/PegasiOS/Processes/` | the phone's processes |
| `src/PegasiOS/Wasm/` | the engine: two interfaces the rest of the kernel names, and WACS behind them |

## From the sources to the image

`make apps` goes through each folder of `apps/` that has a `package.xml`, in two steps:

1. `dotnet publish` with [NetWasm](https://github.com/zion-sati/netwasm). It writes the C# of the system's interfaces from `pegasi.wit`, compiles the app with the SDK's classes, and links one module. The module carries what the app uses of a core library, of a runtime and of a garbage collector.
2. `PegasiOS.WasmValidator` validates the module with the engine the kernel runs it in. A module that is not valid stops here.

The package is then written under `src/PegasiOS/Resources/Apps/<Name>/`: the module as `main.wasm`, the layout and the manifest. A build that fails leaves the package that was there. The packages are committed, so the kernel's own build needs neither NetWasm nor the SDK it asks for.

The kernel's build embeds every file under `Resources/`. Before it does, it validates each one named `*.wasm` again, whatever put it there, and stops on one that is not valid.

Validation is what makes a module safe to run: it proves, before any of its code runs, that the code stays on its own stack and within the functions and the memory the module declares. It is also most of the time a module takes to load, and its result is the same every time. So the kernel does it once, where it is built, and loads the modules of its image without validating them again. Bytes that did not come through the build are validated when they are loaded.

## Opening an app

When the phone starts, the shell reads the manifest of each package it is told of (`s_packages` in `PhoneShell.cs`) and gives each a tile. A package whose manifest cannot be read gets no tile and a line in the log.

Nothing else happens until the tile is opened. Then `AppScreen` loads the app, in this order:

1. It builds the layout: the controls, and an element for each `id`.
2. It reads the module from the image.
3. It gathers what the module may import: the `app` interface, which every app gets, and one set of functions for each interface the manifest names.
4. The engine instantiates the module with those imports. An import nobody gave stops the load here, and so does a module that starts with more memory than an app may have.
5. It calls `cm32p2_initialize`, where the module's runtime sets itself up.
6. It puts the controls on the screen and lists the app as a process.
7. It calls `start`, the app's own code: the app fills its screen and says which events and timers it answers.

A failure before `start` leaves the screen with `Not loaded:` and the reason, which is also in the log. The shell goes on, and the next time the tile is opened the load is tried again. A fault in `start` itself stops the app as a fault in any later call does: see [Within bounds](#within-bounds).

An app that is loaded stays loaded when another screen is shown. It keeps its module and its memory and waits.

## The contract

`apps/sdk/wit/pegasi.wit` is written in [WIT](https://github.com/WebAssembly/component-model/blob/main/design/mvp/WIT.md), the interface language of WebAssembly's component model. It declares four interfaces (`app`, `system`, `memory`, `processes`) and one world, `program`, which imports the four and exports two functions. This is the world, without its comments:

```wit
world program {
  import app;
  import system;
  import memory;
  import processes;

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
| a text | an address in the module's memory and a length in bytes, in UTF-8 |
| a list | an address and a count |
| a record | its fields one after the other. A process is 20 bytes: its id, the address and the length of its name, two bytes for `app` and `running`, its CPU time |
| a list a function returns | the function takes one more argument, the address where it writes the list's address and its count |

Two things cross as numbers that mean nothing outside the app:

- An element of the layout. `app.find` answers a number, from 1, that only this app's `WasmApp` resolves. A number the app was never given stops it.
- An action. `App.On` and `App.Every` keep the app's delegate in a list of the SDK and give the system its place in it. The kernel calls `run` with that number.

### What the kernel checks

The kernel trusts nothing a module hands it:

- Every address and length is checked against the module's memory before a byte is read.
- A text of more than 4096 bytes and a list of more than 1024 rows are refused, which stops the app. What is read is copied into the kernel's own memory.
- To return a text or a list, the kernel needs room in the module's memory. It calls the module's allocator, from inside the function the module called, and checks the address it answers before writing there. The allocator is the app's code, so it is believed no more than the rest.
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
| `system` | the phone's up time | an app whose manifest names it |
| `memory` | the page allocator and the collector, in figures | an app whose manifest names it |
| `processes` | what the phone runs and the CPU time of each; ending an app, showing one | an app whose manifest names it |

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
3. The app's code runs. Each of its calls to the system is a function of the kernel, which changes a control or answers a figure.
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

An app is stopped by anything it cannot go on from:

- a trap in its code;
- an exception its code did not catch. The kernel sees only that one was thrown, so the SDK writes the exception's message to the log before it leaves the module;
- a call past its budget;
- a call the system refused: an element the layout does not have, a property an element does not have, an address outside the memory, a text too long;
- an allocator that answers an address that is not room in the module's memory.

A stopped app is never called again. Its screen keeps its last picture with `Stopped:` and the reason under it, its process ends, and the shell goes on. Opening the tile again loads it afresh.

## Processes

Every app whose module is loaded is a process, and so are the shell and a cartridge of the game. `ProcessTable` lists them: the shell first, then the others in the order they started.

They all run on the one loop, which tells the table where its time went. What a pass spends in the screen shown (its controls, its app's code, the drawing of its screen) is that app's. The rest of the pass is the shell's. The time the loop waits is nobody's.

The `processes` interface reads that table and does two things to a process: end it and show it. The shell cannot be ended. An app that asks for its own end is running at that moment, and a module cannot be dropped under its own code: it goes once the call returns.

## The engine

The kernel names two interfaces, `IWasmEngine` and `IWasmInstance`, and nothing of what is behind them. Today that is [WACS](https://github.com/kelnishi/WACS), an interpreter written in C#. The seam is there so that the engine can change, to an interpreter of Cosmos's own when there is one.

WACS has two interpreters, and a host picks one by what it asks for in `WasmLoadOptions`:

| | The switch interpreter | The other one |
|---|---|---|
| Speed | the fastest measured in a Cosmos kernel on ARM64 | slower |
| A function of the kernel calls the module back | no | yes, one call back at a time |
| Counts instructions | no | yes |
| Runs | the WASM-4 console | the apps |

An app needs both of what the first one lacks. The kernel calls the module's allocator while the module waits for the function it called, and a call has a budget. So apps run in the slower interpreter and the game keeps the faster one.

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

## Not there yet

- Packages are a part of the kernel's image. Nothing installs one while the phone runs, and nothing reads a manifest's `version`, `author` or `description`.
- An app that is not on the screen does no work.
- The system has no interface for the date, for files or for the network.
- A list does not scroll, and no text is typed into an app.
- Only the module's own memory is limited. What the kernel holds for an app (its controls, its module once decoded) is not counted.
