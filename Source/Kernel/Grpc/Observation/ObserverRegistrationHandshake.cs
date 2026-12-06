// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Registrations.Telemetry;
using Grpc.Core;

namespace Cratis.Chronicle.Services.Observation;

/// <summary>Coordinates an observer stream's registration result and its telemetry.</summary>
/// <typeparam name="TRegistration">The stream's registration message.</typeparam>
/// <param name="telemetry">The optional registration metrics recorder.</param>
/// <param name="kind">The observer registration kind.</param>
internal readonly struct ObserverRegistrationHandshake<TRegistration>(IRegistrationTelemetry? telemetry, RegistrationKind kind)
{
    readonly RegistrationTelemetry.StreamHandshake? _metrics = telemetry is null ? null : new(telemetry, kind);

    /// <summary>Gets the completion source to which the store guard supplies its decision.</summary>
    internal TaskCompletionSource<TRegistration> Source { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Gets the registration message once verification succeeds.</summary>
    internal Task<TRegistration> Task => Source.Task;

    /// <summary>Records receipt of the first registration message.</summary>
    internal void Receive() => _metrics?.Receive();

    /// <summary>Records a terminal outcome if the handshake is still underway.</summary>
    /// <param name="outcome">The registration outcome.</param>
    internal void Complete(KernelRegistrationOutcome outcome) => _metrics?.Complete(outcome);

    /// <summary>Fails verification and records the outcome if this was the first decision.</summary>
    /// <param name="error">The original verification error.</param>
    /// <param name="outcome">The outcome to record.</param>
    internal void FailVerification(Exception error, KernelRegistrationOutcome outcome)
    {
        if (Source.TrySetException(error))
        {
            Complete(outcome);
        }
    }

    /// <summary>Cancels verification and records cancellation if this was the first decision.</summary>
    /// <param name="cancellationToken">The stream's cancellation token.</param>
    internal void CancelVerification(CancellationToken cancellationToken)
    {
        if (Source.TrySetCanceled(cancellationToken))
        {
            Complete(KernelRegistrationOutcome.Cancelled);
        }
    }

    /// <summary>Records a failure that the store guard set on the completion source.</summary>
    internal void RecordGuardFailure()
    {
        if (Task.Exception?.InnerException is { } error)
        {
            Complete(error is RpcException { StatusCode: StatusCode.PermissionDenied }
                ? KernelRegistrationOutcome.Refused
                : KernelRegistrationOutcome.Failed);
        }
    }

    /// <summary>Records the stream's error only if it preceded handshake completion.</summary>
    /// <param name="error">The original stream error.</param>
    internal void RecordStreamFailure(Exception error) => Complete(error is RpcException { StatusCode: StatusCode.PermissionDenied or StatusCode.InvalidArgument }
        ? KernelRegistrationOutcome.Refused
        : KernelRegistrationOutcome.Failed);

    /// <summary>Records disposal of a stream that has not finished registering.</summary>
    internal void RecordStreamDisposal()
    {
        // A fault can reach the stream before its verification path records the outcome.
        if (!Task.IsFaulted)
        {
            Complete(KernelRegistrationOutcome.Cancelled);
        }
    }

    /// <summary>Measures the initial wait for a registration permit.</summary>
    /// <param name="gate">The registration admission gate.</param>
    /// <param name="cancellationToken">The stream's cancellation token.</param>
    /// <returns>The acquired lease.</returns>
    internal async Task<ObserverRegistrationGateLease> Admit(IObserverRegistrationGate gate, CancellationToken cancellationToken)
    {
        using var admitting = EnterPhase(RegistrationTelemetry.PhaseName.Admitting);
        return await ObserverRegistrationGateLease.Enter(gate, cancellationToken);
    }

    /// <summary>Starts timing a registration phase.</summary>
    /// <param name="phase">The phase being entered.</param>
    /// <returns>The scope that records the elapsed time.</returns>
    internal RegistrationTelemetry.PhaseScope EnterPhase(RegistrationTelemetry.PhaseName phase) => RegistrationTelemetry.StartPhase(telemetry, kind, phase);
}
