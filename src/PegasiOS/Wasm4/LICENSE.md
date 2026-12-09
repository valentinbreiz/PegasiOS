# WASM-4

`Wasm4Framebuffer.cs` and `Wasm4Font.cs` are a C# port of the drawing code and of the font of
[WASM-4](https://github.com/aduros/wasm4)'s native runtime (`runtimes/native/src/framebuffer.c`),
which is under the ISC license:

```
Copyright (c) Bruno Garcia

Permission to use, copy, modify, and/or distribute this software for any
purpose with or without fee is hereby granted, provided that the above
copyright notice and this permission notice appear in all copies.

THE SOFTWARE IS PROVIDED "AS IS" AND THE AUTHOR DISCLAIMS ALL WARRANTIES WITH
REGARD TO THIS SOFTWARE INCLUDING ALL IMPLIED WARRANTIES OF MERCHANTABILITY AND
FITNESS. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR ANY SPECIAL, DIRECT,
INDIRECT, OR CONSEQUENTIAL DAMAGES OR ANY DAMAGES WHATSOEVER RESULTING FROM
LOSS OF USE, DATA OR PROFITS, WHETHER IN AN ACTION OF CONTRACT, NEGLIGENCE OR
OTHER TORTIOUS ACTION, ARISING OUT OF OR IN CONNECTION WITH THE USE OR
PERFORMANCE OF THIS SOFTWARE.
```

The cartridge the kernel embeds, `Resources/Carts/cosmic-inw4ders.wasm`, comes from the same
repository. It is Cosmic Inw4ders, a game by Pierro ([pierroelmito](https://github.com/pierroelmito)),
copied unchanged from `site/static/carts/cosmic-inw4ders.wasm`, the file
[wasm4.org](https://wasm4.org/play/cosmic-inw4ders) plays. Its author added it to that repository
himself ([aduros/wasm4#845](https://github.com/aduros/wasm4/pull/845), commit
`c5f96c9458b8587133a2f586f63accb58cdf4378`), whose license is the one above. The game's own
repository, [pierroelmito/cosmic_inw4ders](https://github.com/pierroelmito/cosmic_inw4ders), states
no license.
