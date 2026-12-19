// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Vault;

/// <summary>
/// Exception that gets thrown when a read from HashiCorp Vault does not finish within its operation budget.
/// </summary>
/// <remarks>
/// The read failed; nothing is known about the key or its erasure. It is never to be treated as an absent key.
/// The message names only the operation and the budget, never a path, identifier or token.
/// </remarks>
/// <param name="operation">The name of the operation that ran out of budget.</param>
/// <param name="budget">The budget that was exceeded.</param>
public class VaultOperationBudgetExceeded(string operation, TimeSpan budget)
    : Exception($"The Vault operation '{operation}' did not finish within its budget of {budget.TotalSeconds:0.###} seconds")
{
    /// <summary>
    /// Gets the name of the operation that ran out of budget.
    /// </summary>
    public string Operation { get; } = operation;

    /// <summary>
    /// Gets the budget that was exceeded.
    /// </summary>
    public TimeSpan Budget { get; } = budget;
}
