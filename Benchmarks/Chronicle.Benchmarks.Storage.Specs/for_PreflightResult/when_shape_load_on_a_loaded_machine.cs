// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Storage.for_PreflightResult;

public class when_shape_load_on_a_loaded_machine : Specification
{
    PreflightResult _result = default!;

    void Because() => _result = PreflightResult.Check(StorageRunOptions.Parse(["--shape", "tenth", "--namespaces", "2", "--events", "2000"]), new(100, 100, 100), 12);

    [Fact] void should_allow_the_load() => _result.ExitCode.ShouldEqual(0);
}
