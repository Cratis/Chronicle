// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Owns the original worker processes for the duration of one recovery case.
/// </summary>
/// <param name="connection">The connection containing both kernels.</param>
internal sealed class ShapeWorkerCohort(string connection) : IAsyncDisposable
{
    readonly List<ShapeWorkerProcess> _workers = [];

    /// <inheritdoc/>
    public async ValueTask DisposeAsync() => await Task.WhenAll(_workers.Select(worker => worker.DisposeAsync().AsTask()));

    /// <summary>
    /// Starts a small cohort with one process per shape namespace.
    /// </summary>
    /// <param name="cancellation">The case deadline.</param>
    /// <returns>The clients available for recovery operations.</returns>
    internal Task<IReadOnlyList<IRecoveryClient>> Start(CancellationToken cancellation)
    {
        foreach (var name in ShapeWorkerCommand.CreateShape().Catalog.Namespaces)
        {
            cancellation.ThrowIfCancellationRequested();
            _workers.Add(new(connection, name));
        }
        Console.WriteLine($"Recovery cohort: {_workers.Count} workers, one namespace per worker (tenth-profile definitions).");
        return Task.FromResult<IReadOnlyList<IRecoveryClient>>(_workers);
    }
}
