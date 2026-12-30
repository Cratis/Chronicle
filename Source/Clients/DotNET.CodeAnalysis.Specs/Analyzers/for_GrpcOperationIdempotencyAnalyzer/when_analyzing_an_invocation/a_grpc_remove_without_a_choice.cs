// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.CodeAnalysis.Specs.Testing;
using Microsoft.CodeAnalysis;

namespace Cratis.Chronicle.CodeAnalysis.Specs.Analyzers.for_GrpcOperationIdempotencyAnalyzer.when_analyzing_an_invocation;

public class a_grpc_remove_without_a_choice : given_a_builder
{
    const string Usage = """
    {|#0:builder.GrpcRemove("Delete", "c.C/Delete", "id")|};
    """;

    Task _result;

    void Because() => _result = AnalyzerVerifier<CodeAnalysis.Analyzers.GrpcOperationIdempotencyAnalyzer>.VerifyAnalyzer(
        CreateSource(Usage),
        new ExpectedDiagnostic(DiagnosticIds.GrpcOperationIdempotencyNotStated, DiagnosticSeverity.Info, "\"Delete\""));

    [Fact] Task should_report_the_diagnostic() => _result;
}
