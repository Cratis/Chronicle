// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.Sequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Represents the validator for <see cref="WithdrawEventStoreSubscriptionContribution"/>.
/// </summary>
internal class WithdrawEventStoreSubscriptionContributionValidator : CommandValidator<WithdrawEventStoreSubscriptionContribution>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="WithdrawEventStoreSubscriptionContributionValidator"/> class.
    /// </summary>
    public WithdrawEventStoreSubscriptionContributionValidator()
    {
        RuleFor(_ => _.EventStore).RequiredEventStore();
        RuleFor(_ => _.EventStore).NotSystemEventStore();
        RuleFor(_ => _.TargetEventStore).RequiredEventStore();
        RuleFor(_ => _.TargetEventStore).NotSystemEventStore();
    }
}
