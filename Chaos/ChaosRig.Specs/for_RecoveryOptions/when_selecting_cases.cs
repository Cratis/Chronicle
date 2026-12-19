// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_RecoveryOptions;

/// <summary>
/// Specifies explicit case selection and bounded resource options.
/// </summary>
public class when_selecting_cases : Specification
{
    [Theory]
    [InlineData("reconnect", "reconnect")]
    [InlineData("memory", "memory")]
    [InlineData("rolling", "rolling")]
    [InlineData("all", "reconnect,memory,rolling")]
    void should_select_cases_with_resource_defaults(string selection, string expected)
    {
        var options = RecoveryOptions.Parse(["--case", selection]);
        Assert.Equal(expected.Split(','), options.Cases);
        options.CaseDeadline.ShouldEqual(TimeSpan.FromMinutes(15));
        options.MemoryLimitBytes.ShouldEqual(1536L * 1024 * 1024);
    }

    [Fact]
    void should_accept_explicit_bounds_and_output()
    {
        var options = RecoveryOptions.Parse(["--case", "all", "--case-deadline", "5", "--memory-limit-mb", "1024", "--output", "results"]);
        options.CaseDeadline.ShouldEqual(TimeSpan.FromMinutes(5));
        options.MemoryLimitBytes.ShouldEqual(1024L * 1024 * 1024);
        options.Output.ShouldEqual("results");
    }

    [Theory]
    [InlineData("--case", "unknown")]
    [InlineData("--case-deadline", "16")]
    [InlineData("--memory-limit-mb", "0")]
    void should_reject_invalid_selection_or_bounds(string option, string value)
    {
        var args = option == "--case" ? new[] { option, value } : ["--case", "all", option, value];
        Assert.Throws<InvalidRecoveryInvocation>(() => RecoveryOptions.Parse(args));
    }
}
