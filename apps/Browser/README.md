# Browser

The Browser shows web pages: it opens Google, and any address it is given. The system downloads each page, runs its scripts and paints it, with [Meziantou.Framework.WebPlatform](https://github.com/meziantou/Meziantou.Framework), an engine of HTML, CSS, the DOM and JavaScript written in C#, which the kernel carries. The Store installs it.

<p align="center">
  <img src="../../docs/images/browser-google.png" alt="Google in the Browser of PegasiOS" width="640"><br>
  <sub>Google in the Browser, in the PinePhone virtual machine: the page once it has loaded, then the address bar tapped, its address selected over the keyboard.</sub>
</p>

The page takes the whole panel but the navigation bar, under the bar a browser has: Reload on the left, then the page's address. A tap on the address brings up the keyboard with the address selected, so a key typed replaces it. Enter opens what was typed: an address without `https://` gets it, and words that are no address are looked for with Google. Back, or a tap on the page, hides the keyboard and puts the page's address back. The bar follows the page: a link, a redirect or a form that leads elsewhere writes the new address in it. A finger taps the page and drags it to scroll it, and once the page was tapped, a keyboard plugged into the phone types in what has its focus.

The page is laid out as on a phone 360 pixels wide, two of the panel's pixels to one of the page's. The system runs it on a thread of its own and downloads what it needs on another, so the phone answers while a page loads and the finger is never kept waiting by a script, and paints it again once a second while it changes. In the virtual machine, under QEMU's emulation of the phone's CPU, Google takes about a minute to load: some forty downloads over https, its scripts interpreted with no compiler.

The app's code is about 130 lines of C#, which make a module of 56 KB. The page never passes through it: the app only gives the system an address.

## What it reaches

An app reaches nothing of the system but the interfaces its manifest names. The Browser's names one:

| Interface | What the Browser does with it |
|---|---|
| `web` | has a `WebView` in its layout. The interface has no function: asking for it lets the app's screen reach the network through a page |

## Sources

| File | What it holds |
|---|---|
| `package.xml` | the manifest |
| `Browser.xml` | the screen, over the whole panel: the bar (a `Button` with the `refresh` icon and a `TextField`), and the page (a `WebView`) |
| `Program.cs` | loads the page again, opens what was typed in the bar, and keeps the bar on the page's address |

`make apps` builds the package under `packages/Browser/`, which the Store installs once it is published.

What the Browser stands on in the kernel:

| Path | What it holds |
|---|---|
| [`src/PegasiOS/Web/WebPage.cs`](../../src/PegasiOS/Web/WebPage.cs) | a page of the web engine: its scripts, its loop, a finger and the keys, its pixels |
| [`src/PegasiOS/Web/PageThread.cs`](../../src/PegasiOS/Web/PageThread.cs) | the thread a page runs and paints on, and what it hands the shell: its pictures, its address, its log |
| [`src/PegasiOS/Web/PhoneDocumentLoader.cs`](../../src/PegasiOS/Web/PhoneDocumentLoader.cs) | what a page downloads with, on a thread of its own: Cosmos's HTTP client, the redirects, and gzip, deflate and Brotli decoded |
| [`src/PegasiOS/Shell/Components/WebView.cs`](../../src/PegasiOS/Shell/Components/WebView.cs) | the page on the screen: it hands the finger and the keys to the page's thread and shows what it paints |
| [`src/PegasiOS/Shell/Layout/Elements/WebViewElement.cs`](../../src/PegasiOS/Shell/Layout/Elements/WebViewElement.cs) | the `WebView` element the app's code finds |
| [`src/PegasiOS/Apps/Interfaces/WebInterface.cs`](../../src/PegasiOS/Apps/Interfaces/WebInterface.cs) | the `web` interface |
