// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnation;

public class when_ensuring_a_name_with_the_branch_separator : given.an_owner
{
    protected override EventStoreNamespaceName OwnerNamespace => "orders~#1";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_only_admit_an_invalid_scope_when_already_listed(bool listed)
    {
        if (listed) _listing.Add(new NamespaceState(OwnerNamespace, _clock.GetUtcNow()));

        if (listed)
        {
            (await _owner.Ensure(OwnerNamespace)).ShouldEqual(OwnerNamespace);
        }
        else
        {
            (await Catch.Exception(() => _owner.Ensure(OwnerNamespace))).ShouldBeOfExactType<InvalidNamespaceName>();
            _writes.ShouldBeEmpty();
        }
    }
}
