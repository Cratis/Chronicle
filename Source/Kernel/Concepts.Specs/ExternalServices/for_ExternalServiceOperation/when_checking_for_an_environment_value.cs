// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.ExternalServices.for_ExternalServiceOperation;

public class when_checking_for_an_environment_value : Specification
{
    bool _environment;
    bool _paddedEnvironment;
    bool _placeholder;
    bool _fixed;
    bool _mixed;

    void Because()
    {
        _environment = ExternalServiceOperation.IsEnvironmentValue("{env:MEMBER_PASSWORD}");
        _paddedEnvironment = ExternalServiceOperation.IsEnvironmentValue("  {env:MEMBER_PASSWORD} ");
        _placeholder = ExternalServiceOperation.IsEnvironmentValue("{member}");
        _fixed = ExternalServiceOperation.IsEnvironmentValue("chronicle");
        _mixed = ExternalServiceOperation.IsEnvironmentValue("prefix-{env:NAME}");
    }

    [Fact] void should_recognize_an_environment_value() => _environment.ShouldBeTrue();
    [Fact] void should_recognize_it_with_surrounding_whitespace() => _paddedEnvironment.ShouldBeTrue();
    [Fact] void should_not_mistake_a_placeholder_for_it() => _placeholder.ShouldBeFalse();
    [Fact] void should_not_mistake_a_fixed_value_for_it() => _fixed.ShouldBeFalse();
    [Fact] void should_not_treat_a_value_that_merely_contains_it_as_one() => _mixed.ShouldBeFalse();
}
