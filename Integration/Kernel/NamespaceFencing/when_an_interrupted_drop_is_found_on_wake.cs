// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelCore;

using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;

using context = Cratis.Chronicle.Kernel.Integration.NamespaceFencing.when_an_interrupted_drop_is_found_on_wake.context;
using Owner = KernelCore::Cratis.Chronicle.Namespaces.INamespaceIncarnation;
using OwnerKey = KernelCore::Cratis.Chronicle.Namespaces.NamespaceIncarnationKey;

namespace Cratis.Chronicle.Kernel.Integration.NamespaceFencing;

[Collection(NamespaceFenceCollection.Name)]
public class when_an_interrupted_drop_is_found_on_wake(context context) : Given<context>(context)
{
    [Fact] Task should_reject_appends_and_require_an_operator() => Context.VerifyRecovery();

    public class context(NamespaceFenceFixture fixture) : given.a_named_namespace(fixture)
    {
        public async Task VerifyRecovery()
        {
            (await _oldWriter.AppendOnce("source", new NamespaceFenceValue("before removal"), "old")).IsSuccess.ShouldBeTrue();
            var open = (await _capability.NamespaceLifecycles.Get(Tenant))!;
            var now = DateTimeOffset.UtcNow;
            var closing = open.BeginRemoval(Guid.NewGuid(), now).BeginAttempt(now) with { Stage = NamespaceRemovalStage.Drop };
            var issued = closing.IssueStage() with { Revision = open.Revision + 1 };
            (await _capability.GetNamespaceMarker(Tenant).TryClose(open.Incarnation)).ShouldBeTrue();
            (await _capability.NamespaceLifecycles.TryWrite(Tenant, open.Revision, issued)).ShouldBeTrue();

            var refused = await Catch.Exception(() => _oldWriter.AppendOnce("source", new NamespaceFenceValue("during removal"), "during"));
            IsFenceRefusal(refused!).ShouldBeTrue();

            var store = Services.GetRequiredService<IStorage>().GetEventStore(_storeName);
            (await store.Namespaces.GetAll()).Any(entry => entry.Name.Value == Tenant).ShouldBeFalse();

            // The provider effect finished but its persisted intent is unacknowledged, as if the owner stopped here.
            // A drop addresses storage by name, so the wake must not issue it again on its own.
            await store.DropNamespace(Tenant);
            await Catch.Exception(() => Services.GetRequiredService<IGrainFactory>().GetGrain<Owner>(new OwnerKey(_storeName, Tenant).ToString()).Wake());
            var recovery = await WaitForRecoveryRequired();
            recovery.OperationId.ShouldEqual(issued.OperationId);
            recovery.Incarnation.ShouldEqual(open.Incarnation);
            recovery.DestructiveAttemptOutstanding.ShouldBeTrue();

            var refusedAfterWake = await Catch.Exception(() => _oldWriter.AppendOnce("source", new NamespaceFenceValue("after wake"), "after"));
            refusedAfterWake.ShouldBeOfExactType<CommandFailed>();
            (await StoredCount()).ShouldEqual(0UL);
        }

        async Task<NamespaceLifecycle> WaitForRecoveryRequired()
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(45), TimeProvider.System);
            using var observations = new PeriodicTimer(TimeSpan.FromMilliseconds(100), TimeProvider.System);
            while (true)
            {
                var state = (await _capability.NamespaceLifecycles.Get(Tenant))!;
                if (state.Status != NamespaceLifecycleStatus.Closing) return state.Status == NamespaceLifecycleStatus.RecoveryRequired ? state : throw new InvalidOperationException($"Unexpected namespace lifecycle: {state.Status}.");
                await observations.WaitForNextTickAsync(deadline.Token);
            }
        }
    }
}
