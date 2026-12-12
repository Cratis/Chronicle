// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchSuffix;

public class when_deriving : Specification
{
    [Fact] void should_use_the_lowercased_name_for_a_rehearsal() => BranchSuffix.For(new RehearsalName("Staging")).Value.ShouldEqual("staging");
    [Fact] void should_refuse_an_invalid_rehearsal_name() => Catch.Exception(() => BranchSuffix.For(new RehearsalName("Main"))).ShouldBeOfExactType<InvalidRehearsalName>();
    [Fact] void should_use_ten_characters_for_a_branch() => BranchSuffix.For(new BranchId("order-simulation-42")).Value.Length.ShouldEqual(BranchSuffix.BranchLength);
    [Fact] void should_only_use_lowercase_base32_for_a_branch() => BranchSuffix.For(new BranchId("Ünïcode / with spaces.and.dots")).Value.All(c => c is (>= 'a' and <= 'z') or (>= '2' and <= '7')).ShouldBeTrue();
    [Fact] void should_derive_the_same_suffix_for_the_same_identifier() => BranchSuffix.For(new BranchId("a")).ShouldEqual(BranchSuffix.For(new BranchId("a")));
    [Fact] void should_derive_different_suffixes_for_different_identifiers() => BranchSuffix.For(new BranchId("a")).ShouldNotEqual(BranchSuffix.For(new BranchId("b")));

    /// <summary>
    /// SHA-256 of "a" starts with ca978112ca1bbdca; its first 50 bits in lowercase base32 are "zklycewkdo".
    /// </summary>
    [Fact] void should_derive_the_documented_suffix() => BranchSuffix.For(new BranchId("a")).Value.ShouldEqual("zklycewkdo");
    [Fact] void should_refuse_an_empty_branch_identifier() => Catch.Exception(() => BranchSuffix.For(new BranchId(" "))).ShouldBeOfExactType<InvalidBranchIdentity>();
    [Fact] void should_have_no_suffix_for_main() => BranchSuffix.ForOptional(null).IsNone.ShouldBeTrue();
}
