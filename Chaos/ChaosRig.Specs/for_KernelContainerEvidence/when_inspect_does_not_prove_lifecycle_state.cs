// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_KernelContainerEvidence;

/// <summary>
/// Specifies that missing lifecycle evidence cannot be interpreted as a healthy container.
/// </summary>
public class when_inspect_does_not_prove_lifecycle_state : Specification
{
    [Theory]
    [InlineData("0 2026-01-23T12:34:56Z 0 false")]
    [InlineData("0 2026-01-23T12:34:56Z 0 false unknown")]
    [InlineData("0 0001-01-01T00:00:00Z 0 false true")]
    [InlineData("unknown 2026-01-23T12:34:56Z 0 false true")]
    void should_report_no_evidence(string inspected) => KernelContainerEvidence.Parse(inspected).ShouldBeNull();
}
