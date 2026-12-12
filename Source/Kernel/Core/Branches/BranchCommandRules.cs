// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using FluentValidation;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Validation rules shared by the commands working on the branch catalog.
/// </summary>
internal static class BranchCommandRules
{
    /// <summary>
    /// Requires the namespace to be one of the application, not a rehearsal or branch: the branch catalog belongs to the
    /// namespace, and there is no branch on a branch and no rehearsal on a rehearsal.
    /// </summary>
    /// <typeparam name="T">Type being validated.</typeparam>
    /// <param name="rule">The rule builder.</param>
    /// <returns>The rule builder options.</returns>
    internal static IRuleBuilderOptions<T, string> NotARehearsalOrBranch<T>(this IRuleBuilder<T, string> rule) =>
        rule.Must(static value => value is null || !BranchScope.IsScoped(value))
            .WithMessage("Rehearsals and branches are managed from the namespace they belong to, not from within a rehearsal or branch.");
}
