// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Grpc.Core;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class with_an_identical_registration_replaced_before_readiness : given.a_pinned_registration
{
    void Establish()
    {
        var definition = Existing(EventGenerationDelivery.Pinned, 3);
        Commit(definition);
        _manager.SourceEventStoreAdded(new EventStoreName("source")).Returns(_ =>
        {
            // The no-op decision is already made and published. A new lifetime now has
            // the same definition, so starting the wait at a fresh tail would accept it.
            _history.Commit(definition.Identifier, new EventStoreSubscriptionRemoved());
            Commit(definition);
            return Task.CompletedTask;
        });
    }

    async Task Because() => _error = await Catch.Exception(() => _service.Add(_request));

    [Fact] void should_report_the_waited_for_lifetime_as_superseded() =>
        ((RpcException)_error).StatusCode.ShouldEqual(StatusCode.Aborted);

    [Fact] void should_not_append_a_registration_for_the_no_op() => RegistrationEvents().ShouldEqual(0);
}
