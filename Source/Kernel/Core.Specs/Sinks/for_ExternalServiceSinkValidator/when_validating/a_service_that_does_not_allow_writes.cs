// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSinkValidator.when_validating;

public class a_service_that_does_not_allow_writes : given.a_read_model
{
    Exception _result;

    void Because() => _result = Refusal(() => ExternalServiceSinkValidator.EnsureAgainst(ReadModel, CompleteHttp(allowWrites: false)));

    [Fact] void should_refuse_it() => _result.ShouldBeOfExactType<ExternalServiceSinkRefused>();
    [Fact] void should_say_why() => _result.Message.ShouldContain("does not allow writes");
}
