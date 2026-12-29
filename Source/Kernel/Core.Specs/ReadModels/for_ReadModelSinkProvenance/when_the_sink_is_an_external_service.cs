// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Sinks;

namespace Cratis.Chronicle.ReadModels.for_ReadModelSinkProvenance;

public class when_the_sink_is_an_external_service : given.a_provenance_inventory
{
    Exception? _error;

    async Task Because()
    {
        var definition = _model with { Sink = new(SinkConfigurationId.None, WellKnownSinkTypes.ExternalService) };
        _error = await Catch.Exception(() => _provenance.EnsureReadable(Store, EventStoreNamespaceName.Default, definition));
    }

    [Fact] void should_not_refuse_it_for_having_no_database_to_read() => _error.ShouldBeNull();
}
