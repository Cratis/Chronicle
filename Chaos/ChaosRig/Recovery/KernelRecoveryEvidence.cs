// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>Pairs inspect with cumulative lifecycle history; inspect alone can hide failures after a restart.</summary>
/// <param name="Container">The inspect snapshot.</param>
/// <param name="MemoryLimitVerified">Whether the requested positive cgroup limit was inspected before load.</param>
/// <param name="Starts">Cumulative observed starts, including both manual and automatic restarts; null if history is unverified.</param>
/// <param name="OomKills">Cumulative observed OOM kills; null if history is unverified.</param>
internal sealed record KernelRecoveryEvidence(KernelContainerEvidence? Container, bool MemoryLimitVerified, int? Starts, int? OomKills);
