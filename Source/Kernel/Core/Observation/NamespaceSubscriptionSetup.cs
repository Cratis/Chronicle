// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Limits subscription setup for one namespace-added notification without skipping definitions after a failure.
/// </summary>
internal static class NamespaceSubscriptionSetup
{
    /// <summary>
    /// Attempts all definitions on the caller's grain scheduler, reporting any failure after they have settled.
    /// </summary>
    /// <typeparam name="T">The definition type.</typeparam>
    /// <param name="definitions">The definitions at the time of the notification.</param>
    /// <param name="admission">The subscription admission whose configured limit to reuse, without taking its silo slots.</param>
    /// <param name="subscribe">Sets up one definition in the added namespace.</param>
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
