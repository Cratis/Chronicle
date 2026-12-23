// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text;
using Docker.DotNet;
using Docker.DotNet.Models;
using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;

namespace Cratis.Chronicle.Integration;

/// <summary>
/// Reads fresh Docker exit state and bounded logs before a failed container is removed.
/// </summary>
public static class DockerContainerEvidence
{
    /// <summary>
    /// Inspects Docker rather than relying on Testcontainers' cached state.
    /// </summary>
    /// <param name="container">The container to inspect.</param>
    /// <param name="cancellationToken">The evidence collection deadline.</param>
    /// <returns>The exit state, or null if the container has not exited.</returns>
    public static async Task<ContainerExit?> Inspect(IContainer container, CancellationToken cancellationToken)
    {
        using var client = TestcontainersSettings.OS.DockerEndpointAuthConfig.GetDockerClientBuilder(Guid.NewGuid()).Build();
        var response = await client.Containers.InspectContainerAsync(container.Id, cancellationToken);
        if (response.State is { Running: false } state &&
            (string.Equals(state.Status, "exited", StringComparison.Ordinal) || string.Equals(state.Status, "dead", StringComparison.Ordinal)))
        {
            return new(state.ExitCode, state.OOMKilled, state.Error);
        }

        return null;
    }

    /// <summary>
    /// Reads the newest bytes of the requested log tail without reporting a clipped line as complete.
    /// </summary>
    /// <param name="container">The container whose logs to read.</param>
    /// <param name="lines">The maximum number of log lines requested.</param>
    /// <param name="maximumBytes">The maximum number of bytes to capture.</param>
    /// <param name="cancellationToken">The evidence collection deadline.</param>
    /// <returns>The captured UTF-8 log tail.</returns>
    public static async Task<string> ReadTail(IContainer container, int lines, int maximumBytes, CancellationToken cancellationToken)
    {
        using var client = TestcontainersSettings.OS.DockerEndpointAuthConfig.GetDockerClientBuilder(Guid.NewGuid()).Build();
        using var stream = await client.Containers.GetContainerLogsAsync(
            container.Id,
            new ContainerLogsParameters { ShowStdout = true, ShowStderr = true, Tail = lines.ToString(CultureInfo.InvariantCulture), Follow = false },
            cancellationToken);
        return await ReadTail(stream, maximumBytes, cancellationToken);
    }

    internal static async Task<string> ReadTail(MultiplexedStream stream, int maximumBytes, CancellationToken cancellationToken)
    {
        if (maximumBytes == 0)
        {
            return string.Empty;
        }

        // Keep one preceding byte to tell whether the retained tail starts partway through a line.
        var bytes = new byte[maximumBytes + 1];
        var next = 0;
        var full = false;
        while (true)
        {
            var result = await stream.ReadOutputAsync(bytes, next, bytes.Length - next, cancellationToken);
            if (result.EOF)
            {
                break;
            }

            next += result.Count;
            if (next == bytes.Length)
            {
                next = 0;
                full = true;
            }
        }

        return full ? DecodeTruncatedTail(bytes, next) : Encoding.UTF8.GetString(bytes, 0, next);
    }

    static string DecodeTruncatedTail(byte[] bytes, int next)
    {
        // Rotate the ring into chronological order before decoding, so a UTF-8 character can cross the wrap.
        if (next != 0)
        {
            Array.Reverse(bytes, 0, next);
            Array.Reverse(bytes, next, bytes.Length - next);
            Array.Reverse(bytes);
        }

        if (bytes[0] == (byte)'\n')
        {
            return Encoding.UTF8.GetString(bytes, 1, bytes.Length - 1);
        }

        var endOfPartialLine = Array.IndexOf(bytes, (byte)'\n', 1);
        if (endOfPartialLine >= 0 && endOfPartialLine < bytes.Length - 1)
        {
            var nextLine = endOfPartialLine + 1;
            return Encoding.UTF8.GetString(bytes, nextLine, bytes.Length - nextLine);
        }

        // Preserve the suffix of a single overlong line, without its terminator, so it is not mistaken for a complete line.
        var end = endOfPartialLine < 0 ? bytes.Length : endOfPartialLine;
        var start = FindUtf8Start(bytes, end);
        return Encoding.UTF8.GetString(bytes, start, end - start);
    }

    static int FindUtf8Start(byte[] bytes, int end)
    {
        var start = 1;
        while (start < end && (bytes[start] & 0b1100_0000) == 0b1000_0000)
        {
            start++;
        }
        return start;
    }
}
