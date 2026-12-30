// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using FluentValidation.Results;

namespace Cratis.Chronicle.Secrets.for_SecretCommands;

public class when_validating : Specification
{
    const string Value = "the-value-that-must-never-appear";

    ValidationResult _valid;
    ValidationResult _badName;
    ValidationResult _longName;
    ValidationResult _noValue;
    ValidationResult _tooLarge;
    ValidationResult _system;
    ValidationResult _noStore;
    ValidationResult _globalBadName;
    ValidationResult _removeBadName;
    ValidationResult _removeGlobalValid;

    void Because()
    {
        var set = new SetSecretValidator();
        _valid = set.Validate(new SetSecret("orders", string.Empty, "api-key_1.a@b:c", Value));
        _badName = set.Validate(new SetSecret("orders", string.Empty, "has space", Value));
        _longName = set.Validate(new SetSecret("orders", string.Empty, new string('a', 201), Value));
        _noValue = set.Validate(new SetSecret("orders", string.Empty, "api-key", string.Empty));
        _tooLarge = set.Validate(new SetSecret("orders", string.Empty, "api-key", new string('v', SecretRules.MaxValueLength + 1)));
        _system = set.Validate(new SetSecret("System", string.Empty, "api-key", Value));
        _noStore = set.Validate(new SetSecret(string.Empty, string.Empty, "api-key", Value));
        _globalBadName = new SetGlobalSecretValidator().Validate(new SetGlobalSecret("{key}", Value));
        _removeBadName = new RemoveSecretValidator().Validate(new RemoveSecret("orders", string.Empty, "a/b"));
        _removeGlobalValid = new RemoveGlobalSecretValidator().Validate(new RemoveGlobalSecret("shared"));
    }

    [Fact] void should_accept_a_valid_secret() => _valid.IsValid.ShouldBeTrue();
    [Fact] void should_refuse_a_name_with_a_space() => _badName.IsValid.ShouldBeFalse();
    [Fact] void should_refuse_a_name_that_is_too_long() => _longName.IsValid.ShouldBeFalse();
    [Fact] void should_refuse_an_empty_value() => _noValue.IsValid.ShouldBeFalse();
    [Fact] void should_refuse_a_value_that_is_too_large() => _tooLarge.IsValid.ShouldBeFalse();
    [Fact] void should_not_repeat_a_value_in_a_message() => _tooLarge.ToString().ShouldNotContain("vvvvv");
    [Fact] void should_refuse_the_system_event_store() => _system.IsValid.ShouldBeFalse();
    [Fact] void should_require_an_event_store() => _noStore.IsValid.ShouldBeFalse();
    [Fact] void should_refuse_a_placeholder_as_the_name_of_a_stored_secret() => _globalBadName.IsValid.ShouldBeFalse();
    [Fact] void should_refuse_a_name_with_a_slash_when_removing() => _removeBadName.IsValid.ShouldBeFalse();
    [Fact] void should_accept_removing_a_global_secret() => _removeGlobalValid.IsValid.ShouldBeTrue();
}
