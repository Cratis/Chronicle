// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Cratis.Chronicle.CodeAnalysis.Analyzers;

/// <summary>
/// Reports a read model marked <c>[ExternalServiceSink]</c> together with <c>[Passive]</c> or <c>[Sink]</c>, which each say where the read model is stored.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class ExternalServiceSinkConflictsAnalyzer : DiagnosticAnalyzer
{
    static readonly DiagnosticDescriptor Rule = new(
        id: DiagnosticIds.ExternalServiceSinkConflicts,
        title: "[ExternalServiceSink] cannot be combined with [Passive] or [Sink]",
        messageFormat: "'{0}' is marked [ExternalServiceSink] and [{1}]; a read model is stored in one place. Remove one of them.",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "[ExternalServiceSink] stores the read model in an external HTTP or gRPC service. [Passive] means the read model is never stored, and [Sink] names a Chronicle sink configuration. A read model cannot be stored in more than one place.");

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(AnalyzeType, SymbolKind.NamedType);
    }

    static void AnalyzeType(SymbolAnalysisContext context)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        var attributes = type.GetAttributes();
        if (attributes.Length < 2)
        {
            return;
        }

        var externalService = attributes.FirstOrDefault(_ => Is(_, WellKnownTypes.ExternalServiceSinkAttributeName));
        if (externalService is null)
        {
            return;
        }

        var conflict = attributes.Any(_ => Is(_, WellKnownTypes.PassiveAttributeName))
            ? "Passive"
            : attributes.Any(_ => Is(_, WellKnownTypes.SinkAttributeName)) ? "Sink" : null;
        if (conflict is null)
        {
            return;
        }

        var location = externalService.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation() ?? type.Locations.FirstOrDefault();
        context.ReportDiagnostic(Diagnostic.Create(Rule, location, type.Name, conflict));
    }

    static bool Is(AttributeData attribute, string name) =>
        string.Equals(attribute.AttributeClass?.ToDisplayString(), name, StringComparison.Ordinal);
}
