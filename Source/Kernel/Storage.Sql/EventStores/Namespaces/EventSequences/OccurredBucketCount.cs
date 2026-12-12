// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

/// <summary>
/// The event count for one histogram bucket returned by the database.
/// </summary>
/// <typeparam name="TKey">The provider's bucket key type.</typeparam>
/// <param name="Key">The bucket key.</param>
/// <param name="Count">The number of events in the bucket.</param>
internal record OccurredBucketCount<TKey>(TKey Key, long Count);
