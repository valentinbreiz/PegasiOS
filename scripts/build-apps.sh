#!/usr/bin/env bash
# Builds the apps that come as packages: each folder of apps/ with a package.xml becomes
# src/PegasiOS/Resources/Apps/<Name>/, which the kernel embeds: its manifest, its layout and
# its code compiled to WebAssembly. Run it after a change under apps/, and commit what it
# wrote with the change: the kernel's own build does not run it, so it needs no C compiler.
#
#   scripts/build-apps.sh
#
# Needs clang and wasm-ld; written with LLVM 18 (the link uses --import-memory=<module>,<name>).
# An app's code is every .c file of its folder, with apps/sdk/pegasi.h and no C library. The
# link: the system gives the memory, one page of 64 KiB that does not grow, and the stack sits
# under the app's data, so a stack that overflows traps instead of writing over it.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
SDK="$ROOT/apps/sdk"
MEMORY=65536
STACK=16384

for manifest in "$ROOT"/apps/*/package.xml; do
    source="$(dirname "$manifest")"
    name="$(basename "$source")"
    target="$ROOT/src/PegasiOS/Resources/Apps/$name"

    rm -rf "$target"
    mkdir -p "$target"

    clang --target=wasm32 -Os -std=c99 -nostdlib -ffreestanding -fno-builtin \
        -Wall -Wextra -Werror -I "$SDK" \
        -Wl,--no-entry,--initial-memory=$MEMORY,--max-memory=$MEMORY \
        -Wl,-zstack-size=$STACK,--stack-first,--strip-all \
        -Xlinker --import-memory=app,memory \
        -o "$target/main.wasm" "$source"/*.c "$SDK/pegasi.c"

    # The linker marks what it writes as a program to run: here it is a file like the others.
    chmod 644 "$target/main.wasm"
    cp "$source"/*.xml "$target/"
    echo "$name: main.wasm $(stat -c %s "$target/main.wasm") bytes, $(ls "$target" | tr '\n' ' ')"
done
