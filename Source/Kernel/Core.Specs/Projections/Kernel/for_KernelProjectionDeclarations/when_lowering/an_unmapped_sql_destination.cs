// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Sinks;
using Catch = Cratis.Specifications.Catch;

namespace Cratis.Chronicle.Projections.Kernel.for_KernelProjectionDeclarations.when_lowering;

public class an_unmapped_sql_destination : Specification
{
    Exception _error;

    void Because() => _error = Catch.Exception(() => KernelProjectionDeclarations.Lower(typeof(given.an_ignored_count), WellKnownSinkTypes.SQL));

    [Fact] void should_refuse_the_definition() => _error.ShouldBeOfExactType<InvalidOperationException>();
    [Fact] void should_name_the_problem_property() => _error.Message.ShouldContain("Count");
}
