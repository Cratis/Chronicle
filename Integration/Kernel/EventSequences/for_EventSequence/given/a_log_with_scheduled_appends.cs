// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Registrations;

namespace Cratis.Chronicle.Kernel.Integration.EventSequences.for_EventSequence.given;

public class a_log_with_scheduled_appends(ChronicleFixture fixture) : Specification<ChronicleFixture>(fixture)
{
    protected string _key;
    protected EventSourceId _customer;

    public override bool AutoDiscoverArtifacts => false;
    public override IEnumerable<Type> EventTypes => [typeof(CustomerNamed)];

    async Task Establish()
    {
        await EventStore.DiscoverAll();
        await EventStore.RegisterAll();
        (await EventStore.WaitForRegistration(TimeSpan.FromSeconds(30))).IsSuccess.ShouldBeTrue();
        _key = $"schedule-{Guid.NewGuid():N}";
        _customer = $"customer-{Guid.NewGuid():N}";
    }

    protected async Task<int> CountEvents() => (await EventStore.EventLog.GetFromSequenceNumber(EventSequenceNumber.First, _customer)).Count;

    protected Task<int> WaitForEvents(int expected, TimeSpan timeout) =>
        ReadinessWait.Until(CountEvents, count => count >= expected, timeout);
}
