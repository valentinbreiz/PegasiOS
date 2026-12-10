#!/usr/bin/env bash
# Builds the apps that come as packages: each folder of apps/ with a package.xml becomes
# src/PegasiOS/Resources/Apps/<Name>/, which the kernel embeds: its manifest, its layout and
# its code compiled to WebAssembly. Run it after a change under apps/, and commit what it
# wrote with the change: the kernel's own build does not run it, so it needs none of this.
#
#   scripts/build-apps.sh                      the apps of apps/, into the kernel's resources
#   scripts/build-apps.sh <folder> <output>    the apps of another folder, into another one
#
# An app's code is C# with .NET's own types, compiled by NetWasm (github.com/zion-sati/netwasm)
# into one module that carries what it uses of them: a core library, a runtime and a garbage
# collector. In two steps:
#   1. dotnet publish: NetWasm writes the C# of the system's interfaces from
#      apps/sdk/wit/pegasi.wit, compiles the app with apps/sdk and links the module.
#   2. src/PegasiOS.WasmValidator: the kernel's engine validates the module. The kernel's
#      build does it again for every module it embeds, and the kernel does not when it loads
#      one: a module that is not valid stops here, not on the phone.
#
# Needs the .NET SDK 10.0.303 or later, which NetWasm asks for (the kernel builds with the
# one global.json names). NetWasm and its tools are NuGet packages, at the version global.json
# pins: 1.2 GB the first time. Its compiler is not open source: read its license
# (LICENSE.txt in the NetWasm.Sdk package) before building an app with it.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
SDK="$ROOT/apps/sdk"
VALIDATOR="$ROOT/src/PegasiOS.WasmValidator"
APPS="${1:-$ROOT/apps}"
OUTPUT="${2:-$ROOT/src/PegasiOS/Resources/Apps}"

NETWASM="$(sed -n 's/.*"NetWasm\.Sdk"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' "$ROOT/global.json")"
notices=""

for manifest in "$APPS"/*/package.xml; do
    source="$(dirname "$manifest")"
    name="$(basename "$source")"
    target="$OUTPUT/$name"
    work="$source/obj/wasm"

    rm -rf "$work"
    mkdir -p "$work"

    # 1. The module. PegasiSdk is for an app outside this repository: where the SDK is.
    if ! dotnet publish "$source/$name.csproj" -c Release -o "$work" -p:PegasiSdk="$SDK/" \
        --nologo --verbosity quiet > "$work/build.log" 2>&1; then
        cat "$work/build.log" >&2
        exit 1
    fi

    # 2. Valid, for the engine that will run it. The validator says so, or why not, and a
    # module that is not valid does not get into the package.
    dotnet run --project "$VALIDATOR" --configuration Release -- "$work/$name.wasm"

    # The package is replaced once its module is built and valid: a build that fails leaves
    # the one that was there.
    rm -rf "$target"
    mkdir -p "$target"
    install -m 644 "$work/$name.wasm" "$target/main.wasm"
    cp "$source"/*.xml "$target/"
    echo "$name: main.wasm $(stat -c %s "$target/main.wasm") bytes, $(ls "$target" | tr '\n' ' ')"

    if [ -z "$notices" ]; then
        packages="$(dotnet msbuild "$source/$name.csproj" -p:PegasiSdk="$SDK/" -getProperty:NuGetPackageRoot)"
        notices="${packages%/}/netwasm.runtime.pack/$NETWASM/LICENSE.txt"
    fi
done

# What every module carries of NetWasm's runtime, and of the libraries that runtime is built
# on, comes with notices: they go where the modules go, into the kernel's image.
if [ -n "$notices" ]; then
    install -m 644 "$notices" "$OUTPUT/NOTICES.txt"
    echo "NOTICES.txt: the notices of NetWasm's runtime $NETWASM, $(wc -l < "$OUTPUT/NOTICES.txt") lines"
fi
