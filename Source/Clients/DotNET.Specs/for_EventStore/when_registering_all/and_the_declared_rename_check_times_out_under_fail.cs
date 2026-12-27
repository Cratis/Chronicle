// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Discovery;
using Microsoft.Extensions.Logging;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.for_EventStore.when_registering_all;

public class and_the_declared_rename_check_times_out_under_fail : given.an_event_store_with_a_declared_rename
{
    void Establish()
    {
        SetField("_identityDriftPolicy", ArtifactIdentityDriftPolicy.Fail);
        _servicesAccessor.Services.Observers.GetObservers(Arg.Any<AllObserversRequest>(), Arg.Any<CallContext>())
            .Returns(Task.FromCanceled<IEnumerable<ObserverInformation>>(new CancellationToken(canceled: true)));
    }

    async Task Because() => _exception = await Catch.Exception(_eventStore.RegisterAll);

    [Fact] void should_continue_registration_without_inventing_findings() => _exception.ShouldBeNull();
    [Fact] void should_not_report_a_rename() => _eventStore.Registration.IdentityDrift.ShouldBeEmpty();
    [Fact] void should_warn_that_the_check_could_not_run() => _diagnosticLogger.ReceivedCalls().Any(_ => _.GetMethodInfo().Name == nameof(ILogger.Log) && Equals(_.GetArguments()[0], LogLevel.Warning)).ShouldBeTrue();
    [Fact] void should_register_event_types() => _eventStore.EventTypes.Received(1).Register();
}
