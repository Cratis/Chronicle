// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Arc.Authorization;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Events.EventSequences;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Microsoft.AspNetCore.Http;

namespace Cratis.Chronicle.Sequences.for_Revise.when_handling;

public class and_a_system_revision_involves_a_kernel_type : Specification
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_refuse_before_recording_a_revision(bool originalIsKernelType)
    {
        var kernel = typeof(EventRevised).GetEventType();
        var original = originalIsKernelType ? kernel : new Concepts.Events.EventType("client-event", 1);
        var replacement = originalIsKernelType ? "client-event" : kernel.Id.Value;
        var storage = Substitute.For<IStorage>();
        var context = Concepts.Events.EventContext.EmptyWithEventSourceId("source") with { EventType = original };
        storage.GetEventStore("store").GetNamespace("namespace").GetEventSequence("System").GetEventAt(0UL)
            .Returns(new Concepts.Events.AppendedEvent(context, new ExpandoObject()));
        var grains = Substitute.For<IGrainFactory>();
        var command = new Revise("store", "namespace", "System", 0, new(replacement, 1, false), "{}");

        await Assert.ThrowsAsync<InvalidOperationException>(() => command.Handle(grains, new(new HttpContextAccessor()), Substitute.For<ICurrentPrincipalAccessor>(), storage, Substitute.For<IJsonSchemaMetadataManager>(), CorrelationId.New()));

        grains.ReceivedCalls().ShouldBeEmpty();
    }
}
