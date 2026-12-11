// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.Sequences;
using FluentValidation;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents the validator for <see cref="StartBranch"/>.
/// </summary>
internal class StartBranchValidator : CommandValidator<StartBranch>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="StartBranchValidator"/> class.
    /// </summary>
    public StartBranchValidator()
    {
        RuleFor(_ => _.EventStore).RequiredEventStore();
        RuleFor(_ => _.EventStore).NotSystemEventStore();
        RuleFor(_ => _.EventStore).NoKeySeparator();
        RuleFor(_ => _.Namespace).RequiredNamespace();
        RuleFor(_ => _.Namespace).NoKeySeparator();
        RuleFor(_ => _.Namespace).NotARehearsalOrBranch();
        RuleFor(_ => _.Name).Must(name => !string.IsNullOrWhiteSpace(name)).WithMessage("A branch name is required.");
        RuleFor(_ => _.Id).Must(id => !string.IsNullOrWhiteSpace(id)).WithMessage("A branch identifier is required.");
        RuleFor(_ => _.LeaseDuration).GreaterThan(TimeSpan.Zero).WithMessage("A branch requires a lease duration; there is no default.");
        RuleFor(_ => _.GracePeriod).GreaterThan(TimeSpan.Zero).WithMessage("A branch requires a grace period; there is no default.");
    }
}
