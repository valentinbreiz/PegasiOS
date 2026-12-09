#!/usr/bin/env bash
# Builds the apps that come as packages: each folder of apps/ with a package.xml becomes
# src/PegasiOS/Resources/Apps/<Name>/, which the kernel embeds: its manifest, its layout and
# its code compiled to WebAssembly. Run it after a change under apps/, and commit what it
# wrote with the change: the kernel's own build does not run it, so it needs none of this.
#
#   scripts/build-apps.sh                      the apps of apps/, into the kernel's resources
#   scripts/build-apps.sh <folder> <output>    the apps of another folder, into another one
#
# An app's code is C#, compiled ahead of time with no .NET runtime in the module: it is
# compiled against apps/sdk and nothing else. In five steps:
#   1. dotnet build: the app and the SDK, an assembly each.
#   2. ILC, .NET's Native AOT compiler, with its LLVM back end: the two assemblies to LLVM
#      bitcode. That back end is experimental (dotnet/runtimelab) and comes from the feed
#      that project publishes to, at the version below; it is fetched the first time.
#   3. wasm-ld -r: the bitcode and apps/sdk/runtime.c compiled as one program, to one object.
#   4. wasm-ld: the module, with the two objects ILC wrote itself.
#   5. src/PegasiOS.WasmValidator: the kernel's engine validates the module. The kernel's
#      build does it again for every module it embeds, and the kernel does not when it loads
#      one: a module that is not valid stops here, not on the phone.
#
# Needs the .NET SDK, clang and wasm-ld, 18 or later (the bitcode is LLVM 18's), on Linux,
# x64 or arm64.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
SDK="$ROOT/apps/sdk"
VALIDATOR="$ROOT/src/PegasiOS.WasmValidator"
APPS="${1:-$ROOT/apps}"
OUTPUT="${2:-$ROOT/src/PegasiOS/Resources/Apps}"

ILC_VERSION=10.0.0-rc.1.26357.1
ILC_FEED=https://pkgs.dev.azure.com/dnceng/public/_packaging/dotnet-experimental/nuget/v3/index.json

# An app's memory, given by the system: one page of 64 KiB that does not grow. From the bottom:
# WebAssembly's stack, where C# keeps its structs and what a stackalloc makes; the app's
# data; the stack C# keeps its references on, which grows up to the end. Past either stack
# the module traps, instead of writing over the data. C# code takes an address in the first
# kilobyte for a null reference: the last of the stack.
MEMORY=65536
STACK=16384
NULL_PAGE=1024

case "$(uname -m)" in
    x86_64) host=linux-x64 ;;
    aarch64) host=linux-arm64 ;;
    *) echo "error: no ILC for $(uname -m)" >&2; exit 1 ;;
esac

# The compiler: a NuGet package, restored into the machine's package folder like any other.
dotnet restore "$SDK/Compiler.proj" -p:IlcHost="$host" -p:IlcVersion="$ILC_VERSION" --source "$ILC_FEED" --verbosity quiet
packages="$(dotnet msbuild "$SDK/Compiler.proj" -getProperty:NuGetPackageRoot)"
ilc="${packages%/}/runtime.$host.microsoft.dotnet.ilcompiler.llvm/$ILC_VERSION/tools/ilc"
if [ ! -x "$ilc" ]; then
    echo "error: no ILC at $ilc" >&2
    exit 1
fi

# ILC writes bitcode with the layout it is told: clang's, so the two link as one program.
layout="$(echo 'int x;' | clang --target=wasm32 -x c - -S -emit-llvm -o - | sed -n 's/^target datalayout = "\(.*\)"$/\1/p')"

for manifest in "$APPS"/*/package.xml; do
    source="$(dirname "$manifest")"
    name="$(basename "$source")"
    target="$OUTPUT/$name"
    work="$source/obj/wasm"

    rm -rf "$target" "$work"
    mkdir -p "$target" "$work/il"

    # 1. The assemblies. PegasiSdk is for an app outside this repository: where the SDK is.
    if ! dotnet build "$source/$name.csproj" -c Release -o "$work/il" -p:PegasiSdk="$SDK/" \
        --nologo --verbosity quiet > "$work/build.log" 2>&1; then
        cat "$work/build.log" >&2
        exit 1
    fi

    # 2. The bitcode, and the names the module exports: one for each [UnmanagedCallersOnly].
    if ! "$ilc" "$work/il/$name.dll" "$work/il/PegasiOS.Sdk.dll" -o:"$work/app.o" --systemmodule:PegasiOS.Sdk \
        --targetos:wasi --targetarch:wasm --nativelib --noscan -O --Os \
        --export-unmanaged-entrypoints --generateunmanagedentrypoints:"$name" --exportsfile:"$work/exports.txt" \
        --codegenopt:Target=wasm32-unknown-unknown --codegenopt:DataLayout="$layout" \
        --codegenopt:LlvmExceptionHandlingModel=emulated --wasm-global-base:$NULL_PAGE > "$work/ilc.log" 2>&1; then
        cat "$work/ilc.log" >&2
        exit 1
    fi

    exports=()
    while read -r function; do
        [ -n "$function" ] && exports+=("--export=$function")
    done < "$work/exports.txt"

    # 3. One program: what crosses from the app to its SDK and to runtime.c is compiled away.
    clang --target=wasm32 -c -flto -Os -std=c11 -nostdlib -ffreestanding -fno-builtin \
        -Wall -Wextra -Werror -o "$work/runtime.bc" "$SDK/runtime.c"
    wasm-ld -r --lto-O2 -o "$work/code.o" "$work"/*.bc

    # 4. The module.
    if ! wasm-ld --no-entry --import-memory=app,memory --initial-memory=$MEMORY --max-memory=$MEMORY \
        -z stack-size=$STACK --stack-first --strip-all "${exports[@]}" \
        -o "$work/main.wasm" "$work"/*.o 2> "$work/link.log"; then
        cat "$work/link.log" >&2
        if grep -q 'undefined symbol: RhpNew' "$work/link.log"; then
            echo "$name: the code makes an object or an array, and an app has no heap to make one in." >&2
            echo "$name: use a struct, a span, or a struct marked [InlineArray]." >&2
        elif grep -q 'undefined symbol: Rh' "$work/link.log"; then
            echo "$name: the code uses what needs the .NET runtime, which an app does not have." >&2
        fi

        exit 1
    fi

    # 5. Valid, for the engine that will run it. The validator says so, or why not, and a
    # module that is not valid does not get into the package.
    dotnet run --project "$VALIDATOR" --configuration Release -- "$work/main.wasm"

    # The linker marks what it writes as a program to run: in a package it is a file like
    # the others.
    install -m 644 "$work/main.wasm" "$target/main.wasm"
    cp "$source"/*.xml "$target/"
    echo "$name: main.wasm $(stat -c %s "$target/main.wasm") bytes, $(ls "$target" | tr '\n' ' ')"
done
