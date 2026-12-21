// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Monads;

namespace Cratis.Chronicle.Tools.GrpcCodeGenerator.for_ServiceImplementationGenerator;

public class when_mapping_a_query_returning_a_monad : Specification
{
    Exception? _exception;

    void Because() => _exception = Cratis.Specifications.Catch.Exception(() => ImplementationDataMapping.For(typeof(Result<string, int>), null, new ImplementationContext("Generated")));

    [Fact] void should_reject_the_unsupported_query_shape() => _exception.ShouldBeOfExactType<UnsupportedServiceShape>();
}
