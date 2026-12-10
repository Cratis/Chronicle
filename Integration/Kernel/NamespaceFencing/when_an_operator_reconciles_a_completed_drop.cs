// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Namespaces;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;

using context = Cratis.Chronicle.Kernel.Integration.NamespaceFencing.when_an_operator_reconciles_a_completed_drop.context;

namespace Cratis.Chronicle.Kernel.Integration.NamespaceFencing;

[Collection(NamespaceFenceCollection.Name)]
public class when_an_operator_reconciles_a_completed_drop(context context) : Given<context>(context)
{
    [Fact] void should_refuse_the_stale_revision() => Context.StaleCodes.ShouldEqual<string>([NamespaceErrorCodes.WriteConflict]);
    [Fact] void should_acknowledge_the_drop_without_continuing() => (Context.Reconciled.Status, Context.Reconciled.Stage)
        .ShouldEqual((nameof(NamespaceLifecycleStatus.RecoveryRequired), nameof(NamespaceRemovalStage.VerifyDropped)));
    [Fact] void should_clear_the_unknown_outcome() => Context.Reconciled.DestructiveAttemptOutstanding.ShouldBeFalse();
    [Fact] void should_finish_when_resumed() => Context.Removed.Status.ShouldEqual(NamespaceLifecycleStatus.Removed);

    public class context(NamespaceFenceFixture fixture) : given.a_recoverable_removal(fixture)
    {
        public IEnumerable<string> StaleCodes = [];
        public NamespaceRemovalStatusResponse Reconciled = null!;
        public NamespaceLifecycle Removed = null!;

        async Task Because()
        {
            await SeedUnknownDestructiveIntent();
            await Services.GetRequiredService<IStorage>().GetEventStore(_storeName).DropNamespace(Tenant);
            StaleCodes = (await Reconcile(_revision - 1)).ExceptionMessages;
            (await Reconcile(_revision)).IsSuccess.ShouldBeTrue();
            Reconciled = await Status();
            (await Resume(Reconciled.Revision)).IsSuccess.ShouldBeTrue();
            Removed = await WaitForRemoval();
        }
    }
}
