// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

using context = Cratis.Chronicle.Kernel.Integration.NamespaceFencing.when_a_sqlite_operator_reconciles_a_drop.context;

namespace Cratis.Chronicle.Kernel.Integration.NamespaceFencing;

[Collection(NamespaceFenceCollection.Name)]
public class when_a_sqlite_operator_reconciles_a_drop(context context) : Given<context>(context)
{
    [Fact] void should_acknowledge_the_no_op_drop() => Context.ReconciledStage.ShouldEqual(nameof(NamespaceRemovalStage.VerifyDropped));
    [Fact] void should_finish_when_resumed() => Context.Removed.Status.ShouldEqual(NamespaceLifecycleStatus.Removed);

    public class context(NamespaceFenceFixture fixture) : given.a_recoverable_removal(fixture)
    {
        protected override bool UseSqlite => true;
        public string ReconciledStage = string.Empty;
        public NamespaceLifecycle Removed = null!;

        async Task Because()
        {
            await SeedUnknownDestructiveIntent();
            (await Reconcile(_revision)).IsSuccess.ShouldBeTrue();
            var status = await Status();
            ReconciledStage = status.Stage;
            (await Resume(status.Revision)).IsSuccess.ShouldBeTrue();
            Removed = await WaitForRemoval();
        }
    }
}
