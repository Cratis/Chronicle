// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Tools.GrainCompatibility.Payloads;
using Cratis.Monads;

namespace Cratis.Chronicle.Tools.GrainCompatibility.for_PayloadInventory.when_reading;

public class and_a_method_returns_a_monad : Specification
{
    public interface IFixtureGrain : IGrainWithStringKey
    {
        Task<Catch<string, int>> Read();
    }

    PayloadTypeContract _contract;

    void Because() => _contract = PayloadInventory.From([typeof(IFixtureGrain)], _ => false).Types[PayloadTypeName.Of(typeof(Catch<string, int>))];

    [Fact] void should_describe_the_result_error_and_exception_as_ordered_cases()
    {
        _contract.Kind.ShouldEqual(PayloadKind.OneOf);
        _contract.Members.Select(_ => _.Type).ShouldEqual(["string", "int", PayloadTypeName.Of(typeof(Exception))]);
    }
}
