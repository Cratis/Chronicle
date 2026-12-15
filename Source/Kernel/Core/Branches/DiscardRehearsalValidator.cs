// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.Sequences;
using FluentValidation;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents the validator for <see cref="DiscardRehearsal"/>.
/// </summary>
internal class DiscardRehearsalValidator : CommandValidator<DiscardRehearsal>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DiscardRehearsalValidator"/> class.
    /// </summary>
    public DiscardRehearsalValidator()
    {
        RuleFor(_ => _.EventStore).RequiredEventStore();
        RuleFor(_ => _.EventStore).NotSystemEventStore();
        RuleFor(_ => _.EventStore).NoKeySeparator();
        RuleFor(_ => _.Namespace).RequiredNamespace();
        RuleFor(_ => _.Namespace).NoKeySeparator();
        RuleFor(_ => _.Namespace).NotARehearsalOrBranch();
        RuleFor(_ => _.Rehearsal)
            .Must(rehearsal => Concepts.Branches.RehearsalName.IsValid(rehearsal))
            .WithMessage(_ => Concepts.Branches.RehearsalName.GetInvalidReason(_.Rehearsal) ?? string.Empty);
    }
}
