// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Discovery;
using Cratis.Chronicle.Reducers;
using Microsoft.Extensions.Logging;
using ProtoBuf.Grpc;
using FormerlyKnownAs = Cratis.Chronicle.Observation.FormerlyKnownAsAttribute;

namespace Cratis.Chronicle.for_EventStore.when_registering_all;

public class and_a_declared_reducer_rename_is_detected_under_fail : given.an_event_store_with_a_declared_rename
{
    void Establish()
    {
        SetField("_identityDriftPolicy", ArtifactIdentityDriftPolicy.Fail);
        var reducer = Substitute.For<IReducerHandler>();
        reducer.Id.Returns(new ReducerId("New.BuildModel"));
        reducer.ReducerType.Returns(typeof(BuildModel));
        reducer.ReadModelType.Returns(typeof(BuildableModel));
        _eventStore.Reducers.GetAllHandlers().Returns([reducer]);
        _servicesAccessor.Services.Observers.GetObservers(Arg.Any<AllObserversRequest>(), Arg.Any<CallContext>()).Returns([
            new ObserverInformation { Id = FormerId, Type = ObserverType.Reducer, Owner = ObserverOwner.Client, EventSequenceId = "event-log" }
        ]);
    }

    async Task Because() => _exception = await Catch.Exception(_eventStore.RegisterAll);

    [Fact] void should_continue_registration() => _exception.ShouldBeNull();
    [Fact] void should_retain_the_declared_reducer_rename() => _eventStore.Registration.IdentityDrift.Single().DeclaredRename!.Subscription.ShouldEqual(FormerObserverSubscription.Subscribed);
    [Fact] void should_log_information() => _diagnosticLogger.ReceivedCalls().Any(_ => _.GetMethodInfo().Name == nameof(ILogger.Log) && Equals(_.GetArguments()[0], LogLevel.Information)).ShouldBeTrue();
    [Fact] void should_register_event_types() => _eventStore.EventTypes.Received(1).Register();

    [FormerlyKnownAs(FormerId)]
    public class BuildModel;
}
