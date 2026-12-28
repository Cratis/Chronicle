// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_getting_instances;

public class and_the_primary_is_being_promoted : given.a_sink_observing_a_container
{
    Exception? _error;

    void Establish() => _promotingExists = true;

    async Task Because() => _error = await Catch.Exception(async () => await _sink.GetInstances());

    [Fact] void should_refuse_an_ambiguous_list() => _error.ShouldBeOfExactType<ReadModelPrimaryIsChanging>();
}
