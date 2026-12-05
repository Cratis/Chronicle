// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Polly;

namespace Cratis.Chronicle.Setup;

/// <summary>
/// Holds a storage slot while the inner attempt runs.
/// </summary>
/// <param name="gate">The silo-wide storage concurrency gate.</param>
internal sealed class StorageConcurrencyStrategy(StorageConcurrencyGate gate) : ResilienceStrategy
{
    /// <inheritdoc/>
    protected override ValueTask<Outcome<TResult>> ExecuteCore<TResult, TState>(
        Func<ResilienceContext, TState, ValueTask<Outcome<TResult>>> callback,
        ResilienceContext context,
        TState state) => gate.Run(() => callback(context, state));
}
