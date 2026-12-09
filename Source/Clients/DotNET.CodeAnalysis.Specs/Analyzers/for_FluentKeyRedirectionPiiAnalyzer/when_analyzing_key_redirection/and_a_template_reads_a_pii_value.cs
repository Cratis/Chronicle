// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.CodeAnalysis.Specs.Testing;
using Microsoft.CodeAnalysis;

namespace Cratis.Chronicle.CodeAnalysis.Specs.Analyzers.for_FluentKeyRedirectionPiiAnalyzer.when_analyzing_key_redirection;

public class and_a_template_reads_a_pii_value : given.a_fluent_key_redirection_pii_analyzer
{
    const string Usage = """
    public record PersonalCreditAdded(string RequestId, [PII] decimal Amount);
    public record RequestSummary([Key] string Id, string Total);

    public class RequestSummaryProjection : IProjectionFor<RequestSummary>
    {
        const string Template = "Amount: ${Amount}";

        public void Define(IProjectionBuilderFor<RequestSummary> builder) => builder
            .From<PersonalCreditAdded>(_ => _
                .{|#0:UsingKey|}(e => e.RequestId)
                .SetOnce(m => m.Total).ToTemplate(Template));
    }
    """;

    Task _result;

    void Because() => _result = AnalyzerVerifier<CodeAnalysis.Analyzers.FluentKeyRedirectionPiiAnalyzer>.VerifyAnalyzer(
        CreateSource(Usage),
        new ExpectedDiagnostic(DiagnosticIds.KeyRedirectionPii, DiagnosticSeverity.Warning, "Total", "PersonalCreditAdded", "Amount", "RequestId", "Id"));

    [Fact] Task should_report_the_interpolated_pii_value() => _result;
}
