// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.Sequences;
using FluentValidation;

namespace Cratis.Chronicle.Secrets;

/// <summary>
/// Represents the validator for <see cref="RemoveSecret"/>.
/// </summary>
internal class RemoveSecretValidator : CommandValidator<RemoveSecret>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RemoveSecretValidator"/> class.
    /// </summary>
    public RemoveSecretValidator()
    {
        RuleFor(_ => _.EventStore).NotEmpty().WithMessage("Event store name is required.");
        RuleFor(_ => _.EventStore).NotSystemEventStore();
        SecretRules.Name(RuleFor(_ => _.Name));
    }
}
