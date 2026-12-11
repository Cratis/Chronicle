// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemovalRecovery;

public class when_silos_have_not_forgotten_a_dropped_namespace : given.a_removal
{
    readonly ISiloNamespaceCaches _first = Substitute.For<ISiloNamespaceCaches>();
    readonly ISiloNamespaceCaches _second = Substitute.For<ISiloNamespaceCaches>();
    readonly INamespaceStorage _listing = Substitute.For<INamespaceStorage>();
    bool _secondAcknowledges;
    bool _listed = true;

    void Establish()
    {
        var first = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11111), 1);
        var second = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11112), 2);
        var grainFactory = Substitute.For<IGrainFactory>();
        var management = Substitute.For<IManagementGrain>();
        grainFactory.GetGrain<IManagementGrain>(0).Returns(management);
        management.GetHosts(onlyActive: true).Returns(new Dictionary<SiloAddress, SiloStatus>
        {
            [first] = SiloStatus.Active,
            [second] = SiloStatus.Active
        });
        grainFactory.GetSiloNamespaceCaches(first).Returns(_first);
        grainFactory.GetSiloNamespaceCaches(second).Returns(_second);
        _first.Forget(_store, _name).Returns(true);
        _second.Forget(_store, _name).Returns(_ => _secondAcknowledges);

        var storage = Substitute.For<IStorage>();
        var eventStore = Substitute.For<IEventStoreStorage>();
        storage.GetEventStore(_store).Returns(eventStore);
        eventStore.Namespaces.Returns(_listing);
        _listing.Delete(_name).Returns(_ =>
        {
            _listed = false;
            return Task.CompletedTask;
        });
        var deactivation = Substitute.For<INamespaceGrainDeactivation>();
        deactivation.TryDrain(_store, _name, Arg.Any<TimeSpan>()).Returns(true);
        deactivation.RequestDeactivationOf(_store, _name, Arg.Any<TimeSpan>()).Returns(Task.FromResult(Task.CompletedTask));
        var remover = new NamespaceRemover(
            grainFactory,
            storage,
            Substitute.For<IReminderTable>(),
            NullLogger<NamespaceRemover>.Instance,
            NamespaceCasingContext.Create(),
            deactivation,
            new NamespaceCacheRelease(grainFactory, NullLogger<NamespaceCacheRelease>.Instance, _clock),
            clock: _clock);
        _state = _state with { Stage = NamespaceRemovalStage.VerifyDropped };
        _recovery = CreateRecovery(state => remover.ExecuteForIncarnation(_store, state));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_keep_the_listing_until_all_active_silos_acknowledge_or_the_deadline_passes(bool acknowledgesBeforeDeadline)
    {
        var waiting = (await _recovery.Tick(_name))!;

        waiting.Status.ShouldEqual(NamespaceLifecycleStatus.Closing);
        waiting.Stage.ShouldEqual(NamespaceRemovalStage.VerifyDropped);
        waiting.LastFailure.ShouldEqual("NamespaceCachesNotForgotten");
        _listed.ShouldBeTrue();
        await _first.Received(1).Forget(_store, _name);
        await _second.Received(1).Forget(_store, _name);

        _secondAcknowledges = acknowledgesBeforeDeadline;
        if (!acknowledgesBeforeDeadline) _clock.Advance(waiting.Deadline!.Value - _clock.GetUtcNow());
        var removed = (await _recovery.Tick(_name))!;

        removed.Status.ShouldEqual(NamespaceLifecycleStatus.Removed);
        removed.LastFailure.ShouldEqual(acknowledgesBeforeDeadline ? string.Empty : "NamespaceCachesNotForgotten");
        removed.TotalAttempts.ShouldEqual(waiting.TotalAttempts);
        _listed.ShouldBeFalse();
        _effects.ShouldNotContain(NamespaceRemovalStage.Drop);
        await _second.Received(acknowledgesBeforeDeadline ? 3 : 2).Forget(_store, _name);
    }
}
