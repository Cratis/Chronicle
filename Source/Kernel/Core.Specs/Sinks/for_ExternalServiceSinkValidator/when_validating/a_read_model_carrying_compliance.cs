// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSinkValidator.when_validating;

public class a_read_model_carrying_compliance : given.a_read_model
{
    Exception _result;

    void Establish() => _schema = "{\"type\":\"object\",\"properties\":{\"Ssn\":{\"type\":\"string\",\"compliance\":[{\"type\":\"pii\"}]}}}";

    void Because() => _result = Refusal(() => ExternalServiceSinkValidator.EnsureDeclaration(ReadModel));

    [Fact] void should_refuse_it() => _result.ShouldBeOfExactType<ExternalServiceSinkRefused>();
    [Fact] void should_say_why() => _result.Message.ShouldContain("compliance");
}
