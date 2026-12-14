# Browser

The Browser shows web pages: it opens Google, and any address it is given. The system downloads each page, runs its scripts and paints it, with [Meziantou.Framework.WebPlatform](https://github.com/meziantou/Meziantou.Framework), an engine of HTML, CSS, the DOM and JavaScript written in C#, which the kernel carries. The Store installs it.

<p align="center">
  <img src="../../docs/images/browser-google.png" alt="Google in the Browser of PegasiOS" width="640"><br>
  <sub>Google in the Browser, in the PinePhone virtual machine: the page once it has loaded, then its search, with the suggestions for a word typed on the keyboard.</sub>
</p>

The page takes the screen, over a bar of two commands. A finger taps the page and drags it to scroll it. Once the page was tapped, a keyboard plugged into the phone types in what has its focus, and Enter sends a form. Reload loads the page again. Address asks for an address: one without `https://` gets it, and words that are no address are looked for with Google.

The page is laid out as on a phone 336 pixels wide, two of the panel's pixels to one of the page's. The system runs it 40 ms on each pass of its loop at most, so the phone answers while a page loads, and paints it again once a second while it changes. In the virtual machine, under QEMU's emulation of the phone's CPU, Google takes about a minute to load: some forty downloads over https, its scripts interpreted with no compiler.

The app's code is about 70 lines of C#, which make a module of 52 KB. The page never passes through it: the app only gives the system an address.

## What it reaches

An app reaches nothing of the system but the interfaces its manifest names. The Browser's names one:

| Interface | What the Browser does with it |
|---|---|
| `web` | has a `WebView` in its layout. The interface has no function: asking for it lets the app's screen reach the network through a page |

## Sources

| File | What it holds |
|---|---|
| `package.xml` | the manifest |
| `Browser.xml` | the screen: the page (a `WebView`), a bar of commands and the dialog that asks for an address |
| `Program.cs` | answers the commands: loads the page again, or opens the address given |

`make apps` builds the package under `packages/Browser/`, which the Store installs once it is published.

What the Browser stands on in the kernel:

| Path | What it holds |
|---|---|
| [`src/PegasiOS/Web/WebPage.cs`](../../src/PegasiOS/Web/WebPage.cs) | a page of the web engine: its scripts, its loop, a finger and the keys, its pixels |
| [`src/PegasiOS/Web/PhoneDocumentLoader.cs`](../../src/PegasiOS/Web/PhoneDocumentLoader.cs) | what a page downloads with: Cosmos's HTTP client, the redirects, and gzip, deflate and Brotli decoded |
| [`src/PegasiOS/Shell/Components/WebView.cs`](../../src/PegasiOS/Shell/Components/WebView.cs) | the page on the screen, run and painted a while on each pass of the loop |
| [`src/PegasiOS/Shell/Layout/Elements/WebViewElement.cs`](../../src/PegasiOS/Shell/Layout/Elements/WebViewElement.cs) | the `WebView` element the app's code finds |
| [`src/PegasiOS/Apps/Interfaces/WebInterface.cs`](../../src/PegasiOS/Apps/Interfaces/WebInterface.cs) | the `web` interface |
