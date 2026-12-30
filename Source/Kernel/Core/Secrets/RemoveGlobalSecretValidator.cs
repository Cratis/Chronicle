// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;

namespace Cratis.Chronicle.Secrets;

/// <summary>
/// Represents the validator for <see cref="RemoveGlobalSecret"/>.
/// </summary>
internal class RemoveGlobalSecretValidator : CommandValidator<RemoveGlobalSecret>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RemoveGlobalSecretValidator"/> class.
    /// </summary>
    public RemoveGlobalSecretValidator() => SecretRules.Name(RuleFor(_ => _.Name));
}
