// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Docker.DotNet;

namespace Cratis.Chronicle.Integration.for_ContainerStartup;

public class when_the_container_logs_exceed_the_byte_limit
{
    [Theory]
    [InlineData("x\n", "")]
    [InlineData("🧪", "")]
    [InlineData("🧪", "\n")]
    public async Task should_retain_the_newest_output_without_a_clipped_prefix(string boundary, string terminator)
    {
        const int maximumBytes = 2 * 1024 * 1024;
        const string lateMarker = "late diagnostic 🧪";
        var recent = new string('r', maximumBytes - Encoding.UTF8.GetByteCount(lateMarker) - terminator.Length - 2) + lateMarker;
        var payload = Encoding.UTF8.GetBytes($"earlier diagnostic\n{new string('x', maximumBytes)}{boundary}{recent}{terminator}");
        using var stream = new MultiplexedStream(new MemoryStream(payload), multiplexed: false);

        var tail = await DockerContainerEvidence.ReadTail(stream, maximumBytes, TestContext.Current.CancellationToken);

        tail.ShouldEqual(recent);
    }
}
