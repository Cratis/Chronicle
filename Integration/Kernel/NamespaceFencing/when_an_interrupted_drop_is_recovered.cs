// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelCore;

using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;

using context = Cratis.Chronicle.Kernel.Integration.NamespaceFencing.when_an_interrupted_drop_is_recovered.context;
using Owner = KernelCore::Cratis.Chronicle.Namespaces.INamespaceIncarnation;
using OwnerKey = KernelCore::Cratis.Chronicle.Namespaces.NamespaceIncarnationKey;

namespace Cratis.Chronicle.Kernel.Integration.NamespaceFencing;

[Collection(NamespaceFenceCollection.Name)]
public class when_an_interrupted_drop_is_recovered(context context) : Given<context>(context)
{
    [Fact] Task should_reject_an_append_while_closing_and_recreate_an_empty_incarnation() => Context.VerifyRecovery();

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

            // Finish the provider effect but leave its persisted intent unacknowledged, as if the owner stopped here.
            await store.DropNamespace(Tenant);
            await Services.GetRequiredService<IGrainFactory>().GetGrain<Owner>(new OwnerKey(_storeName, Tenant).ToString()).Wake();
            var removed = await WaitForRemoval();
            removed.OperationId.ShouldEqual(issued.OperationId);

            await _owners.Ensure(_storeName, Tenant);
            (await _capability.NamespaceLifecycles.Get(Tenant))!.Incarnation.ShouldNotEqual(open.Incarnation);
            (await StoredCount()).ShouldEqual(0UL);
        }
    }
}
