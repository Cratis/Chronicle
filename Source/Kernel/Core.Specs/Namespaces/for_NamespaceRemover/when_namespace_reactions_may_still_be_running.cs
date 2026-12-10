// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Reactors.Kernel;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_namespace_reactions_may_still_be_running
{
    [Theory]
    [InlineData(true, 11, 10, false)]
    [InlineData(true, 9, 11, false)]
    [InlineData(true, 11, 11, true)]
    [InlineData(false, 0, 0, true)]
    public async Task should_only_proceed_when_no_recorded_reaction_is_pending(bool hasWatermark, ulong seedingNext, ulong registrationNext, bool mayProceed)
    {
        EventStoreNamespaceName name = "tenant";
        var now = DateTimeOffset.UtcNow;
        var observers = Substitute.For<IObserverStateStorage>();
        observers.Get((ObserverId)$"$system.{typeof(NamespacesReactor).GetReactorId()}")
            .Returns(ObserverState.Empty with { NextEventSequenceNumber = seedingNext });
        observers.Get((ObserverId)$"$system.{typeof(ReactorsReactor).GetReactorId()}")
            .Returns(ObserverState.Empty with { NextEventSequenceNumber = registrationNext });
        var storage = Substitute.For<IStorage>();
        var system = Substitute.For<IEventStoreStorage>();
        var systemNamespace = Substitute.For<IEventStoreNamespaceStorage>();
        storage.GetEventStore(EventStoreName.System).Returns(system);
        system.GetNamespace(EventStoreNamespaceName.Default).Returns(systemNamespace);
        systemNamespace.Observers.Returns(observers);
        var remover = new NamespaceRemover(
            Substitute.For<IGrainFactory>(),
            storage,
            Substitute.For<IReminderTable>(),
            NullLogger<NamespaceRemover>.Instance,
            NamespaceCasingContext.Create(),
            Substitute.For<INamespaceGrainDeactivation>(),
            Substitute.For<INamespaceCacheRelease>());
        var state = NamespaceLifecycle.Open(name, NamespaceIncarnationId.New(), now).BeginRemoval(Guid.NewGuid(), now) with
        {
            Stage = NamespaceRemovalStage.SettleReactions,
            ReactionsSettleThrough = hasWatermark ? new EventSequenceNumber(10) : null
        };

        var outcome = await remover.ExecuteForIncarnation("store", state);

        outcome.ShouldEqual(mayProceed ? NamespaceRemovalStageOutcome.Completed : NamespaceRemovalStageOutcome.Waiting);
    }
}
