// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Integration.Clustering.for_OwnerlessPartitionReplay;

/// <summary>One read model per scenario, so a sink left with a failed window stays out of the other one.</summary>
/// <param name="Count">The number of events folded.</param>
public record PendingWriteReadModel(int Count);
