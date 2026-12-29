// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Federation;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Server.for_FederationEnrollmentWorker.given;

/// <summary>
/// A worker of a kernel that has an enrollment code in the file it is configured with.
/// </summary>
public class a_worker_with_a_configured_code : Specification
{
    protected const string Code = "the-code";
    protected IFederationPeerEnrollment _enrollment;
    protected IFederationEnrolledIdentities _identities;
    protected string _codePath;
    internal FederationEnrollmentWorker _worker;

    void Establish()
    {
        _codePath = Path.Combine(Path.GetTempPath(), $"chronicle-code-{Guid.NewGuid():N}");
        File.WriteAllText(_codePath, Code);
        _enrollment = Substitute.For<IFederationPeerEnrollment>();
        _identities = Substitute.For<IFederationEnrolledIdentities>();
        var options = Options.Create(new ChronicleOptions { Federation = new() { Enrollment = new() { CodePath = _codePath } } });
        _worker = new(
            options,
            Substitute.For<IGrainFactory>(),
            new(Substitute.For<IFederationAuthorityKeys>(), options, TimeProvider.System),
            _enrollment,
            _identities,
            NullLogger<FederationEnrollmentWorker>.Instance);
    }

    void Destroy()
    {
        _worker.Dispose();
        File.Delete(_codePath);
    }

    /// <summary>
    /// Run the worker until it has reached a point, and let it finish what it was doing.
    /// </summary>
    /// <param name="reached">Completes when the worker has reached the point.</param>
    /// <returns>Awaitable task.</returns>
    protected async Task RunUntil(Task reached)
    {
        await _worker.StartAsync(CancellationToken.None);
        await reached.WaitAsync(TimeSpan.FromSeconds(30));
        await _worker.StopAsync(CancellationToken.None);
    }
}
