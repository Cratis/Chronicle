// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Registrations;

/// <summary>
/// Remembers which stages the kernel accepted during one connection's registration, so a retry sends only the rest.
/// </summary>
/// <remarks>
/// The progress belongs to one connection and one local revision of the artifacts. A reconnect starts over with every
/// stage pending, because the kernel behind the new connection may have lost what the previous one was told, and so
/// does a rediscovery, because the artifacts to send may have changed.
/// </remarks>
/// <param name="connection">Identifies the connection the stages were sent on.</param>
/// <param name="revision">Identifies the local revision of the artifacts that were sent.</param>
internal sealed class RegistrationProgress(object? connection, object? revision)
{
    readonly HashSet<RegistrationStage> _accepted = [];

    /// <summary>
    /// Check whether the progress was made on a given connection, with a given local revision of the artifacts.
    /// </summary>
    /// <param name="currentConnection">Identifies the connection to check for.</param>
    /// <param name="currentRevision">Identifies the local revision to check for.</param>
    /// <returns>True when a retry can continue from this progress; false when it has to start over.</returns>
    public bool IsFor(object? currentConnection, object? currentRevision) =>
        Equals(connection, currentConnection) && ReferenceEquals(revision, currentRevision);

    /// <summary>
    /// Send a stage, unless the kernel already accepted it.
    /// </summary>
    /// <param name="stage">The <see cref="RegistrationStage"/> to send.</param>
    /// <param name="register">Sends the stage.</param>
    /// <param name="concurrency">Bounds how many stages are being sent at the same time.</param>
    /// <returns>Awaitable task.</returns>
    public async Task Run(RegistrationStage stage, Func<Task> register, SemaphoreSlim concurrency)
    {
        lock (_accepted)
        {
            if (_accepted.Contains(stage))
            {
                return;
            }
        }

        await concurrency.WaitAsync();
        try
        {
            await register();
        }
        finally
        {
            concurrency.Release();
        }

        lock (_accepted)
        {
            _accepted.Add(stage);
        }
    }
}
