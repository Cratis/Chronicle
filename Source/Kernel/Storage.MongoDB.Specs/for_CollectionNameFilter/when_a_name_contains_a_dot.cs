// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.for_CollectionNameFilter;

public class when_a_name_contains_a_dot : Specification
{
    IEnumerable<string> _matching;

    void Because() => _matching = BranchCollectionNames.Matching(
        ["sales.orders", "sales-orders", "sales.orders-archive", "old-sales.orders", "customers", "invoices"],
        CollectionNameFilter.MatchingAny("sales.orders", "customers"));

    [Fact] void should_only_match_the_exact_names() => _matching.ShouldContainOnly("sales.orders", "customers");
}
