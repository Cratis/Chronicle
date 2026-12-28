// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Limits subscription work on the caller's grain scheduler without skipping items after a failure.
/// </summary>
internal static class NamespaceSubscriptionSetup
{
    /// <summary>
    /// Attempts all items on the caller's grain scheduler, reporting any failure after they have settled.
    /// </summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="definitions">The items to process.</param>
    /// <param name="admission">The subscription admission whose configured limit to reuse, without taking its silo slots.</param>
    /// <param name="subscribe">Processes one item.</param>
    /// <returns>A task that completes when all attempts have settled.</returns>
    internal static async Task Run<T>(IEnumerable<T> definitions, ISubscriptionAdmission? admission, Func<T, Task> subscribe)
    {
        var snapshot = definitions.ToArray();
        var limit = SubscriptionAdmission.ResolveLimit(admission?.Limit ?? 0, Environment.ProcessorCount);
        using var gate = new SemaphoreSlim(limit, limit);
        await Task.WhenAll(snapshot.Select(async definition =>
        {
            await gate.WaitAsync();
            try
            {
                await subscribe(definition);
            }
            finally
            {
                gate.Release();
            }
        }));
    }
}
