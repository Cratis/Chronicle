// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Text.Json;
using System.Threading.Channels;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Owns a shape-worker process and adapts its session updates and marker responses to the recovery rig.
/// </summary>
internal sealed class ShapeWorkerProcess : IRecoveryClient, IAsyncDisposable
{
    readonly Process _process;
    readonly Channel<ShapeWorkerMessage> _responses = Channel.CreateUnbounded<ShapeWorkerMessage>();
    readonly Task _output;
    ShapeClientState _state = new(Guid.Empty, string.Empty, 0, 0, false);

    /// <summary>
    /// Starts one worker assigned to a single namespace for the lifetime of a case.
    /// </summary>
    /// <param name="connection">The two-kernel connection.</param>
    /// <param name="namespace">The worker's assigned namespace.</param>
    internal ShapeWorkerProcess(string connection, string @namespace)
    {
        Namespaces = [@namespace];
        var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true };
        foreach (var argument in new[] { typeof(ShapeWorkerProcess).Assembly.Location, ShapeWorkerCommand.Verb, connection, @namespace })
        {
            start.ArgumentList.Add(argument);
        }
        _process = Process.Start(start) ?? throw new RecoveryWorkerFailed("Could not start a recovery worker.");
        _output = Receive();
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> Namespaces { get; }

    /// <inheritdoc/>
    public ShapeClientState State => _output.IsCompleted ? throw Exited() : Volatile.Read(ref _state);

    /// <inheritdoc/>
    public Task<ShapeMarker?> AppendMarker(string @namespace, CancellationToken cancellation) =>
        Request(new(Guid.NewGuid(), @namespace, null), cancellation);

    /// <inheritdoc/>
    public async Task<bool> ReadMarker(ShapeMarker marker, CancellationToken cancellation) =>
        await Request(new(Guid.NewGuid(), marker.Namespace, marker), cancellation) == marker;

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        try
        {
            if (!_process.HasExited) _process.Kill(entireProcessTree: true);
            await Task.WhenAll(_process.WaitForExitAsync(), _output).WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            _process.Dispose();
        }
    }

    async Task<ShapeMarker?> Request(ShapeWorkerRequest request, CancellationToken cancellation)
    {
        // Each worker has only one namespace; the fence sends one request at a time to that worker.
        await _process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(request).AsMemory(), cancellation);
        await _process.StandardInput.FlushAsync(cancellation);
        while (await _responses.Reader.WaitToReadAsync(cancellation))
        {
            if (_responses.Reader.TryRead(out var response) && response.RequestId == request.Id) return response.Marker;
        }
        throw Exited();
    }

    async Task Receive()
    {
        try
        {
            while (await _process.StandardOutput.ReadLineAsync() is { } line)
            {
                var message = JsonSerializer.Deserialize<ShapeWorkerMessage>(line)
                    ?? throw new RecoveryWorkerFailed("The recovery worker sent an empty message.");
                if (message.State is { } state) Volatile.Write(ref _state, state);
                else _responses.Writer.TryWrite(message);
            }
        }
        finally
        {
            _responses.Writer.TryComplete();
        }
    }

    RecoveryWorkerFailed Exited() => new($"The recovery worker for {Namespaces[0]} closed its output before scoring completed.");
}
