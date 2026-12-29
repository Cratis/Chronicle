// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Properties;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Creates a non-idempotent join followed by a keyed property write and supplies their test data.
/// </summary>
internal static class JoinedClaimChanges
{
    internal const int Capacity = 5000;

    internal static Joined AddingChildTo(int joinValue) => new(
        new ExpandoObject(),
        joinValue,
        "count",
        ArrayIndexers.NoIndexers,
        [new ChildAdded("child", "children", "id", "child", ArrayIndexers.NoIndexers)])
    {
        HasKeyedFrom = true
    };

    internal static BsonArray Claims(int count) => new(Enumerable.Range(0, count).Select(index => new BsonString($"claim-{index}")));
}
