// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Aura.UI.Parser;
using PegasiOS.Wasm;

namespace PegasiOS.Apps;

/// <summary>
/// An app as the phone has it: a manifest (package.xml), the app's code, its layout and the
/// cartridges its layout names. The format is the one of Aura's packages, with a WebAssembly
/// module where Aura has a Lua file, and the list of the system's interfaces the app uses.
/// <para>
/// A package is a folder of the kernel's image, for the apps the phone comes with, or a file
/// of the phone's storage, for the ones that were installed: it reads its files through an
/// <see cref="IPackageFiles"/>, and is the same to the rest of the system either way.
/// </para>
/// </summary>
internal sealed class AppPackage
{
    /// <summary>The longest name a package has, in characters.</summary>
    public const int MaxNameLength = 64;

    private const string ManifestFile = "package.xml";
    private const string DefaultMain = "main.wasm";

    private readonly IPackageFiles _files;

    /// <summary>
    /// Where the package is, for a message: its folder under Resources/ ("Apps/About"), or
    /// the path of its file on the phone's volume ("/Apps/TaskManager.pkg").
    /// </summary>
    public string Origin { get; }

    /// <summary>The app's name: letters and digits, the one the log uses and a repository lists it under.</summary>
    public string Name { get; }

    /// <summary>The name under the app's tile on the home screen. The name by default.</summary>
    public string DisplayName { get; }

    /// <summary>The package's version, as its author writes it. Empty when the manifest gives none.</summary>
    public string Version { get; }

    /// <summary>Who wrote the app. Empty when the manifest does not say.</summary>
    public string Author { get; }

    /// <summary>What the app is, in a sentence. Empty when the manifest does not say.</summary>
    public string Description { get; }

    /// <summary>The file of the app's code, a WebAssembly module. "main.wasm" by default.</summary>
    public string Main { get; }

    /// <summary>The file of the app's layout.</summary>
    public string Layout { get; }

    /// <summary>
    /// The interfaces of the system the app uses, beyond the one every app has: the modules
    /// its code may import functions from, and so everything it can do outside its own screen.
    /// </summary>
    public IReadOnlyList<string> Interfaces { get; }

    /// <summary>
    /// Whether the app's code is read without a wait: false for a module the kernel has yet
    /// to validate, which takes seconds.
    /// </summary>
    public bool IsValidated => _files.IsValidated(Main);

    private AppPackage(string origin, IPackageFiles files, NanoXMLNode root, List<string> interfaces)
    {
        _files = files;
        Origin = origin;
        Name = root.GetAttribute("name")?.Value ?? throw Error(origin, "<Package> has no name.");
        Layout = root.GetAttribute("layout")?.Value ?? throw Error(origin, "<Package> has no layout.");
        DisplayName = root.GetAttribute("displayName")?.Value ?? Name;
        Version = root.GetAttribute("version")?.Value ?? string.Empty;
        Author = root.GetAttribute("author")?.Value ?? string.Empty;
        Description = root.GetAttribute("description")?.Value ?? string.Empty;
        Main = root.GetAttribute("main")?.Value ?? DefaultMain;
        Interfaces = interfaces;
    }

    /// <summary>
    /// Whether a text is the name of a package: ASCII letters and digits, one at least and
    /// <see cref="MaxNameLength"/> at most. A name is also the name of the package's file, in
    /// a repository and on the phone's storage: it holds nothing a path is made with.
    /// </summary>
    public static bool IsName(string name)
    {
        if (name.Length == 0 || name.Length > MaxNameLength)
        {
            return false;
        }

        for (int i = 0; i < name.Length; i++)
        {
            if (!char.IsAsciiLetterOrDigit(name[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Reads the manifest of a package.</summary>
    /// <param name="origin">Where the package is, for a message.</param>
    /// <param name="files">The package's files.</param>
    /// <exception cref="FileNotFoundException">The package has no package.xml.</exception>
    /// <exception cref="InvalidDataException">The manifest is wrong: the message names the package and says why.</exception>
    public static AppPackage Load(string origin, IPackageFiles files)
    {
        return Parse(origin, files, Decode(files.ReadBytes(ManifestFile)));
    }

    /// <summary>Reads a manifest.</summary>
    /// <exception cref="InvalidDataException">The manifest is wrong: the message names the package and says why.</exception>
    public static AppPackage Parse(string origin, IPackageFiles files, string xml)
    {
        NanoXMLNode? root;
        try
        {
            root = new NanoXMLDocument(xml).RootNode;
        }
        catch (XMLParsingException ex)
        {
            throw Error(origin, ex.Message);
        }

        if (root is null || root.Name != "Package")
        {
            throw Error(origin, "the root element must be <Package>.");
        }

        List<string> interfaces = [];
        foreach (NanoXMLNode child in root.SubNodes)
        {
            if (child.Name != "Uses")
            {
                throw Error(origin, $"unknown element <{child.Name}>.");
            }

            interfaces.Add(child.GetAttribute("interface")?.Value ?? throw Error(origin, "<Uses> has no interface."));
        }

        AppPackage package = new(origin, files, root, interfaces);
        if (!IsName(package.Name))
        {
            throw Error(origin, $"name=\"{package.Name}\": a package's name is letters and digits, {MaxNameLength} at most.");
        }

        return package;
    }

    /// <summary>The app's module, validated already when the build did it, or the kernel since it started.</summary>
    /// <exception cref="FileNotFoundException">The package does not hold the file its manifest names.</exception>
    /// <exception cref="WasmException">The module is not valid.</exception>
    public WasmModule ReadModule()
    {
        return ReadModule(Main);
    }

    /// <summary>A module of the package by its file's name: the cartridge a Wasm4 of the layout names.</summary>
    /// <exception cref="FileNotFoundException">The package holds no file of that name.</exception>
    /// <exception cref="WasmException">The module is not valid.</exception>
    public WasmModule ReadModule(string file)
    {
        return _files.ReadModule(file);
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
        return Decode(_files.ReadBytes(Layout));
    }

    /// <summary>The text of a file stored as UTF-8, without the byte order mark an editor may have put at its start.</summary>
    private static string Decode(ReadOnlySpan<byte> text)
    {
        ReadOnlySpan<byte> mark = Encoding.UTF8.Preamble;
        return Encoding.UTF8.GetString(text.StartsWith(mark) ? text[mark.Length..] : text);
    }

    private static InvalidDataException Error(string origin, string message)
    {
        return new InvalidDataException($"{origin}/{ManifestFile}: {message}");
    }
}
