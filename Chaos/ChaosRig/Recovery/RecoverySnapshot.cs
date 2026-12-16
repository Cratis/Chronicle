// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>Evidence sampled together after a scenario stage.</summary>
/// <param name="First">Lifecycle observations for kernel A.</param>
/// <param name="Second">Lifecycle observations for kernel B.</param>
/// <param name="ActiveMembers">Current active members from the shared membership store.</param>
/// <param name="SiloDeclaredDead">Whether either run silo was declared dead since case start; null if unverified.</param>
internal sealed record RecoverySnapshot(
    KernelRecoveryEvidence First, KernelRecoveryEvidence Second, IReadOnlyList<ClusterMembership> ActiveMembers, bool? SiloDeclaredDead);
