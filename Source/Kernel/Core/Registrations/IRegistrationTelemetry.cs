// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Registrations.Telemetry;

namespace Cratis.Chronicle.Registrations;

/// <summary>Records kernel registration submissions, answers and elapsed time.</summary>
public interface IRegistrationTelemetry
{
    /// <summary>Records one submission and its definition count, including empty submissions.</summary>
    /// <param name="kind">The registration kind.</param>
    /// <param name="definitions">The number of definitions submitted.</param>
    void Received(RegistrationKind kind, int definitions);

    /// <summary>Records one answer to a client submission.</summary>
    /// <param name="kind">The registration kind.</param>
    /// <param name="outcome">The answer.</param>
    void Outcome(RegistrationKind kind, KernelRegistrationOutcome outcome);

    /// <summary>Records a persisted terminal outcome of a previously accepted submission.</summary>
    /// <param name="kind">The registration kind.</param>
    /// <param name="applied">Whether the deferred operation succeeded.</param>
    void DeferredCompletion(RegistrationKind kind, bool applied);

    /// <summary>Records the elapsed time to answer a submission.</summary>
    /// <param name="kind">The registration kind.</param>
    /// <param name="elapsed">The elapsed time.</param>
    void Duration(RegistrationKind kind, TimeSpan elapsed);

    /// <summary>Records the time spent in an entered phase.</summary>
    /// <param name="kind">The registration kind.</param>
    /// <param name="phase">The phase that was entered.</param>
    /// <param name="elapsed">The elapsed time.</param>
    void Phase(RegistrationKind kind, RegistrationTelemetry.PhaseName phase, TimeSpan elapsed);
}
