// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Storage.for_StorageRunOptions;

public class when_parsing_shape_arguments : Specification
{
    StorageRunOptions _options = default!;

    void Because() => _options = StorageRunOptions.Parse([
        "--profile", "ignored", "--shape", "tenth", "--namespaces", "2", "--events", "2000", "--providers", "mongo",
        "--filter", "ignored", "--repetition", "ignored"]);

    [Fact] void should_select_the_shape() => _options.ShapeName.ShouldEqual("tenth");
    [Fact] void should_limit_namespaces() => _options.ShapeNamespaceCap.ShouldEqual(2);
    [Fact] void should_limit_events_per_namespace() => _options.ShapeEventCap.ShouldEqual(2000);
    [Fact] void should_keep_the_requested_provider() => _options.Providers.SequenceEqual([StorageProvider.Mongo]).ShouldBeTrue();
}
