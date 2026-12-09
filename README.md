![The sky around the star 51 Pegasi](docs/images/51-pegasi.jpg)<br>
<sub>The sky around the star 51 Pegasi. Credit: [ESO/Digitized Sky Survey 2](https://www.eso.org/public/images/eso1517c/)</sub>

# PegasiOS

A phone operating system written in C# on [Cosmos](https://github.com/CosmosOS/Cosmos) gen3. The first target is the [PinePhone Beta Edition with Convergence Package](docs/pinephone.md).

PegasiOS is at its first steps: a kernel that boots in a virtual machine shaped like the phone, runs a small touch shell and plays a first app, a game in WebAssembly. It does not run on a real PinePhone yet.

<p align="center">
  <img src="docs/images/pegasios-in-qemu.png" alt="PegasiOS in the PinePhone virtual machine" width="640"><br>
  <sub>PegasiOS in the PinePhone virtual machine: the home screen on the phone's panel, and the boot log on the firmware's framebuffer.</sub>
</p>

## What works

- The kernel builds for ARM64 against Cosmos 3.0.97 from nuget.org.
- It boots in QEMU on a machine with the phone's CPU model, memory, panel size and storage size.
- It runs a shell on the 720x1440 panel: a status bar, a navigation bar with Back and Home, and four screens. Home has the clock and a tile per screen over a wallpaper, About lists the hardware the kernel found, Controls has a switch, a slider and a button that work, and the last one is a game.
- The shell's controls are built on [Aura.UI](https://github.com/aura-systems/Aura.UI), the UI kit of Aura Operating System: a library with a repository of its own, which other Cosmos kernels can reference too. They are drawn from a skin in the kit's format: see [The skin](#the-skin).
- It runs a WebAssembly module: [Cosmic Inw4ders](https://wasm4.org/play/cosmic-inw4ders), a game for the [WASM-4](https://wasm4.org) console, plays from its tile on the home screen. See [The first app](#the-first-app).
- The mouse stands in for the finger: the pointer is where the finger is, a click is a tap. Escape is Back.

[docs/pinephone.md](docs/pinephone.md) has the phone's specifications, what the virtual machine reproduces of them, and what the real device still needs.

## Requirements

- The [.NET 10 SDK](https://dotnet.microsoft.com/download).
- The Cosmos tools (clang, lld, xorriso, QEMU with the ARM64 firmware): `dotnet tool install -g Cosmos.Tools`, then `cosmos install`.
- The Aura.UI repository cloned next to this one, as `../Aura.UI`: the kernel builds the UI kit from that clone. A build without it stops with a message that says so.

## Build and run

```bash
make build    # output-arm64/PegasiOS.iso
make run      # build, then boot it in a QEMU window
make shot     # build, boot without a window, save the screen to out/home.png
make skin     # draw the shell's skin again, after a change to scripts/make-skin.py
```

The first build installs the Cosmos IL patcher of the pinned version under `.tools/`, so the global tools of the machine are not touched.

QEMU opens two windows: the tall one is the phone's panel, the other is the firmware's framebuffer, where the boot log is drawn. Click the panel to give it the mouse, and press Ctrl+Alt+G to take it back. The kernel log is on the terminal.

`scripts/vm-drive.py` boots the kernel without a window and plays steps on it (move the finger, tap, type a key, take a screenshot). It is how a change to the shell is checked. The finger starts at the center of the panel and `move` is relative, so this opens the Controls tile and saves what it shows:

```bash
python3 -I scripts/vm-drive.py --out out sleep=1 move=0,-272 sleep=0.4 tap sleep=0.8 shot=controls
```

The shell writes what it does on the serial line (`[PegasiOS] screen Controls`, `[PegasiOS] taps 2`), which lands in `out/uart.log`.

## The skin

The shell's controls (the buttons, the switch, the slider, the tiles, the cards and their rows, the two bars) are not drawn in code. Each one asks the shell's skin for its frames by name (`ShellSkin.GetFrame("button.normal")`) and the UI kit draws them, stretching what has to stretch. The skin is two files in the kit's format, under `src/PegasiOS/Resources/Themes/`:

| File | What it holds |
|---|---|
| `PegasiSheet.bmp` | every picture, on one sheet |
| `Pegasi.skin.xml` | the frames: where each picture is on the sheet and how it stretches |

`scripts/make-skin.py` writes both, and the colors, the sizes and the shapes are in it. To change how a control looks, change the script, run `make skin`, build, and commit the script with the two files. The kernel build does not run the script.

The kit's own components (the Aura button and the text box of the Controls screen) keep the kit's skin. A frame the shell asks for and the skin does not have stops the shell at boot, with a line on the serial log that names it.

## The first app

<p align="center">
  <img src="docs/images/cosmic-inw4ders.png" alt="Cosmic Inw4ders running in PegasiOS" width="320"><br>
  <sub>Cosmic Inw4ders, a WASM-4 game by Pierro, in the PinePhone virtual machine.</sub>
</p>

Apps on PegasiOS are meant to be WebAssembly modules: code the kernel can run without trusting it, because a module reaches nothing but the functions its host hands it. The first one is a game. The Inw4ders tile opens [Cosmic Inw4ders](https://wasm4.org/play/cosmic-inw4ders), a cartridge for [WASM-4](https://wasm4.org), a small console whose games are WebAssembly modules that draw on a screen of 160 by 160 pixels in four colors.

Three pieces run it, each under `src/PegasiOS/`:

| Path | What it holds |
|---|---|
| `Wasm/` | the engine: what loads a module, hands it its imports and calls its exports. The rest of the kernel names two interfaces only (`IWasmEngine`, `IWasmInstance`); behind them is [WACS](https://github.com/kelnishi/WACS), an interpreter written in C# |
| `Wasm4/` | the console: its memory, its drawing functions and its font, over any engine |
| `Shell/Screens/GameScreen.cs` | the screen: the console's picture four times larger, a gamepad under it, and what runs a frame sixty times a second |

Play with a finger on the gamepad, or on a keyboard: the arrows, X or the space bar, Z or C. Back leaves the game, which waits where it was.

The console has no sound yet, and what a cartridge saves is lost when the kernel stops. Another cartridge is a `.wasm` file under `src/PegasiOS/Resources/Carts/` and one more `GameScreen` in `Shell/PhoneShell.cs`.

## Layout

| Path | What it holds |
|---|---|
| `src/PegasiOS/` | the kernel: `Kernel.cs`, the shell under `Shell/`, its touch controls under `Shell/Controls/`, the WebAssembly engine under `Wasm/`, the WASM-4 console under `Wasm4/`, the wallpaper, the shell's skin and the cartridge under `Resources/` |
| `scripts/` | build, the PinePhone virtual machine, the screen driver, the script that draws the skin |
| `docs/pinephone.md` | the device and its virtual machine |
| `global.json` | the Cosmos version everything builds against |

## License

BSD 3-Clause, see [LICENSE](LICENSE).

The banner and the home screen's wallpaper (`src/PegasiOS/Resources/51-pegasi.png`) are crops of an [ESO image](https://www.eso.org/public/images/eso1517c/), credit ESO/Digitized Sky Survey 2, under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The About screen shows the credit.

The console's drawing code and its font are ported from [WASM-4](https://github.com/aduros/wasm4), which is under the ISC license, and the cartridge comes from the same repository: [src/PegasiOS/Wasm4/LICENSE.md](src/PegasiOS/Wasm4/LICENSE.md) has the notice and where the cartridge is from. The kernel links [WACS](https://github.com/kelnishi/WACS), under the Apache-2.0 license, from nuget.org.
