// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MQTTnet.Rx.Engineering;

/// <summary>Writes declarations as compact signatures without implementation.</summary>
internal static class PublicApiFormatter
{
    /// <summary>Stores the attributes that change how a caller can use a member.</summary>
    private static readonly HashSet<string> CallerAttributes =
    [
        with(StringComparer.Ordinal),
        "Obsolete",
        "RequiresDynamicCode",
        "RequiresUnreferencedCode",
        "SupportedOSPlatform",
        "UnsupportedOSPlatform",
    ];

    /// <summary>Writes the signature of a type.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>The signature.</returns>
    /// <exception cref="ScriptException">Thrown when the declaration is not a type.</exception>
    internal static string FormatType(MemberDeclarationSyntax type) => type switch
    {
        EnumDeclarationSyntax declaration => Join(FormatPrefix(type), "enum", declaration.Identifier.Text, FormatText(declaration.BaseList)),
        DelegateDeclarationSyntax declaration => JoinStatement(
            FormatPrefix(type),
            "delegate",
            FormatText(declaration.ReturnType),
            $"{declaration.Identifier.Text}{FormatText(declaration.TypeParameterList)}{FormatText(declaration.ParameterList)}",
            FormatText(declaration.ConstraintClauses)),
        TypeDeclarationSyntax declaration => Join(
            FormatPrefix(type),
            FormatKeyword(declaration),
            $"{declaration.Identifier.Text}{FormatText(declaration.TypeParameterList)}{FormatText(declaration.ParameterList)}",
            FormatText(declaration.BaseList),
            FormatText(declaration.ConstraintClauses)),
        _ => throw new ScriptException($"'{type.Kind()}' is not a supported type declaration."),
    };

    /// <summary>Writes the signature of a member.</summary>
    /// <param name="member">The member declaration.</param>
    /// <returns>The signature.</returns>
    /// <exception cref="ScriptException">Thrown when the declaration is not a member.</exception>
    internal static string FormatMember(MemberDeclarationSyntax member) => member switch
    {
        EnumMemberDeclarationSyntax declaration => Join(FormatPrefix(member), declaration.Identifier.Text, FormatText(declaration.EqualsValue)),
        MethodDeclarationSyntax declaration => JoinStatement(
            FormatPrefix(member),
            FormatText(declaration.ReturnType),
            $"{declaration.Identifier.Text}{FormatText(declaration.TypeParameterList)}{FormatText(declaration.ParameterList)}",
            FormatText(declaration.ConstraintClauses)),
        ConstructorDeclarationSyntax declaration => JoinStatement(FormatPrefix(member), $"{declaration.Identifier.Text}{FormatText(declaration.ParameterList)}"),
        OperatorDeclarationSyntax declaration => JoinStatement(
            FormatPrefix(member),
            FormatText(declaration.ReturnType),
            $"operator {declaration.OperatorToken.Text}{FormatText(declaration.ParameterList)}"),
        ConversionOperatorDeclarationSyntax declaration => JoinStatement(
            FormatPrefix(member),
            declaration.ImplicitOrExplicitKeyword.Text,
            $"operator {FormatText(declaration.Type)}{FormatText(declaration.ParameterList)}"),
        PropertyDeclarationSyntax declaration => Join(
            FormatPrefix(member),
            FormatText(declaration.Type),
            declaration.Identifier.Text,
            FormatAccessors(declaration),
            FormatDefault(declaration.Initializer)),
        IndexerDeclarationSyntax declaration => Join(
            FormatPrefix(member),
            FormatText(declaration.Type),
            $"this{FormatText(declaration.ParameterList)}",
            FormatAccessors(declaration)),
        EventDeclarationSyntax declaration => JoinStatement(FormatPrefix(member), "event", FormatText(declaration.Type), declaration.Identifier.Text),
        EventFieldDeclarationSyntax declaration => JoinStatement(FormatPrefix(member), "event", FormatText(declaration.Declaration)),
        FieldDeclarationSyntax declaration => JoinStatement(FormatPrefix(member), FormatField(declaration)),
        _ => throw new ScriptException($"'{member.Kind()}' is not a supported member declaration."),
    };

    /// <summary>Writes the receiver of an extension block.</summary>
    /// <param name="block">The extension block.</param>
    /// <returns>The receiver with its type parameters and constraints.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static string FormatReceiver(ExtensionBlockDeclarationSyntax block) => Join(
        $"extension{FormatText(block.TypeParameterList)}{FormatText(block.ParameterList)}",
        FormatText(block.ConstraintClauses));

    /// <summary>Writes the attributes and modifiers that a caller has to know.</summary>
    /// <param name="member">The declaration.</param>
    /// <returns>The attributes and modifiers.</returns>
    private static string FormatPrefix(MemberDeclarationSyntax member)
    {
        var builder = new StringBuilder();
        foreach (var list in member.AttributeLists)
        {
            foreach (var attribute in list.Attributes)
            {
                var name = attribute.Name.ToString();
                if (CallerAttributes.Contains(name))
                {
                    _ = builder.Append('[').Append(name).Append("] ");
                }
            }
        }

        foreach (var modifier in member.Modifiers)
        {
            if (!modifier.IsKind(SyntaxKind.PartialKeyword) && !modifier.IsKind(SyntaxKind.AsyncKeyword))
            {
                _ = builder.Append(modifier.Text).Append(' ');
            }
        }

        return builder.ToString().TrimEnd();
    }

    /// <summary>Writes the keyword of a type.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>The keyword, for example <c>record struct</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string FormatKeyword(TypeDeclarationSyntax type) =>
        type is RecordDeclarationSyntax record ? Join(record.Keyword.Text, record.ClassOrStructKeyword.Text) : type.Keyword.Text;

    /// <summary>Writes a field and the value of a constant.</summary>
    /// <param name="field">The field declaration.</param>
    /// <returns>The type, the names and constant values.</returns>
    private static string FormatField(FieldDeclarationSyntax field)
    {
        if (field.Modifiers.Any(SyntaxKind.ConstKeyword))
        {
            return FormatText(field.Declaration);
        }

        var names = new List<string>();
        foreach (var variable in field.Declaration.Variables)
        {
            names.Add(variable.Identifier.Text);
        }

        return $"{FormatText(field.Declaration.Type)} {string.Join(", ", names)}";
    }

    /// <summary>Writes the accessors that a caller can use.</summary>
    /// <param name="property">The property or indexer.</param>
    /// <returns>The accessor list.</returns>
    private static string FormatAccessors(BasePropertyDeclarationSyntax property)
    {
        if (property.AccessorList is null)
        {
            return "{ get; }";
        }

        var builder = new StringBuilder("{ ");
        foreach (var accessor in property.AccessorList.Accessors)
        {
            if (!accessor.Modifiers.Any(SyntaxKind.PrivateKeyword) && !accessor.Modifiers.Any(SyntaxKind.InternalKeyword))
            {
                _ = builder.Append(Join(FormatText(accessor.Modifiers), accessor.Keyword.Text)).Append("; ");
            }
        }

        return builder.Append('}').ToString();
    }

    /// <summary>Writes a default value that needs no knowledge of the implementation.</summary>
    /// <param name="initializer">The initializer.</param>
    /// <returns>The default value, or an empty string.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string FormatDefault(EqualsValueClauseSyntax? initializer) =>
        initializer?.Value is LiteralExpressionSyntax or MemberAccessExpressionSyntax ? $"{FormatText(initializer)};" : string.Empty;

    /// <summary>Writes a list of syntax nodes.</summary>
    /// <typeparam name="T">The node type.</typeparam>
    /// <param name="nodes">The nodes.</param>
    /// <returns>The text of all nodes, separated by spaces.</returns>
    private static string FormatText<T>(SyntaxList<T> nodes)
        where T : SyntaxNode
    {
        var parts = new string[nodes.Count];
        for (var index = 0; index < parts.Length; index++)
        {
            parts[index] = FormatText(nodes[index]);
        }

        return Join(parts);
    }

    /// <summary>Writes a list of tokens.</summary>
    /// <param name="tokens">The tokens.</param>
    /// <returns>The text of all tokens, separated by spaces.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string FormatText(in SyntaxTokenList tokens) => tokens.ToString().Trim();

    /// <summary>Writes a syntax node on one line and without comments.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The text, or an empty string for a missing node.</returns>
    private static string FormatText(SyntaxNode? node)
    {
        if (node is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        foreach (var token in node.NormalizeWhitespace(string.Empty, " ").DescendantTokens())
        {
            _ = builder.Append(token.Text);
            if (token.HasTrailingTrivia)
            {
                _ = builder.Append(' ');
            }
        }

        return builder.ToString().Trim();
    }

    /// <summary>Joins the parts of a signature that ends with a semicolon.</summary>
    /// <param name="parts">The parts.</param>
    /// <returns>The signature.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string JoinStatement(params string[] parts) => $"{Join(parts)};";

    /// <summary>Joins the parts of a signature that are not empty.</summary>
    /// <param name="parts">The parts.</param>
    /// <returns>The signature.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string Join(params string[] parts) => string.Join(' ', Array.FindAll(parts, static part => part.Length > 0));
}
