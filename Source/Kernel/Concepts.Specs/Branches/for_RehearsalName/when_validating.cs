// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_RehearsalName;

public class when_validating : Specification
{
    [Theory]
    [InlineData("Staging")]
    [InlineData("s")]
    [InlineData("Partner-Sandbox-2")]
    [InlineData("abcdefghijklmnopqrstuvwxyz012345")]
    void should_accept_a_name_that_starts_with_a_letter_and_holds_letters_digits_and_dashes(string name) => RehearsalName.IsValid(name).ShouldBeTrue();

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("2Staging")]
    [InlineData("-Staging")]
    [InlineData("Staging_1")]
    [InlineData("Sta ging")]
    [InlineData("Staging~1")]
    [InlineData("abcdefghijklmnopqrstuvwxyz0123456")]
    [InlineData("Staging\n")]
    [InlineData("Production\n")]
    void should_refuse_a_name_outside_the_pattern(string? name) => RehearsalName.IsValid(name).ShouldBeFalse();

    [Theory]
    [InlineData("Production")]
    [InlineData("production")]
    [InlineData("Main")]
    [InlineData("MAIN")]
    void should_refuse_a_reserved_name_whatever_its_case(string name) => RehearsalName.IsValid(name).ShouldBeFalse();

    [Fact] void should_throw_when_ensuring_an_invalid_name() => Catch.Exception(() => RehearsalName.EnsureValid("Production")).ShouldBeOfExactType<InvalidRehearsalName>();
    [Fact] void should_lowercase_the_physical_name() => new RehearsalName("Staging").Physical.ShouldEqual("staging");
    [Fact] void should_consider_names_differing_in_case_the_same() => new RehearsalName("Staging").IsSameAs("STAGING").ShouldBeTrue();
}
