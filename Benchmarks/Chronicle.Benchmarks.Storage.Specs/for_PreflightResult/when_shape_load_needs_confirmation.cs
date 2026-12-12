// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Storage.for_PreflightResult;

public class when_shape_load_needs_confirmation : Specification
{
    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    void should_only_start_a_large_shape_load_when_confirmed(bool confirmed, int exitCode)
    {
        var options = StorageRunOptions.Parse(confirmed ? ["--shape", "tenth", StorageRunOptions.ConfirmFlag] : ["--shape", "tenth"]);
        PreflightResult.Check(options, new(0.1, 0.1, 0.1), 12).ExitCode.ShouldEqual(exitCode);
    }
}
