// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_ReplicaSetMongoDBFixture.when_running_startup_command.given;

/// <summary>
/// Runs the startup command with shell functions in place of the MongoDB programs.
/// </summary>
public static class a_startup_command
{
    public static async Task<(int ExitCode, string Stderr)> Run(string programs)
    {
        // Exercise the actual /bin/sh command without starting mongod or requiring Docker.
        var command = programs + ReplicaSetMongoDBFixture.StartupCommand;
        var start = new ProcessStartInfo("/bin/sh") { RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add("-c");
        start.ArgumentList.Add(command);
        using var process = Process.Start(start)!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        return (process.ExitCode, await process.StandardError.ReadToEndAsync());
    }
}
