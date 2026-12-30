// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.CodeAnalysis.Specs.Testing;

namespace Cratis.Chronicle.CodeAnalysis.Specs.Analyzers.for_GrpcOperationIdempotencyAnalyzer.when_analyzing_an_invocation;

public class a_grpc_upsert_with_a_choice : given_a_builder
{
    const string Usage = """
    builder.GrpcUpsert("Put", "c.C/Put", "id", ExternalServiceIdempotency.Idempotent);
    builder.GrpcRemove("Delete", "c.C/Delete", "id", ExternalServiceIdempotency.NotIdempotent);
    """;

    Task _result;

    void Because() => _result = AnalyzerVerifier<CodeAnalysis.Analyzers.GrpcOperationIdempotencyAnalyzer>.VerifyAnalyzer(
        CreateSource(Usage));

    [Fact] Task should_not_report() => _result;
}
