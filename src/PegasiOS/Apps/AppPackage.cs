// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Collections.Generic;
using System.IO;
using Aura.UI.Parser;
using PegasiOS.Wasm;

namespace PegasiOS.Apps;

/// <summary>
/// An app as the kernel carries it: a folder under Resources/ with a manifest (package.xml),
/// the app's code, its layout and the cartridges its layout names. The format is the one of
/// Aura's packages, with a WebAssembly module where Aura has a Lua file, and the list of the
/// system's interfaces the app uses. The manifest's version, author and description are for a
/// package manager, which the phone does not have yet: nothing reads them.
/// </summary>
internal sealed class AppPackage
{
    private const string ManifestFile = "package.xml";
    private const string DefaultMain = "main.wasm";

    /// <summary>The package's folder under Resources/ ("Apps/TaskManager").</summary>
    public string Folder { get; }

    /// <summary>The app's name: letters and digits, the one the log uses.</summary>
    public string Name { get; }

    /// <summary>The name under the app's tile on the home screen. The name by default.</summary>
    public string DisplayName { get; }

    /// <summary>The file of the app's code, a WebAssembly module. "main.wasm" by default.</summary>
    public string Main { get; }

    /// <summary>The file of the app's layout.</summary>
    public string Layout { get; }

    /// <summary>
    /// The interfaces of the system the app uses, beyond the one every app has: the modules
    /// its code may import functions from, and so everything it can do outside its own screen.
    /// </summary>
    public IReadOnlyList<string> Interfaces { get; }

    private AppPackage(string folder, string name, string displayName, string main, string layout, List<string> interfaces)
    {
        Folder = folder;
        Name = name;
        DisplayName = displayName;
        Main = main;
        Layout = layout;
        Interfaces = interfaces;
    }

    /// <summary>Reads the manifest of the package embedded under that folder.</summary>
    /// <exception cref="FileNotFoundException">The folder has no package.xml.</exception>
    /// <exception cref="InvalidDataException">The manifest is wrong: the message names the file and says why.</exception>
    public static AppPackage Load(string folder)
    {
        return Parse(folder, EmbeddedFiles.ReadText($"{folder}/{ManifestFile}"));
    }

    /// <summary>Reads a manifest.</summary>
    /// <exception cref="InvalidDataException">The manifest is wrong: the message names the file and says why.</exception>
    public static AppPackage Parse(string folder, string xml)
    {
        NanoXMLNode? root;
        try
        {
            root = new NanoXMLDocument(xml).RootNode;
        }
        catch (XMLParsingException ex)
        {
            throw Error(folder, ex.Message);
        }

        if (root is null || root.Name != "Package")
        {
            throw Error(folder, "the root element must be <Package>.");
        }

        string name = root.GetAttribute("name")?.Value ?? throw Error(folder, "<Package> has no name.");
        string layout = root.GetAttribute("layout")?.Value ?? throw Error(folder, "<Package> has no layout.");

        List<string> interfaces = [];
        foreach (NanoXMLNode child in root.SubNodes)
        {
            if (child.Name != "Uses")
            {
                throw Error(folder, $"unknown element <{child.Name}>.");
            }

            interfaces.Add(child.GetAttribute("interface")?.Value ?? throw Error(folder, "<Uses> has no interface."));
        }

        return new AppPackage(
            folder,
            name,
            root.GetAttribute("displayName")?.Value ?? name,
            root.GetAttribute("main")?.Value ?? DefaultMain,
            layout,
            interfaces);
    }

    /// <summary>The app's module, validated already when the build did it (EmbeddedFiles.ReadModule).</summary>
    /// <exception cref="FileNotFoundException">The package does not hold the file its manifest names.</exception>
    public WasmModule ReadModule()
    {
        return ReadModule(Main);
    }

    /// <summary>A module of the package by its file's name: the cartridge a Wasm4 of the layout names.</summary>
    /// <exception cref="FileNotFoundException">The package holds no file of that name.</exception>
    public WasmModule ReadModule(string file)
    {
        return EmbeddedFiles.ReadModule($"{Folder}/{file}");
    }

    /// <summary>Whether the manifest asks for that interface of the system.</summary>
    public bool Uses(string name)
    {
        for (int i = 0; i < Interfaces.Count; i++)
        {
            if (Interfaces[i] == name)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The text of the app's layout file.</summary>
    /// <exception cref="FileNotFoundException">The package does not hold the file its manifest names.</exception>
    public string ReadLayout()
    {
        return EmbeddedFiles.ReadText($"{Folder}/{Layout}");
    }

    private static InvalidDataException Error(string folder, string message)
    {
        return new InvalidDataException($"{folder}/{ManifestFile}: {message}");
    }
}
