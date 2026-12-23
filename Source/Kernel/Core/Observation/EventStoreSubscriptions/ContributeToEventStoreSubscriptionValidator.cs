// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Sequences;
using FluentValidation;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Represents the validator for <see cref="ContributeToEventStoreSubscription"/>.
/// </summary>
internal class ContributeToEventStoreSubscriptionValidator : CommandValidator<ContributeToEventStoreSubscription>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ContributeToEventStoreSubscriptionValidator"/> class.
    /// </summary>
    public ContributeToEventStoreSubscriptionValidator()
    {
        // The source event store may not exist yet: the subscription waits for it and attaches when it is created. The
        // cross-cutting EventStoreNameValidator existence check therefore applies to the target only.
        RuleFor(_ => _.EventStore).IgnoreConceptRules().RequiredEventStore()
            .NotEqual(EventStoreName.NotSet.Value).WithMessage("Event store name is required.");
        RuleFor(_ => _.EventStore).NotSystemEventStore();
        RuleFor(_ => _.TargetEventStore).RequiredEventStore();
        RuleFor(_ => _.TargetEventStore).NotSystemEventStore();
    }
}
