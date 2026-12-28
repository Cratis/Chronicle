// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ReadModels;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_getting_instances;

/// <summary>
/// Passes before the promotion guard is added; it keeps the guard from refusing a read model that is genuinely empty.
/// </summary>
public class and_the_collection_was_never_created : given.a_sink_observing_a_container
{
    ReadModelInstances _result;

    async Task Because() => _result = await _sink.GetInstances();

    [Fact] void should_return_no_instances() => _result.Instances.ShouldBeEmpty();
    [Fact] void should_count_nothing() => _result.TotalCount.ShouldEqual(0);
}
