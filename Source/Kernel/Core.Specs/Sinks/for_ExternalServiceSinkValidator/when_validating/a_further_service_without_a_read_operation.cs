// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSinkValidator.when_validating;

public class a_further_service_without_a_read_operation : given.a_read_model
{
    Exception _result;

    void Establish() => _configuration = _configuration with { Then = [new("MailboxApi", "Put", "Delete", null)] };

    void Because() => _result = Refusal(() => ExternalServiceSinkValidator.EnsureDeclaration(ReadModel));

    [Fact] void should_refuse_it() => _result.ShouldBeOfExactType<ExternalServiceSinkRefused>();
    [Fact] void should_name_the_service() => _result.Message.ShouldContain("MailboxApi");
}
