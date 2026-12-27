// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Observation.for_ObserverStartPacer.given;

namespace Cratis.Chronicle.Discovery.for_ArtifactIdentityDriftDetector.when_detecting.given;

public class a_detector_losing_its_connection : a_detector
{
    protected static readonly TimeSpan _specTimeout = TimeSpan.FromSeconds(10);

    protected readonly StartClock _clock = new();
    protected IChronicleServicesAccessor _connection;
    protected int _lostOnAcquisition = 1;
    int _acquisitions;

    void Establish()
    {
        var services = _services.Services;
        _connection = (IChronicleServicesAccessor)Substitute.For([typeof(IChronicleServicesAccessor), typeof(IGetServicesAsynchronously)], []);
        _connection.Services.Returns(services);
#pragma warning disable CA2012 // Configuring the substitute; the ValueTask is the stubbed call, not an operation to await
        ((IGetServicesAsynchronously)_connection)
            .GetServices(Arg.Any<CancellationToken>())
            .Returns(call => ++_acquisitions == _lostOnAcquisition
                ? new ValueTask<IServices>(ConnectUntilCancelled(call.Arg<CancellationToken>()))
                : ValueTask.FromResult(services));
#pragma warning restore CA2012
        _detector = new(_connection, "Testing", "default", Substitute.For<Events.IEventTypes>(), _logger, _clock);
    }

    protected async Task DetectUntilTheDeadline()
    {
        var detecting = _detector.Detect(_current);
        _clock.Advance(TimeSpan.FromSeconds(5));
        _result = await detecting.WaitAsync(_specTimeout, TimeProvider.System);
    }

    static async Task<IServices> ConnectUntilCancelled(CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, TimeProvider.System, cancellationToken);
        throw new KernelUnavailable();
    }
}
