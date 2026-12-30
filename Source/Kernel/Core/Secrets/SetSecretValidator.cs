// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.Sequences;
using FluentValidation;

namespace Cratis.Chronicle.Secrets;

/// <summary>
/// Represents the validator for <see cref="SetSecret"/>.
/// </summary>
internal class SetSecretValidator : CommandValidator<SetSecret>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SetSecretValidator"/> class.
    /// </summary>
    public SetSecretValidator()
    {
        RuleFor(_ => _.EventStore).NotEmpty().WithMessage("Event store name is required.");
        RuleFor(_ => _.EventStore).NotSystemEventStore();
        SecretRules.Name(RuleFor(_ => _.Name));
        SecretRules.Value(RuleFor(_ => _.Value));
    }
}
