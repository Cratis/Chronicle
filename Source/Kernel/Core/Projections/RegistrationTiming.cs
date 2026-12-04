// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Measures how long each phase of one projection registration took, so a slow registration can be told apart
/// from a queued one when it times out for the caller.
/// </summary>
/// <param name="clock">The <see cref="TimeProvider"/> to measure with.</param>
/// <param name="collectPhases">Whether entered phases should be measured for telemetry.</param>
sealed class RegistrationTiming(TimeProvider clock, bool collectPhases = false)
{
    readonly DateTimeOffset _started = clock.GetUtcNow();
    readonly Dictionary<RegistrationPhase, TimeSpan> _phases = [];
    readonly List<(RegistrationPhase Phase, TimeSpan Elapsed)>? _enteredPhases = collectPhases ? [] : null;
    RegistrationPhase? _activePhase;
    long _phaseStarted;
    DateTimeOffset _lastMark = clock.GetUtcNow();

    /// <summary>Gets or sets the number of definitions submitted.</summary>
    public int Definitions { get; set; }

    /// <summary>Gets or sets the number of definitions that needed work.</summary>
    public int Changed { get; set; }

    /// <summary>Gets or sets the number of subscriptions left to the background repair.</summary>
    public int Skipped { get; set; }

    /// <summary>Gets the total time taken.</summary>
    public TimeSpan Total { get; private set; }

    /// <summary>Gets the time spent detecting what changed.</summary>
    public TimeSpan Detecting => Phase(RegistrationPhase.Detecting);

    /// <summary>Gets the time spent registering with the engine.</summary>
    public TimeSpan Engine => Phase(RegistrationPhase.Engine);

    /// <summary>Gets the time spent subscribing.</summary>
    public TimeSpan Subscribing => Phase(RegistrationPhase.Subscribing);

    /// <summary>Gets the time spent retiring unregistered projections.</summary>
    public TimeSpan Retiring => Phase(RegistrationPhase.Retiring);

    /// <summary>Gets the elapsed times of phases that actually ran.</summary>
    public IEnumerable<(RegistrationPhase Phase, TimeSpan Elapsed)> EnteredPhases => _enteredPhases ?? [];

    /// <summary>Starts measuring an entered phase separately from the log's mark intervals.</summary>
    /// <param name="phase">The phase that is starting.</param>
    public void Enter(RegistrationPhase phase)
    {
        if (_enteredPhases is not null)
        {
            _activePhase = phase;
            _phaseStarted = clock.GetTimestamp();
        }
    }

    /// <summary>
    /// Attributes the time since the previous mark to a phase.
    /// </summary>
    /// <param name="phase">The phase that just finished.</param>
    public void Mark(RegistrationPhase phase)
    {
        var now = clock.GetUtcNow();
        _phases[phase] = now - _lastMark;
        _lastMark = now;
        CompleteEnteredPhase();
    }

    /// <summary>
    /// Records the total time taken.
    /// </summary>
    public void Complete()
    {
        Total = clock.GetUtcNow() - _started;
        CompleteEnteredPhase();
    }

    void CompleteEnteredPhase()
    {
        if (_activePhase is not { } phase)
        {
            return;
        }

        var elapsed = clock.GetElapsedTime(_phaseStarted);
        _enteredPhases!.Add((phase, elapsed));
        _activePhase = null;
    }

    TimeSpan Phase(RegistrationPhase phase) => _phases.GetValueOrDefault(phase);
}
