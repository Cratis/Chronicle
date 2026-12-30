// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;

namespace Cratis.Chronicle.Secrets;

/// <summary>
/// Represents the validator for <see cref="SetGlobalSecret"/>.
/// </summary>
internal class SetGlobalSecretValidator : CommandValidator<SetGlobalSecret>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SetGlobalSecretValidator"/> class.
    /// </summary>
    public SetGlobalSecretValidator()
    {
        SecretRules.Name(RuleFor(_ => _.Name));
        SecretRules.Value(RuleFor(_ => _.Value));
    }
}
