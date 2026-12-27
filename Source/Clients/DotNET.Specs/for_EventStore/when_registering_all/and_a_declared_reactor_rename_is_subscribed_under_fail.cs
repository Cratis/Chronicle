// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.EventStores;
using Cratis.Chronicle.Discovery;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.for_EventStore.when_registering_all;

public class and_a_declared_reactor_rename_is_subscribed_under_fail : given.an_event_store_with_a_declared_rename
{
    void Establish() => SetField("_identityDriftPolicy", ArtifactIdentityDriftPolicy.Fail);

    async Task Because() => _exception = await Catch.Exception(_eventStore.RegisterAll);

    [Fact] void should_refuse_registration() => _exception.ShouldBeOfExactType<ArtifactIdentityDriftDetected>();
    [Fact] void should_publish_the_failure() => _eventStore.Registration.Failure.ShouldEqual(_exception);
    [Fact] void should_retain_the_subscribed_finding() => _eventStore.Registration.IdentityDrift.Single().DeclaredRename!.Subscription.ShouldEqual(FormerObserverSubscription.Subscribed);
    [Fact] void should_not_ensure_the_store() => _servicesAccessor.Services.EventStores.DidNotReceive().EnsureEventStore(Arg.Any<EnsureEventStoreRequest>(), Arg.Any<CallContext>());
    [Fact] void should_not_register_event_types() => _eventStore.EventTypes.DidNotReceive().Register();
    [Fact] void should_not_retry_in_the_background() => _eventStore.PendingBackgroundRegistrationRetry.ShouldBeNull();
    [Fact] void should_not_recommend_removing_a_subscribed_observer() => _exception!.Message.Contains("Observers.Remove", StringComparison.Ordinal).ShouldBeFalse();
}
