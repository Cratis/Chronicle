// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <summary>
/// Represents a bounded number of attempts to drop a specification database.
/// </summary>
/// <param name="classify">Decides how an attempt failed.</param>
/// <param name="exists">Checks whether the database still exists.</param>
/// <param name="describeBlockers">Describes what the server reports as using the database.</param>
internal sealed class DatabaseDrop(Func<Exception, DatabaseDropFailure> classify, Func<Task<bool>> exists, Func<Task<string>> describeBlockers)
{
    static readonly TimeSpan _pause = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// Runs the attempts in order until the database is dropped.
    /// </summary>
    /// <param name="name">The name of the database.</param>
    /// <param name="attempts">The attempts to make.</param>
    /// <param name="cancellationToken">The token that stops further attempts.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="SpecDatabaseNotDropped">Thrown when no attempt dropped the database.</exception>
    public async Task Run(string name, IReadOnlyList<Func<Task>> attempts, CancellationToken cancellationToken = default)
    {
        var timedOut = false;
        for (var attempt = 0; attempt < attempts.Count; attempt++)
        {
            try
            {
                await attempts[attempt]();
                return;
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested && (timedOut || classify(ex) != DatabaseDropFailure.Permanent))
            {
                timedOut |= classify(ex) == DatabaseDropFailure.TimedOut;

                // The server keeps running a drop the client gave up on, so the database can disappear during any later attempt.
                // Without a timeout a missing database remains a failure.
                if (timedOut && !await StillExists())
                {
                    return;
                }

                if (attempt == attempts.Count - 1)
                {
                    throw new SpecDatabaseNotDropped(name, await Blockers(), ex);
                }
            }

            // Sessions that were closed may still be rolling back.
            await Task.Delay(_pause, cancellationToken);
        }
    }

    async Task<bool> StillExists()
    {
        try
        {
            return await exists();
        }
        catch (Exception)
        {
            // The server did not answer, so nothing shows that the database is gone.
            return true;
        }
    }

    async Task<string> Blockers()
    {
        try
        {
            var blockers = await describeBlockers();
            return string.IsNullOrWhiteSpace(blockers) ? "nothing the server reports" : blockers;
        }
        catch (Exception ex)
        {
            return $"unknown, the server did not answer ({ex.GetType().Name})";
        }
    }
}
