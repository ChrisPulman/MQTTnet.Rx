// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MQTTnet.Rx.Engineering;

/// <summary>Collects the public types of a library from its source files.</summary>
internal static class PublicApiReader
{
    /// <summary>Stores how the files are parsed: as .NET 11 code of the packages without System.Reactive.</summary>
    private static readonly CSharpParseOptions ParseOptions = new(
        LanguageVersion.Preview,
        DocumentationMode.None,
        SourceCodeKind.Regular,
        ["NET9_0_OR_GREATER", "NET10_0_OR_GREATER", "NET11_0_OR_GREATER"]);

    /// <summary>Reads the public types of one project.</summary>
    /// <param name="projectDirectory">The project directory.</param>
    /// <returns>The types, sorted by name.</returns>
    /// <exception cref="ScriptException">Thrown when the directory is missing or a file contains a syntax error.</exception>
    internal static async Task<List<PublicApiType>> ReadAsync(string projectDirectory)
    {
        if (!Directory.Exists(projectDirectory))
        {
            throw new ScriptException($"The project directory '{projectDirectory}' does not exist.");
        }

        var types = new SortedDictionary<string, PublicApiType>(StringComparer.Ordinal);
        var files = Directory.GetFiles(projectDirectory, "*.cs", SearchOption.AllDirectories);
        Array.Sort(files, StringComparer.Ordinal);
        foreach (var file in files)
        {
            var relativePath = Path.GetRelativePath(projectDirectory, file);
            if (IsBuildOutput(relativePath))
            {
                continue;
            }

            var tree = CSharpSyntaxTree.ParseText(await File.ReadAllTextAsync(file).ConfigureAwait(false), ParseOptions, relativePath);
            VerifySyntax(tree);
            var root = await tree.GetRootAsync().ConfigureAwait(false);
            AddTypes(((CompilationUnitSyntax)root).Members, string.Empty, false, types);
        }

        return [.. types.Values];
    }

    /// <summary>Tells whether a file was written by the build.</summary>
    /// <param name="relativePath">The path below the project directory.</param>
    /// <returns><see langword="true"/> for files in <c>bin</c> and <c>obj</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsBuildOutput(string relativePath) =>
        relativePath.StartsWith($"bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
        || relativePath.StartsWith($"obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal);

    /// <summary>Rejects a file that the parser does not understand.</summary>
    /// <param name="tree">The parsed file.</param>
    /// <exception cref="ScriptException">Thrown when the file contains a syntax error.</exception>
    private static void VerifySyntax(SyntaxTree tree)
    {
        foreach (var diagnostic in tree.GetDiagnostics())
        {
            if (diagnostic.Severity == DiagnosticSeverity.Error)
            {
                throw new ScriptException(diagnostic.ToString());
            }
        }
    }

    /// <summary>Adds the public types of a namespace or type.</summary>
    /// <param name="members">The declarations.</param>
    /// <param name="parent">The name of the namespace or containing type.</param>
    /// <param name="isInterface">Whether the declarations belong to an interface.</param>
    /// <param name="types">Receives the types.</param>
    private static void AddTypes(
        SyntaxList<MemberDeclarationSyntax> members,
        string parent,
        bool isInterface,
        SortedDictionary<string, PublicApiType> types)
    {
        foreach (var member in members)
        {
            switch (member)
            {
                case BaseNamespaceDeclarationSyntax declaration:
                {
                    AddTypes(declaration.Members, Combine(parent, declaration.Name.ToString()), false, types);
                    break;
                }

                case ExtensionBlockDeclarationSyntax:
                {
                    break;
                }

                case BaseTypeDeclarationSyntax declaration when IsVisible(member, isInterface):
                {
                    AddType(declaration, Combine(parent, declaration.Identifier.Text), types);
                    break;
                }

                case DelegateDeclarationSyntax declaration when IsVisible(member, isInterface):
                {
                    var name = Combine(parent, declaration.Identifier.Text);
                    types.Add(name, new(name, PublicApiFormatter.FormatType(member), []));
                    break;
                }

                default:
                {
                    break;
                }
            }
        }
    }

    /// <summary>Adds one type, or one part of a partial type.</summary>
    /// <param name="declaration">The declaration.</param>
    /// <param name="name">The type name with its namespace.</param>
    /// <param name="types">Receives the type.</param>
    private static void AddType(BaseTypeDeclarationSyntax declaration, string name, SortedDictionary<string, PublicApiType> types)
    {
        var signature = PublicApiFormatter.FormatType(declaration);
        if (!types.TryGetValue(name, out var type))
        {
            type = new(name, signature, []);
        }
        else if (signature.Length > type.Declaration.Length)
        {
            // Only one part of a partial type has to name the base types, so the longest signature is the complete one.
            type = type with { Declaration = signature };
        }

        types[name] = type;
        if (declaration is EnumDeclarationSyntax enumeration)
        {
            foreach (var value in enumeration.Members)
            {
                type.Members.Add(PublicApiFormatter.FormatMember(value));
            }

            return;
        }

        var members = ((TypeDeclarationSyntax)declaration).Members;
        var isInterface = declaration is InterfaceDeclarationSyntax;
        AddMembers(members, isInterface, type.Members);
        AddTypes(members, name, isInterface, types);
    }

    /// <summary>Adds the public and protected members of a type.</summary>
    /// <param name="members">The declarations.</param>
    /// <param name="isInterface">Whether the declarations belong to an interface.</param>
    /// <param name="signatures">Receives the signatures.</param>
    private static void AddMembers(SyntaxList<MemberDeclarationSyntax> members, bool isInterface, List<string> signatures)
    {
        foreach (var member in members)
        {
            if (member is ExtensionBlockDeclarationSyntax block)
            {
                var receiver = PublicApiFormatter.FormatReceiver(block);
                foreach (var extension in block.Members)
                {
                    if (IsVisible(extension, false))
                    {
                        signatures.Add($"{receiver} {{ {PublicApiFormatter.FormatMember(extension)} }}");
                    }
                }
            }
            else if (member is not (BaseTypeDeclarationSyntax or DelegateDeclarationSyntax) && IsVisible(member, isInterface))
            {
                signatures.Add(PublicApiFormatter.FormatMember(member));
            }
        }
    }

    /// <summary>Tells whether code outside the library can use a declaration.</summary>
    /// <param name="member">The declaration.</param>
    /// <param name="isInterface">Whether the declaration belongs to an interface.</param>
    /// <returns><see langword="true"/> for public and protected declarations.</returns>
    private static bool IsVisible(MemberDeclarationSyntax member, bool isInterface)
    {
        var modifiers = member.Modifiers;
        return modifiers.Any(SyntaxKind.PublicKeyword)
            || (modifiers.Any(SyntaxKind.ProtectedKeyword) && !modifiers.Any(SyntaxKind.PrivateKeyword))
            || (isInterface && !modifiers.Any(SyntaxKind.PrivateKeyword) && !modifiers.Any(SyntaxKind.InternalKeyword));
    }

    /// <summary>Appends a name to a namespace or containing type.</summary>
    /// <param name="parent">The parent name, or an empty string.</param>
    /// <param name="name">The name.</param>
    /// <returns>The complete name.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string Combine(string parent, string name) => parent.Length == 0 ? name : $"{parent}.{name}";
}
