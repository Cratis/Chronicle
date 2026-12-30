// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Cratis.Chronicle.CodeAnalysis.Analyzers;

/// <summary>
/// Reports a gRPC write operation of an external service that is declared without stating whether repeating it is safe.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class GrpcOperationIdempotencyAnalyzer : DiagnosticAnalyzer
{
    const string BuilderInterface = "Cratis.Chronicle.ExternalServices.IExternalServiceBuilder";
    const string BuilderClass = "Cratis.Chronicle.ExternalServices.ExternalServiceBuilder";
    const string IdempotencyEnum = "Cratis.Chronicle.ExternalServices.ExternalServiceIdempotency";

    static readonly DiagnosticDescriptor Rule = new(
        id: DiagnosticIds.GrpcOperationIdempotencyNotStated,
        title: "State whether a gRPC write operation is idempotent",
        messageFormat: "'{0}' does not state whether the gRPC operation is idempotent; it is treated as not idempotent, so replay cannot go through it. Pass ExternalServiceIdempotency.Idempotent or ExternalServiceIdempotency.NotIdempotent.",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        description: "A gRPC method has no verb to say whether repeating it is safe, so there is no default. Replay is only allowed through write operations that are idempotent.");

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
    }

    static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        var name = invocation.Expression switch
        {
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            _ => null
        };

        if (name is not ("GrpcUpsert" or "GrpcRemove"))
        {
            return;
        }

        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method)
        {
            return;
        }

        var containing = method.ContainingType.ToDisplayString();
        if (!string.Equals(containing, BuilderInterface, StringComparison.Ordinal) && !string.Equals(containing, BuilderClass, StringComparison.Ordinal))
        {
            return;
        }

        if (method.Parameters.Any(_ => string.Equals(_.Type.ToDisplayString(), IdempotencyEnum, StringComparison.Ordinal)))
        {
            return;
        }

        var arguments = invocation.ArgumentList.Arguments;
        var operation = arguments.Count > 0 ? arguments[0].ToString() : name;
        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation(), operation));
    }
}
