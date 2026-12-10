// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.InMemory.Namespaces.for_NamespaceStorage;

public class when_checking_a_stored_listing : Specification
{
    [Fact]
    public async Task should_only_find_the_exact_name_until_deleted()
    {
        using var storage = new NamespaceStorage();
        await storage.Create("Tenant", DateTimeOffset.UnixEpoch);

        (await storage.IsListed("Tenant")).ShouldBeTrue();
        (await storage.IsListed("tenant")).ShouldBeFalse();
        await storage.Delete("Tenant");
        (await storage.IsListed("Tenant")).ShouldBeFalse();
    }
}
