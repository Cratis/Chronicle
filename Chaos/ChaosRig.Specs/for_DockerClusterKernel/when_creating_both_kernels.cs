// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_DockerClusterKernel;

/// <summary>
/// Specifies that cleanup can find either kernel even if setup never completed.
/// </summary>
public class when_creating_both_kernels : Specification
{
    DockerClusterKernel[] _kernels;
    IReadOnlyList<string>[] _commands;

    void Establish() => _kernels = [new("test-run", "kernel-a", 49152, null), new("test-run", "kernel-b", 49153, null)];

    void Because() => _commands = _kernels.Select(kernel => kernel.StartArguments("local-image", "run-network")).ToArray();

    [Fact]
    void should_label_both_creates_for_run_cleanup() => Assert.All(_commands, command =>
        command.Zip(command.Skip(1)).Contains(("--label", "chronicle-chaos=test-run")).ShouldBeTrue());
}
