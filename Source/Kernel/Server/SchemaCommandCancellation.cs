// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;

namespace Cratis.Chronicle.Server;

/// <summary>
/// Cancels a schema command on Ctrl+C (SIGINT), SIGTERM and SIGQUIT.
/// </summary>
/// <remarks>
/// A schema command runs without a host, so nothing else turns a container stop (SIGTERM) into cancellation.
/// Without this, the process is killed at the end of the grace period instead of ending its work and logging the outcome.
/// </remarks>
internal sealed class SchemaCommandCancellation : IDisposable
{
    static readonly PosixSignal[] _signals = [PosixSignal.SIGTERM, PosixSignal.SIGQUIT];

    readonly CancellationTokenSource _source = new();
    readonly List<PosixSignalRegistration> _registrations = [];

    SchemaCommandCancellation()
    {
    }

    /// <summary>
    /// Gets the token cancelled when a stop signal arrives.
    /// </summary>
    public CancellationToken Token => _source.Token;

    /// <summary>
    /// Registers the stop signals for the duration of a schema command.
    /// </summary>
    /// <returns>The registration, which unregisters the signals when disposed.</returns>
    public static SchemaCommandCancellation Register()
    {
        var cancellation = new SchemaCommandCancellation();
        Console.CancelKeyPress += cancellation.OnCancelKeyPress;
        foreach (var signal in _signals)
        {
            try
            {
                cancellation._registrations.Add(PosixSignalRegistration.Create(signal, cancellation.OnSignal));
            }
            catch (PlatformNotSupportedException)
            {
                // The signal does not exist on this platform; Ctrl+C still cancels.
            }
        }

        return cancellation;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Console.CancelKeyPress -= OnCancelKeyPress;
        foreach (var registration in _registrations)
        {
            registration.Dispose();
        }

        _source.Dispose();
    }

    /// <summary>
    /// Creates an instance without registering any signal, for invoking the handler directly.
    /// </summary>
    /// <returns>An unregistered instance.</returns>
    internal static SchemaCommandCancellation Unregistered() => new();

    /// <summary>
    /// Handles a stop signal by cancelling the command and suppressing the default termination.
    /// </summary>
    /// <param name="context">The signal context.</param>
    internal void OnSignal(PosixSignalContext context)
    {
        context.Cancel = true;
        _source.Cancel();
    }

    void OnCancelKeyPress(object? sender, ConsoleCancelEventArgs args)
    {
        args.Cancel = true;
        _source.Cancel();
    }
}
