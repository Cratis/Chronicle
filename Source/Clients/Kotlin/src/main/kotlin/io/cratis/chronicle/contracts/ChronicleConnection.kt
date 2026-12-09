// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

package io.cratis.chronicle.contracts

import Cratis.Chronicle.Contracts.Clients.ConnectionServiceGrpcKt
import Cratis.Chronicle.Contracts.EventStores.EventStoresGrpcKt
import Cratis.Chronicle.Contracts.Events.Constraints.ConstraintsGrpcKt
import Cratis.Chronicle.Contracts.EventTypes.EventTypesGrpcKt
import Cratis.Chronicle.Contracts.Host.ServerGrpcKt
import Cratis.Chronicle.Contracts.Identities.IdentitiesGrpcKt
import Cratis.Chronicle.Contracts.Jobs.JobsGrpcKt
import Cratis.Chronicle.Contracts.Namespaces.NamespacesGrpcKt
import Cratis.Chronicle.Contracts.Observation.FailedPartitionsGrpcKt
import Cratis.Chronicle.Contracts.Observation.ObserversGrpcKt
import Cratis.Chronicle.Contracts.Observation.Reactors.ReactorsGrpcKt
import Cratis.Chronicle.Contracts.Observation.Reducers.ReducersGrpcKt
import Cratis.Chronicle.Contracts.Projections.ProjectionsGrpcKt
import Cratis.Chronicle.Contracts.ReadModels.ReadModelsGrpcKt
import Cratis.Chronicle.Contracts.Recommendations.RecommendationsGrpcKt
import Cratis.Chronicle.Contracts.Seeding.EventSeedingGrpcKt
import Cratis.Chronicle.Contracts.Sequences.EventSequencesGrpcKt
import io.grpc.CallOptions
import io.grpc.Channel
import io.grpc.ClientCall
import io.grpc.ClientInterceptor
import io.grpc.ClientInterceptors
import io.grpc.ConnectivityState
import io.grpc.ForwardingClientCall
import io.grpc.ForwardingClientCallListener
import io.grpc.ManagedChannel
import io.grpc.ManagedChannelBuilder
import io.grpc.Metadata
import io.grpc.MethodDescriptor
import io.grpc.Status
import io.grpc.kotlin.AbstractCoroutineStub
import java.net.URI
import java.time.Duration
import java.util.concurrent.TimeUnit
import kotlin.coroutines.resume
import kotlin.time.toKotlinDuration
import kotlinx.coroutines.suspendCancellableCoroutine
import kotlinx.coroutines.withTimeoutOrNull

data class ChronicleConnectionOptions(
    val connectionString: ChronicleConnectionString? = null,
    val serverAddress: String? = null,
    val connectTimeout: Duration = Duration.ofSeconds(10),
    val maxReceiveMessageSize: Int? = null,
    val maxSendMessageSize: Int? = null,
    val authority: String? = null,
    val managementPort: Int = 8080,
    /** Time without inbound traffic before sending an HTTP/2 keepalive ping. Must be positive; defaults to 60 seconds. */
    val keepAliveTime: Duration = Duration.ofSeconds(60),
    /** Time to wait for a keepalive ping acknowledgment. Must be positive; defaults to 30 seconds. */
    val keepAliveTimeout: Duration = Duration.ofSeconds(30),
    /** Whether to send keepalive pings with no RPCs in flight. Defaults to `true`. */
    val keepAliveWithoutCalls: Boolean = true,
    /** Deadline for ordinary unary RPCs without a caller deadline. Defaults to 60 seconds; [Duration.ZERO] disables it. */
    val defaultCallDeadline: Duration = Duration.ofSeconds(60),
) {
    init {
        require(!defaultCallDeadline.isNegative) { "defaultCallDeadline must not be negative" }
    }
}

data class ChronicleServices(
    val eventStores: EventStoresGrpcKt.EventStoresCoroutineStub,
    val namespaces: NamespacesGrpcKt.NamespacesCoroutineStub,
    val recommendations: RecommendationsGrpcKt.RecommendationsCoroutineStub,
    val identities: IdentitiesGrpcKt.IdentitiesCoroutineStub,
    val eventSequences: EventSequencesGrpcKt.EventSequencesCoroutineStub,
    val eventTypes: EventTypesGrpcKt.EventTypesCoroutineStub,
    val constraints: ConstraintsGrpcKt.ConstraintsCoroutineStub,
    val observers: ObserversGrpcKt.ObserversCoroutineStub,
    val failedPartitions: FailedPartitionsGrpcKt.FailedPartitionsCoroutineStub,
    val reactors: ReactorsGrpcKt.ReactorsCoroutineStub,
    val reducers: ReducersGrpcKt.ReducersCoroutineStub,
    val projections: ProjectionsGrpcKt.ProjectionsCoroutineStub,
    val readModels: ReadModelsGrpcKt.ReadModelsCoroutineStub,
    val jobs: JobsGrpcKt.JobsCoroutineStub,
    val eventSeeding: EventSeedingGrpcKt.EventSeedingCoroutineStub,
    val server: ServerGrpcKt.ServerCoroutineStub,
)

class ChronicleConnection internal constructor(
    options: ChronicleConnectionOptions,
    channelBuilder: ManagedChannelBuilder<*>?,
) : AutoCloseable {
    @JvmOverloads
    constructor(options: ChronicleConnectionOptions = ChronicleConnectionOptions()) : this(options, null)

    val connectionString: ChronicleConnectionString

    val services: ChronicleServices

    val connectionService: ConnectionServiceGrpcKt.ConnectionServiceCoroutineStub

    /**
     * `true` only when the gRPC channel is READY; CONNECTING, TRANSIENT_FAILURE, IDLE, and SHUTDOWN all return `false`.
     * gRPC manages reconnection itself, so this value can change without calling [connect].
     */
    val isConnected: Boolean
        get() = channel.getState(false) == ConnectivityState.READY

    private val channel: ManagedChannel
    private val authTokenProvider: TokenProvider
    private val connectTimeout = options.connectTimeout

    init {
        connectionString = when {
            options.connectionString != null -> options.connectionString
            !options.serverAddress.isNullOrBlank() -> ChronicleConnectionString("chronicle://${options.serverAddress}")
            else -> ChronicleConnectionString.Default
        }

        authTokenProvider = createTokenProvider(options)

        val builder = channelBuilder ?: ManagedChannelBuilder
            .forAddress(connectionString.serverAddress.host, connectionString.serverAddress.port)

        if (connectionString.disableTls) {
            builder.usePlaintext()
        } else {
            builder.useTransportSecurity()
        }

        options.maxReceiveMessageSize?.let { builder.maxInboundMessageSize(it) }
        builder.keepAliveTime(options.keepAliveTime.toNanos(), TimeUnit.NANOSECONDS)
        builder.keepAliveTimeout(options.keepAliveTimeout.toNanos(), TimeUnit.NANOSECONDS)
        builder.keepAliveWithoutCalls(options.keepAliveWithoutCalls)

        channel = builder.build()

        val interceptedChannel = ClientInterceptors.intercept(
            channel,
            listOfNotNull(
                authenticationInterceptor(),
                options.maxSendMessageSize?.let(::OutboundMessageSizeInterceptor),
                // gRPC invokes the last interceptor first so authentication sees the original call budget.
                options.defaultCallDeadline.takeUnless { it.isZero }?.let(::CallDeadlineInterceptor),
            ),
        )
        connectionService = ConnectionServiceGrpcKt.ConnectionServiceCoroutineStub(interceptedChannel)
        services = ChronicleServices(
            eventStores = EventStoresGrpcKt.EventStoresCoroutineStub(interceptedChannel),
            namespaces = NamespacesGrpcKt.NamespacesCoroutineStub(interceptedChannel),
            recommendations = RecommendationsGrpcKt.RecommendationsCoroutineStub(interceptedChannel),
            identities = IdentitiesGrpcKt.IdentitiesCoroutineStub(interceptedChannel),
            eventSequences = EventSequencesGrpcKt.EventSequencesCoroutineStub(interceptedChannel),
            eventTypes = EventTypesGrpcKt.EventTypesCoroutineStub(interceptedChannel),
            constraints = ConstraintsGrpcKt.ConstraintsCoroutineStub(interceptedChannel),
            observers = ObserversGrpcKt.ObserversCoroutineStub(interceptedChannel),
            failedPartitions = FailedPartitionsGrpcKt.FailedPartitionsCoroutineStub(interceptedChannel),
            reactors = ReactorsGrpcKt.ReactorsCoroutineStub(interceptedChannel),
            reducers = ReducersGrpcKt.ReducersCoroutineStub(interceptedChannel),
            projections = ProjectionsGrpcKt.ProjectionsCoroutineStub(interceptedChannel),
            readModels = ReadModelsGrpcKt.ReadModelsCoroutineStub(interceptedChannel),
            jobs = JobsGrpcKt.JobsCoroutineStub(interceptedChannel),
            eventSeeding = EventSeedingGrpcKt.EventSeedingCoroutineStub(interceptedChannel),
            server = ServerGrpcKt.ServerCoroutineStub(interceptedChannel),
        )
    }

    /**
     * Waits for the channel to become READY, using [ChronicleConnectionOptions.connectTimeout] by default.
     * @throws IllegalStateException if the timeout elapses before the channel is ready.
     */
    suspend fun connect(timeout: Duration = connectTimeout) {
        if (isConnected) {
            return
        }

        var state = channel.getState(true)
        val connected = withTimeoutOrNull(timeout.toKotlinDuration()) {
            while (state != ConnectivityState.READY) {
                suspendCancellableCoroutine { continuation ->
                    // gRPC listeners are one-shot and cannot be unregistered on cancellation.
                    channel.notifyWhenStateChanged(state) {
                        if (continuation.isActive) {
                            continuation.resume(Unit)
                        }
                    }
                }

                state = channel.getState(false)
            }
        }
        if (connected == null) {
            throw IllegalStateException("Connection timed out before reaching READY state. Last state: $state")
        }
    }

    fun disconnect(gracePeriod: Duration = Duration.ofSeconds(2)) {
        channel.shutdown()
        channel.awaitTermination(gracePeriod.toMillis(), TimeUnit.MILLISECONDS)
    }

    override fun close() {
        disconnect()
    }

    private fun authenticationInterceptor(): ClientInterceptor? {
        val apiKey = connectionString.apiKey
        val hasClientCredentials = try {
            connectionString.authenticationMode == AuthenticationMode.ClientCredentials
        } catch (_: Exception) {
            false
        }

        if (!hasClientCredentials && apiKey.isNullOrBlank()) {
            return null
        }

        return AuthenticationInterceptor(authTokenProvider, apiKey)
    }

    private fun createTokenProvider(options: ChronicleConnectionOptions): TokenProvider {
        val authMode = try {
            connectionString.authenticationMode
        } catch (_: Exception) {
            return NoOpTokenProvider()
        }

        if (authMode != AuthenticationMode.ClientCredentials) {
            return NoOpTokenProvider()
        }

        val clientId = connectionString.username ?: return NoOpTokenProvider()
        val clientSecret = connectionString.password ?: return NoOpTokenProvider()

        val tokenEndpoint = resolveTokenEndpoint(options)
        return OAuthTokenProvider(tokenEndpoint, clientId, clientSecret)
    }

    private fun resolveTokenEndpoint(options: ChronicleConnectionOptions): URI {
        val authorityUri = options.authority?.let { URI(it) }
        val host = authorityUri?.host ?: connectionString.serverAddress.host
        val port = if (authorityUri != null && authorityUri.port != -1) authorityUri.port else options.managementPort
        val scheme = when {
            authorityUri?.scheme != null -> authorityUri.scheme
            connectionString.disableTls -> "http"
            else -> "https"
        }
        return URI("$scheme://$host:$port/connect/token")
    }
}

private class OutboundMessageSizeInterceptor(private val maxMessageSize: Int) : ClientInterceptor {
    override fun <ReqT : Any?, RespT : Any?> interceptCall(
        method: MethodDescriptor<ReqT, RespT>,
        callOptions: CallOptions,
        next: Channel,
    ): ClientCall<ReqT, RespT> = next.newCall(method, callOptions.withMaxOutboundMessageSize(maxMessageSize))
}

internal class AuthenticationInterceptor(
    private val authTokenProvider: TokenProvider,
    private val apiKey: String?,
) : ClientInterceptor {
    private val authorizationKey = Metadata.Key.of("authorization", Metadata.ASCII_STRING_MARSHALLER)
    private val apiKeyKey = Metadata.Key.of("api-key", Metadata.ASCII_STRING_MARSHALLER)

    override fun <ReqT : Any?, RespT : Any?> interceptCall(
        method: MethodDescriptor<ReqT, RespT>,
        callOptions: CallOptions,
        next: Channel,
    ): ClientCall<ReqT, RespT> {
        val delegate = next.newCall(method, callOptions)
        return object : ForwardingClientCall.SimpleForwardingClientCall<ReqT, RespT>(delegate) {
            override fun start(responseListener: Listener<RespT>, headers: Metadata) {
                val token = try {
                    authTokenProvider.getAccessToken()
                } catch (_: Exception) {
                    null
                }

                when {
                    !token.isNullOrBlank() -> headers.put(authorizationKey, "Bearer $token")
                    !apiKey.isNullOrBlank() -> headers.put(apiKeyKey, apiKey)
                }

                val oauthProvider = authTokenProvider as? OAuthTokenProvider
                val listener = if (oauthProvider == null || token.isNullOrBlank()) {
                    responseListener
                } else {
                    refreshingListener(responseListener, oauthProvider, token)
                }
                super.start(listener, headers)
            }
        }
    }

    private fun <RespT> refreshingListener(
        listener: ClientCall.Listener<RespT>,
        provider: OAuthTokenProvider,
        token: String,
    ): ClientCall.Listener<RespT> =
        object : ForwardingClientCallListener.SimpleForwardingClientCallListener<RespT>(listener) {
            override fun onClose(status: Status, trailers: Metadata) {
                if (status.code == Status.Code.UNAUTHENTICATED) {
                    provider.refreshRejectedToken(token)
                }
                super.onClose(status, trailers)
            }
        }
}
