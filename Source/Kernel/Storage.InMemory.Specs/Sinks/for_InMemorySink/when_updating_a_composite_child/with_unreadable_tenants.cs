// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;

using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.when_matching_a_composite_child;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_updating_a_composite_child;

public class with_unreadable_tenants : Contract.with_unreadable_tenants<InMemorySinkHarness>
{
    protected override async Task<(string Tenant, string Name)[]> ReadChildren()
    {
        var root = (IDictionary<string, object?>)(await _sink.FindOrDefault(_root))!;
        return ((IEnumerable<object>)root["children"]!).Cast<IDictionary<string, object?>>()
            .Select(child => ((string)((IDictionary<string, object?>)child["key"]!)["tenant"]!, (string)child["name"]!))
            .ToArray();
    }

    protected override Task<ExpandoObject?> ReadInitialState() => _sink.FindOrDefault(_root);
}
