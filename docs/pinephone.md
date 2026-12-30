# PinePhone Beta Edition with Convergence Package

The first device PegasiOS targets. The figures below come from the PINE64 store page and the PINE64 documentation, both read on 18 November 2026:

- <https://pine64.com/product/pinephone-beta-edition-with-convergence-package/>
- <https://pine64.org/documentation/PinePhone/Further_information/Specifications/>
- <https://pine64.org/documentation/PinePhone/Further_information/Components/>
- <https://pine64.org/2021/03/19/beta-edition-pre-orders/>

## Specifications

| | |
|---|---|
| Body | 160.5 x 76.6 x 9.2 mm, 185 g, plastic, black, Micro-SIM |
| Display | 5.95 inch HD IPS, capacitive touchscreen, 16M colors, 1440x720, 18:9 |
| Chipset | Allwinner A64 |
| CPU | 64-bit quad-core ARM Cortex-A53, 1.2 GHz (clocked at 1.152 GHz on the PinePhone) |
| GPU | Mali-400 MP2 |
| Memory | 3 GB LPDDR3 SDRAM |
| Storage | 32 GB eMMC, microSD slot (SDHC and SDXC, up to 2 TB) |
| Main camera | 5 MP, 1/4", LED flash |
| Selfie camera | 2 MP, f/2.8, 1/5" |
| Sound | mono loudspeaker, 3.5 mm stereo jack with microphone |
| Modem | Quectel EG25-G: LTE-FDD B1/B2/B3/B4/B5/B7/B8/B12/B13/B18/B19/B20/B25/B26/B28, LTE-TDD B38/B39/B40/B41, WCDMA B1/B2/B4/B5/B6/B8/B19, GSM 850/900/1800/1900 MHz |
| WLAN | Wi-Fi 802.11 b/g/n, single band, hotspot |
| Bluetooth | 4.0, A2DP |
| GNSS | GPS, GLONASS, BeiDou, Galileo, QZSS, with A-GPS |
| USB | Type-C, USB host, DisplayPort Alternate Mode output |
| Sensors | accelerometer, gyroscope, proximity, ambient light, magnetometer |
| Actuator | vibration motor |
| Privacy switches | modem (with GNSS), Wi-Fi and Bluetooth, microphone, cameras |
| Battery | removable Li-Po, 2750 to 3000 mAh, Samsung J7 form factor |
| Charging | USB Type-C, 15 W (5 V 3 A), USB PD |
| In the box | the phone, a USB-A to USB-C cable, a USB-C docking bar (2 USB Type-A host ports, digital video out, 10/100 Ethernet) |
| Board | PCBA revision 1.2b |
| Shipped OS | Manjaro with Plasma Mobile |

The Convergence Package is the 3 GB / 32 GB variant with the dock. The plain Beta Edition has 2 GB and 16 GB.

## Components

What a driver has to talk to, from the Components page of the documentation.

| Part | Model |
|---|---|
| LCD | Xingbangda XBD599 (MIPI DSI) |
| Touchscreen | Goodix GT917S |
| Power management, power button, fuel gauge | X-Powers AXP803 |
| Wi-Fi and Bluetooth | Realtek RTL8723CS |
| Modem and GNSS | Quectel EG25-G |
| Rear camera | OmniVision OV5640 |
| Front camera | GalaxyCore GC2145 |
| Camera flash | SGMICRO SGM3140 |
| Accelerometer and gyroscope | InvenSense MPU-6050 |
| Magnetometer | ST LIS3MDL (the documentation says the Beta Edition carries a Voltafield AF8133L in its place) |
| Ambient light and proximity | SensorTek STK3335 |
| Notification LED | RGB LED |
| Volume buttons | on the SoC's KEYADC |
| Serial console | on the headphone jack, when hardware switch 6 is off |

## Documentation

What the drivers are written from. None of these files is copied into this repository: the PDFs are their makers', and some are marked confidential though PINE64 publishes them.

| Part | Document |
|---|---|
| SoC | [Allwinner A64 User Manual 1.0](https://files.pine64.org/doc/datasheet/pine64/Allwinner_A64_User_Manual_V1.0.pdf), [A64 Datasheet 1.1](https://files.pine64.org/doc/datasheet/pine64/A64_Datasheet_V1.1.pdf) |
| Board | [PinePhone mainboard schematic 1.2b](https://files.pine64.org/doc/PinePhone/PinePhone%20v1.2b%20Released%20Schematic.pdf), the Beta Edition's board |
| Power | [AXP803 datasheet 1.0](https://files.pine64.org/doc/datasheet/pine64/AXP803_Datasheet_V1.0.pdf) |
| Touch controller | [GT917S datasheet](https://files.pine64.org/doc/datasheet/pinephone/GT917S-Datasheet.pdf) for the bus and the reset; its registers are those of Goodix's GT9 family, in the [GT911 Programming Guide, rev. 10](https://www.lcd-module.de/fileadmin/eng/pdf/zubehoer/GT911_Programming_Guide_Rev.10.pdf) |
| Panel | [LCD-QZ01 specification](https://files.pine64.org/doc/datasheet/pinephone/PinePhone%20LCD-QZ01.pdf), [ST7703 datasheet](https://files.pine64.org/doc/datasheet/pinephone/ST7703_DS_v01_20160128.pdf) |
| How Linux wires it | `arch/arm64/boot/dts/allwinner/sun50i-a64-pinephone.dtsi` and `sun50i-a64.dtsi` in the [Linux tree](https://github.com/torvalds/linux/tree/master/arch/arm64/boot/dts/allwinner) |

PINE64's [Datasheets](https://pine64.org/documentation/PinePhone/Further_information/Datasheets/) and [Schematics](https://pine64.org/documentation/PinePhone/Further_information/Schematics_and_certifications/) pages list the rest: cameras, eMMC, battery, Wi-Fi, modem.

## The virtual machine

`scripts/run-pinephone.sh` boots PegasiOS in QEMU. QEMU has no Allwinner A64 machine (its Allwinner boards, `cubieboard`, `orangepi-pc` and `bpim2u`, are 32-bit), so the VM is the generic ARM64 `virt` machine given the shape of the phone. It has the phone's CPU model, core count, memory, panel size and storage size. It does not have its chips. It has one thing the kernel cannot use on the phone yet: a network.

| PinePhone | Virtual machine |
|---|---|
| 4 Cortex-A53 cores | `-cpu cortex-a53 -smp 4` |
| 3 GB of RAM | `-m 3072M` |
| 720x1440 panel (portrait) | virtio-gpu, `xres=720,yres=1440` |
| Goodix touchscreen | virtio mouse: the pointer is the finger, a click is a tap |
| 32 GB eMMC | `emmc.img`, a 32 GB sparse image on virtio-blk, blank until the Store or Files sets it up |
| serial console on the jack | PL011 UART on stdio |
| U-Boot, device tree | EDK2 UEFI firmware, Limine, ACPI |
| Wi-Fi, modem | no radio: a virtio-net device behind QEMU's own NAT, which the Store reaches the online repository of apps through. `--offline` boots without it |
| Bluetooth, cameras, sensors, battery | absent |

<p align="center">
  <img src="images/about-app.png" alt="About running in PegasiOS" width="320"><br>
  <sub>About, in the PinePhone virtual machine: what the kernel found of the machine, and how its network is set.</sub>
</p>

What the About app reports on this VM (Cosmos 3.0.109):

- Display: `720x1440 virtio-gpu`.
- CPU: one core online. Cosmos 3.0.109 counts a single CPU on ARM64 (`ARM64PlatformInitializer.GetCpuCount` returns 1), so the three others are never started.
- Memory: 2779 MB. Cosmos's page allocator takes the largest usable region of the memory map, not all of the 3072 MB.
- Storage: `vblk0`, 32 GB.
- Touch: `virtio-mouse`. Cosmos's pointer manager takes the buttons of an absolute device and not its position (`MouseManager.HandleAbsolute`), so a tablet or a touch device would not move the pointer: the VM uses a relative mouse.
- Network: `virtio-net`, with the hardware address QEMU gives its device, `52:54:00:12:34:56`, and what QEMU's own DHCP server leases it: the IP address `10.0.2.15`, the subnet mask `255.255.255.0`, the gateway `10.0.2.2` and the DNS server `10.0.2.3`. The phone asks for that lease the first time something needs the network, which is About when nothing was downloaded before it was opened. With `--offline` the six rows read `none`.

## Touch panel

How the panel's controller is wired, from the schematic and the device tree:

| | |
|---|---|
| Controller | Goodix GT917S at I2C address 0x5D, which it takes when INT is held low during its reset |
| Bus | TWI0 of the A64, at 0x01C2AC00: SCL on PH0, SDA on PH1 (function 2 of both pins), 2 kΩ pull-ups |
| INT | PH4 |
| RESET | PH11 |
| Power | GPIO0-LDO of the AXP803, 3.3 V, which also powers the LCD and the bus's pull-ups. The AXP803 starts with it off |
| Clocks | TWI0's gate is bit 0 of the CCU's `BUS_CLK_GATING_REG3` (0x01C2006C), its reset bit 0 of `BUS_SOFT_RST_REG4` (0x01C202D8). It counts from APB2, 24 MHz out of reset |

The driver is in `src/PegasiOS/Hardware/`, in three layers:

- `Io/`: what a driver needs of the machine, as interfaces: registers, a GPIO line, an I2C bus, a wait. Nothing below names a type of Cosmos, so the same files run in the kernel and in a test on Linux.
- `A64/`: the A64's TWI controller as a polled I2C master, and what the touch panel needs of the CCU and of the pin controller.
- `Touch/`: the GT917S (its reset, which chooses the address, its identification, and its reports at 0x814E, one record of 8 bytes a finger) and `PinePhoneTouch`, the panel as a pointer: where the first finger is on the screen and whether a finger is down. That is what the kit's `PointerManager.Update(x, y, leftButton, rightButton)` takes, in place of the kernel's mouse.

It was checked on Linux, the driver's files compiled as they are. Its I2C transfers ran against QEMU's model of the controller, on the `orangepi-pc` machine (Allwinner H3), whose TWI controllers are the A64's, with an EEPROM of 16-bit addresses at 0x5D standing for the GT917S: it held the controller's identification and each report the test wrote into it. QEMU has no pin controller on that machine, so the pins' registers and the reset's timing were recorded and read back against the values of the A64 manual and of Goodix's guide. The 28 checks cover the bus clock, the pins, the reset's timing, the identification, one and two fingers, the release, a report that makes no sense, an address nobody answers and a screen of another size. A model is not the chip: the GT917S itself, its timing, and whether writing 1 clears the A64's interrupt flag (QEMU's model raises it again after any write) are proven only when the phone runs it.

The kernel does not start it yet. A driver of Cosmos reaches registers through a node of the driver kit, and Cosmos 3.0.109 publishes none for the A64's devices: from a device tree it takes a PCI host and virtio devices only. The kernel can publish them itself, as [GlieseOS](https://github.com/valentinbreiz/GlieseOS) does for its watch. The next section has what the phone needs first.

## What the real phone needs

Only the touch panel's driver is written, and the kernel does not start it. The VM proves the kernel, the shell and its components, not the hardware. Booting on a PinePhone needs at least:

- a boot path: the phone starts U-Boot and hands over a device tree, where the VM gives UEFI and ACPI. Tow-Boot, the U-Boot PINE64 points to, offers UEFI boot, which is how Limine starts in the VM, but it does not turn the display on. Limine on it is not tried;
- a serial console on the A64's UART0 (0x01C28000), compatible with a 16550: Cosmos 3.0.109 writes to the PL011 of `virt` at 0x09000000;
- the A64's GIC-400, at 0x01C81000, read from the device tree: Cosmos 3.0.109 reads a GICv3 there, and the GIC-400 is a GICv2, which it takes from ACPI, or else at the addresses of `virt`;
- a node of the driver kit for each device a driver is written for, published by the kernel as GlieseOS does, so a driver can take TWI0 by its `compatible` and reach its registers;
- the AXP803, over the A64's RSB bus, for power: GPIO0-LDO first, without which the panel, the touch controller and its bus have none. Then the battery level and the power button;
- the display pipeline of the A64 (display engine, TCON0, MIPI DSI) and the XBD599 panel with its ST7703 controller;
- the touch driver above, started from its node, giving the shell's pointer the finger;
- the A64 MMC controller for the eMMC and the microSD card;
- a network: the RTL8723CS for Wi-Fi, or the modem. Without one the Store has no repository to read, and the phone has About, Settings and the Store for apps.
