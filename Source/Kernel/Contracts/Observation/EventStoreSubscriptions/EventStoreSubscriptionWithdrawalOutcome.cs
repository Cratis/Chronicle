// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;

/// <summary>
/// The outcomes of a conditional withdrawal.
/// </summary>
[ProtoContract]
public enum EventStoreSubscriptionWithdrawalOutcome
{
    /// <summary>The revision no longer matches, or contributions remain. Nothing was changed.</summary>
    Changed = 0,

    /// <summary>The withdrawal was committed.</summary>
    Withdrawn = 1,

    /// <summary>The registration at this revision is no longer live, for example because it was redacted. Nothing was changed.</summary>
    NotActive = 2
}
