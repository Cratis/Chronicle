// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_RecoverySummary;

/// <summary>
/// Specifies the aggregate exit code for successful, failed and incomplete cases.
/// </summary>
public class when_combining_case_verdicts : Specification
{
    [Theory]
    [InlineData(RecoveryStatus.Recovered, RecoveryStatus.Recovered, 0)]
    [InlineData(RecoveryStatus.Recovered, RecoveryStatus.Incomplete, 2)]
    [InlineData(RecoveryStatus.Incomplete, RecoveryStatus.Violation, 1)]
    void should_return_the_exit_code_for_the_run(RecoveryStatus reconnect, RecoveryStatus memory, int expected) => new RecoverySummary(new Dictionary<string, RecoveryResult>
    {
        ["reconnect"] = new(reconnect, string.Empty),
        ["memory"] = new(memory, string.Empty)
    }).ExitCode.ShouldEqual(expected);
}
