// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

package io.cratis.chronicle.contracts

import Cratis.Chronicle.Contracts.Compliance.ComplianceGrpc
import Cratis.Chronicle.Contracts.EventSources.EventSourcesGrpc
import Cratis.Chronicle.Contracts.EventStores.EventStoresGrpc
import Cratis.Chronicle.Contracts.EventTypes.EventTypesGrpc
import Cratis.Chronicle.Contracts.Events.Constraints.ConstraintsGrpc
import Cratis.Chronicle.Contracts.Host.ServerGrpc
import Cratis.Chronicle.Contracts.Observation.ObserversGrpc
import Cratis.Chronicle.Contracts.Occurrences.OccurrencesGrpc
import Cratis.Chronicle.Contracts.Projections.ProjectionsGrpc
import Cratis.Chronicle.Contracts.ReadModelExplorer.ReadModelExplorerGrpc
import Cratis.Chronicle.Contracts.ReadModels.ReadModelsGrpc
import Cratis.Chronicle.Contracts.Seeding.EventSeedingGrpc
import Cratis.Chronicle.Contracts.Sequences.EventSequencesGrpc
import io.grpc.CallOptions
import io.grpc.Channel
import io.grpc.ClientCall
import io.grpc.ClientInterceptor
import io.grpc.MethodDescriptor
import java.time.Duration

internal class CallDeadlineInterceptor(private val defaultDeadline: Duration) : ClientInterceptor {
    override fun <ReqT : Any?, RespT : Any?> interceptCall(
        method: MethodDescriptor<ReqT, RespT>,
        callOptions: CallOptions,
        next: Channel,
    ): ClientCall<ReqT, RespT> {
        val options = when {
            method.type != MethodDescriptor.MethodType.UNARY -> callOptions
            callOptions.deadline != null -> callOptions
            method.fullMethodName in exemptMethodNames -> callOptions
            else -> callOptions.withDeadlineAfter(defaultDeadline)
        }
        return next.newCall(method, options)
    }

    private companion object {
        // Mirrors Source/Clients/Connections/LongRunningCalls.cs, using gRPC-Java names (no leading slash).
        val exemptMethodNames = setOf(
            ObserversGrpc.getWaitForCompletionMethod().fullMethodName,
            ServerGrpc.getResetKernelStateMethod().fullMethodName,
            EventTypesGrpc.getRegisterEventTypesMethod().fullMethodName,
            EventTypesGrpc.getRegisterSingleEventTypeMethod().fullMethodName,
            ReadModelsGrpc.getRegisterManyMethod().fullMethodName,
            ReadModelsGrpc.getRegisterSingleMethod().fullMethodName,
            ProjectionsGrpc.getRegisterMethod().fullMethodName,
            ConstraintsGrpc.getRegisterMethod().fullMethodName,
            EventSourcesGrpc.getRegisterEventSourcesMethod().fullMethodName,
            EventStoresGrpc.getRegisterDeploymentMethod().fullMethodName,
            OccurrencesGrpc.getRegisterTriggersMethod().fullMethodName,
            EventSeedingGrpc.getSeedEventsMethod().fullMethodName,
            ReadModelsGrpc.getGetInstanceByKeyMethod().fullMethodName,
            ReadModelsGrpc.getGetAllInstancesMethod().fullMethodName,
            ReadModelExplorerGrpc.getAllSnapshotsForReadModelMethod().fullMethodName,
            EventSequencesGrpc.getFromSequenceNumberMethod().fullMethodName,
            EventSequencesGrpc.getFromSequenceNumberWithErasedPropertiesMethod().fullMethodName,
            EventSequencesGrpc.getForEventSourceIdAndEventTypesMethod().fullMethodName,
            EventSequencesGrpc.getClosedStreamsMethod().fullMethodName,
            ComplianceGrpc.getDeleteEncryptionKeyMethod().fullMethodName,
            ComplianceGrpc.getDeleteEncryptionKeyWithCoverageMethod().fullMethodName,
        )
    }
}
