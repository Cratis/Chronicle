// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using FluentValidation;

namespace Cratis.Chronicle.Secrets;

/// <summary>
/// Holds the rules every secret command shares.
/// </summary>
static class SecretRules
{
    /// <summary>
    /// The longest value a secret can have, in characters.
    /// </summary>
    internal const int MaxValueLength = 65536;

    /// <summary>
    /// Requires a valid secret name.
    /// </summary>
    /// <typeparam name="T">The type of the command.</typeparam>
    /// <param name="rule">The rule for the name.</param>
    internal static void Name<T>(IRuleBuilder<T, string> rule) =>
        rule.Must(SecretAddress.IsValidName)
            .WithMessage($"The name of a secret is 1 to {SecretAddress.MaxNameLength} letters, digits or - _ . @ :.");

    /// <summary>
    /// Requires a value, within the limit. The message never repeats the value.
    /// </summary>
    /// <typeparam name="T">The type of the command.</typeparam>
    /// <param name="rule">The rule for the value.</param>
    internal static void Value<T>(IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithMessage("The value of a secret is required.")
            .MaximumLength(MaxValueLength).WithMessage($"The value of a secret is at most {MaxValueLength} characters.");
}
