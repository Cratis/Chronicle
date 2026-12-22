// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Contracts.ReadModelLookups;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Sinks;
using Grpc.Core;
using Microsoft.Extensions.Logging.Abstractions;
using ReadModelPrimaryIsChanging = Cratis.Chronicle.Storage.MongoDB.Sinks.ReadModelPrimaryIsChanging;

namespace Cratis.Chronicle.Services.ReadModelLookups.for_ReadModelLookups.when_finding_by_composite_key;

public class and_the_primary_is_being_promoted : global::Cratis.Chronicle.ReadModelLookups.for_ReadModelLookup.when_finding_by_composite_key.given.a_composite_key_read
{
    Exception _error;

    void Establish() =>
        _store.FindByCompositeKey(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ReadModelDefinition>(), Arg.Any<Key>())
            .Returns(Task.FromException<CompositeKeyLookupResult>(new ReadModelPrimaryIsChanging(_definition.ContainerName)));

    async Task Because()
    {
        var service = new ReadModelLookups(_grains, _store, new TypeFormats(), _converter, new JsonSerializerOptions(), _provenance, NamespaceCasingContext.Create(), NullLogger<ReadModelLookups>.Instance);
        _error = await Catch.Exception(() => service.FindByCompositeKey(new FindByCompositeKeyRequest
        {
            EventStore = EventStore,
            Namespace = Namespace,
            ReadModel = "model",
            Parts = _parts
        }));
    }

    [Fact] void should_answer_unavailable() => ((RpcException)_error).StatusCode.ShouldEqual(StatusCode.Unavailable);
    [Fact] void should_say_when_to_retry() => ((RpcException)_error).Trailers.GetValue("retry-after").ShouldEqual("1");
}
