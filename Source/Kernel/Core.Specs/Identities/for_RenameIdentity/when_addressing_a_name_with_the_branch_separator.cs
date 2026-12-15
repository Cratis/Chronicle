// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Identities.for_RenameIdentity;

public class when_addressing_a_name_with_the_branch_separator : Specification
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_only_open_an_invalid_scope_when_already_listed(bool listed)
    {
        var command = new RenameIdentity("store", "orders~!", "subject", "New name");
        var storage = Substitute.For<IStorage>();
        var store = storage.GetEventStore(command.EventStore);
        store.Namespaces.IsListed(command.Namespace).Returns(listed);

        if (listed)
        {
            await command.Handle(storage);
            await store.GetNamespace(command.Namespace).Identities.Received(1).Rename(command.Subject, command.Name);
        }
        else
        {
            (await Catch.Exception(() => command.Handle(storage))).ShouldBeOfExactType<InvalidNamespaceName>();
            store.DidNotReceive().GetNamespace(command.Namespace);
        }
    }
}
