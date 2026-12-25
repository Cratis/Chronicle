// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB;
using Cratis.Chronicle.Concepts.Observation;
using MongoDB.Bson.Serialization;

namespace Cratis.Chronicle.Storage.MongoDB.Observation;

/// <summary>
/// A class map for <see cref="FailedPartition"/>.
/// </summary>
public class FailedPartitionClassMap : IBsonClassMapFor<FailedPartition>
{
    /// <inheritdoc/>
    public void Configure(BsonClassMap<FailedPartition> classMap)
    {
        classMap.AutoMap();
        classMap.MapMember(_ => _.WebhookDisposition).SetIsRequired(false).SetIgnoreIfNull(true);
        classMap.MapMember(_ => _.WebhookRecoveryId).SetIsRequired(false).SetIgnoreIfNull(true);
        classMap.MapMember(_ => _.ReplayEpoch).SetIsRequired(false).SetIgnoreIfNull(true);
        classMap.MapMember(_ => _.ReplayUpTo).SetIsRequired(false).SetIgnoreIfNull(true);
        classMap.MapIdProperty(_ => _.Id);
        classMap.UnmapField(_ => _.LastAttempt);
        classMap.UnmapField(_ => _.EffectiveRetryStart);
        classMap.MapMember(_ => _.RetryStart).SetIsRequired(false).SetIgnoreIfNull(true);
        classMap.MapMember(_ => _.RecoveryCursor).SetIgnoreIfNull(true);
        classMap.MapMember(_ => _.RecoveryOwner).SetIgnoreIfNull(true);
        classMap.MapMember(_ => _.Hold).SetIgnoreIfNull(true);
        classMap.MapMember(_ => _.Deferral).SetIsRequired(false).SetIgnoreIfNull(true);
    }
}
