// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;

namespace Cratis.Chronicle.Integration.Clustering.for_OwnerlessPartitionReplay;

public static class OwnerlessDeliveries
{
    public static readonly ConcurrentQueue<(string Source, int Sequence)> All = new();

    public static IEnumerable<int> For(string source) => All.Where(_ => _.Source == source).Select(_ => _.Sequence).ToArray();
}
