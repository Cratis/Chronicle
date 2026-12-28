// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSinkValidator.when_validating;

public class a_complete_declaration : given.a_read_model
{
    Exception _declaration;
    Exception _against;

    void Because()
    {
        _declaration = Refusal(() => ExternalServiceSinkValidator.EnsureDeclaration(ReadModel));
        _against = Refusal(() => ExternalServiceSinkValidator.EnsureAgainst(ReadModel, CompleteHttp()));
    }

    [Fact] void should_accept_the_declaration() => _declaration.ShouldBeNull();
    [Fact] void should_accept_the_service() => _against.ShouldBeNull();
}
