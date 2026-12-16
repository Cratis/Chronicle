// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_Namespaces;

public class when_ensuring_a_name_with_the_branch_separator : given.a_namespaces_grain
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_only_admit_an_invalid_scope_when_already_listed(bool listed)
    {
        _namespace = "orders~#1";
        if (listed) _state.Namespaces.Add(new NamespaceState(_namespace, DateTimeOffset.UtcNow));

        if (listed) (await _namespaces.EnsureCanonical(_namespace)).ShouldEqual(_namespace);
        else (await Catch.Exception(() => _namespaces.EnsureCanonical(_namespace))).ShouldBeOfExactType<InvalidNamespaceName>();
        _state.NewNamespaces.ShouldBeEmpty();
    }
}
