// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.EventTypes;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Discovery;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.for_EventStore.when_registering_all;

public class and_listing_event_types_fails_with_a_declared_rename_under_fail : given.an_event_store_with_a_declared_rename
{
    void Establish()
    {
        SetField("_identityDriftPolicy", ArtifactIdentityDriftPolicy.Fail);
        _servicesAccessor.Services.EventTypes.AllEventTypes(Arg.Any<AllEventTypesRequest>(), Arg.Any<CallContext>())
            .Returns(Task.FromException<QueryResult<IEnumerable<EventTypeDetailsResponse>>>(new InvalidOperationException("Unable to list event types")));
    }

    async Task Because() => _exception = await Catch.Exception(_eventStore.RegisterAll);

    [Fact] void should_refuse_registration() => _exception.ShouldBeOfExactType<ArtifactIdentityDriftDetected>();
    [Fact] void should_not_register_event_types() => _eventStore.EventTypes.DidNotReceive().Register();
}
