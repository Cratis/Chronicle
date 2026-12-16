// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_KernelContainerEvidence;

/// <summary>
/// Specifies that a memory cap only counts when Docker verifies the requested bytes.
/// </summary>
public class when_verifying_the_memory_limit : Specification
{
    [Theory]
    [InlineData(null, "536870912", false)]
    [InlineData(536870912L, "", false)]
    [InlineData(536870912L, "0", false)]
    [InlineData(536870912L, "268435456", false)]
    [InlineData(536870912L, "536870912\n", true)]
    void should_only_accept_the_requested_limit_when_verified(long? requested, string inspected, bool verified) =>
        KernelContainerEvidence.MemoryLimitMatches(requested, inspected).ShouldEqual(verified);
}
