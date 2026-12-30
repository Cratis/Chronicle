// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Secrets;
using Cratis.Chronicle.Contracts.Validation;

namespace Cratis.Chronicle.Specs.Secrets.for_Secrets;

public class when_a_secret_is_refused : given.a_secrets_client
{
    Exception _error;

    async Task Because()
    {
        _service.SetSecret(Arg.Any<SetSecretRequest>()).Returns(Task.FromResult(CommandResult.Invalid(Guid.NewGuid(), [new ValidationResult { Severity = ValidationResultSeverity.Error, Message = "The name of a secret is 1 to 200 letters, digits or - _ . @ :." }])));
        _error = await Catch.Exception(() => _secrets.Set("a b", Value));
    }

    [Fact] void should_fail() => _error.ShouldBeOfExactType<CommandFailed>();
    [Fact] void should_say_why() => _error.Message.ShouldContain("The name of a secret");
    [Fact] void should_not_repeat_the_value() => _error.ToString().ShouldNotContain(Value);
}
