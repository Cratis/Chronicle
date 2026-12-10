// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Namespaces;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;

using context = Cratis.Chronicle.Kernel.Integration.NamespaceFencing.when_an_operator_reconciles_an_undeleted_listing.context;

namespace Cratis.Chronicle.Kernel.Integration.NamespaceFencing;

[Collection(NamespaceFenceCollection.Name)]
public class when_an_operator_reconciles_an_undeleted_listing(context context) : Given<context>(context)
{
    [Fact] void should_refuse_an_unverified_outcome() => Context.Codes.ShouldEqual<string>([NamespaceErrorCodes.RemovalOutcomeUnverified]);
    [Fact] void should_leave_the_outstanding_intent_unchanged() => Context.After.ShouldEqual(Context.Before);
    [Fact] void should_not_delete_the_listing() => Context.StillListed.ShouldBeTrue();

    public class context(NamespaceFenceFixture fixture) : given.a_recoverable_removal(fixture)
    {
        public IEnumerable<string> Codes = [];
        public NamespaceLifecycle Before = null!;
        public NamespaceLifecycle After = null!;
        public bool StillListed;

        async Task Because()
        {
            await SeedUnknownDestructiveIntent(NamespaceRemovalStage.DeleteListing);
            var listings = Services.GetRequiredService<IStorage>().GetEventStore(_storeName).Namespaces;
            await listings.Ensure(Tenant);
            Before = (await _capability.NamespaceLifecycles.Get(Tenant))!;
            Codes = (await Reconcile(_revision)).ExceptionMessages;
            After = (await _capability.NamespaceLifecycles.Get(Tenant))!;
            StillListed = await listings.IsListed(Tenant);
        }
    }
}
