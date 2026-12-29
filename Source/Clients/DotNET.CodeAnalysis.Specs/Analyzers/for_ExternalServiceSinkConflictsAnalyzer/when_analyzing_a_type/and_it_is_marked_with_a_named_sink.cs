// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.CodeAnalysis.Specs.Testing;
using Microsoft.CodeAnalysis;

namespace Cratis.Chronicle.CodeAnalysis.Specs.Analyzers.for_ExternalServiceSinkConflictsAnalyzer.when_analyzing_a_type;

public class and_it_is_marked_with_a_named_sink : given.an_external_service_sink_conflicts_analyzer
{
    const string Usage = """
    [Sink("reporting")]
    {|#0:[ExternalServiceSink("CustomersApi", "Put")]|}
    public record Customer(string Id);
    """;

    Task _result;

    void Because() => _result = AnalyzerVerifier<CodeAnalysis.Analyzers.ExternalServiceSinkConflictsAnalyzer>.VerifyAnalyzer(
        CreateSource(Usage),
        new ExpectedDiagnostic(DiagnosticIds.ExternalServiceSinkConflicts, DiagnosticSeverity.Error, "Customer", "Sink"));

    [Fact] Task should_report_the_diagnostic() => _result;
}
