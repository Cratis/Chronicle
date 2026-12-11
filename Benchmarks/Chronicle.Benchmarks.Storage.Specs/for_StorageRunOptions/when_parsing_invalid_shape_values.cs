// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Storage.for_StorageRunOptions;

public class when_parsing_invalid_shape_values : Specification
{
    [Theory]
    [InlineData("--namespaces")]
    [InlineData("--events")]
    void should_reject_a_cap_without_a_shape(string flag) => Reject([flag, "1"]);

    [Theory]
    [InlineData("--namespaces", "0")]
    [InlineData("--events", "-1")]
    void should_reject_a_cap_below_one(string flag, string value) => Reject(["--shape", "tenth", flag, value]);

    [Fact] void should_reject_an_event_cap_above_the_profile_limit() => Reject(["--shape", "tenth", "--events", "10001"]);
    [Fact] void should_reject_a_namespace_cap_above_the_profile_limit() => Reject(["--shape", "tenth", "--namespaces", "15"]);
    [Fact] void should_reject_an_unknown_shape() => Reject(["--shape", "unknown"]);

    static void Reject(string[] arguments) => Catch.Exception(() => StorageRunOptions.Parse(arguments)).ShouldBeOfExactType<ArgumentException>();
}
