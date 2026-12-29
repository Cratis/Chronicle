// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using ClaimSpecs = Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_applying_changes_with_a_claim;

/// <summary>
/// Releasing one partition must not release another partition on the same row.
/// </summary>
public class and_one_partitions_claim_is_released : ClaimSpecs.and_one_partitions_claim_is_released<InMemorySinkHarness>;
