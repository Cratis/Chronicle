// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

package io.cratis.chronicle.contracts

import Cratis.Chronicle.Contracts.Host.Host.ServerVersionInfo
import Cratis.Chronicle.Contracts.Host.ServerGrpcKt
import com.google.protobuf.Empty
import io.grpc.CallOptions
import io.grpc.Channel
import io.grpc.ClientCall
import io.grpc.ClientInterceptor
import io.grpc.Metadata
import io.grpc.MethodDescriptor
import io.grpc.inprocess.InProcessChannelBuilder
import io.grpc.inprocess.InProcessServerBuilder
import io.grpc.stub.MetadataUtils
import java.time.Duration
import java.util.concurrent.TimeUnit
import java.util.concurrent.atomic.AtomicReference
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFailsWith
import kotlin.test.assertFalse
import kotlin.test.assertTrue
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.seconds
import kotlin.time.measureTime
import kotlinx.coroutines.CoroutineStart
import kotlinx.coroutines.TimeoutCancellationException
import kotlinx.coroutines.async
import kotlinx.coroutines.delay
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.withTimeout

class ChronicleConnectionTests {
    @Test
    fun `the send limit applies to outbound calls without limiting inbound metadata`() = runBlocking {
        val limit = 16
        val recordedLimit = AtomicReference<Int?>()
        val captureLimit = object : ClientInterceptor {
            override fun <ReqT : Any?, RespT : Any?> interceptCall(
                method: MethodDescriptor<ReqT, RespT>,
                callOptions: CallOptions,
                next: Channel,
            ): ClientCall<ReqT, RespT> {
                recordedLimit.set(callOptions.maxOutboundMessageSize)
                return next.newCall(method, callOptions)
            }
        }
        val responseHeaders = Metadata().apply {
            put(Metadata.Key.of("response-metadata", Metadata.ASCII_STRING_MARSHALLER), "a".repeat(256))
        }
        val response = ServerVersionInfo.getDefaultInstance()
        val service = object : ServerGrpcKt.ServerCoroutineImplBase() {
            override suspend fun getVersionInfo(request: Empty): ServerVersionInfo = response
        }
        val name = InProcessServerBuilder.generateName()
        val server = InProcessServerBuilder.forName(name).directExecutor()
            .addService(service)
            .intercept(MetadataUtils.newAttachMetadataServerInterceptor(responseHeaders))
            .build().start()
        try {
            val builder = InProcessChannelBuilder.forName(name).directExecutor().intercept(captureLimit)
            ChronicleConnection(ChronicleConnectionOptions(maxSendMessageSize = limit), builder).use { connection ->
                val result = connection.services.server.withDeadlineAfter(2, TimeUnit.SECONDS)
                    .getVersionInfo(Empty.getDefaultInstance())

                assertEquals(response, result)
                assertEquals(limit, recordedLimit.get())
            }
        } finally {
            server.shutdownNow()
        }
    }

    @Test
    fun `connecting to an unreachable server fails within the configured timeout`() = runBlocking {
        val builder = InProcessChannelBuilder.forName(InProcessServerBuilder.generateName()).directExecutor()
        val options = ChronicleConnectionOptions(connectTimeout = Duration.ofMillis(300))
        ChronicleConnection(options, builder).use { connection ->
            val elapsed = measureTime {
                assertFailsWith<IllegalStateException> {
                    withTimeout(2.seconds) { connection.connect() }
                }
            }

            assertTrue(elapsed < 2.seconds)
        }
    }

    @Test
    fun `caller cancellation propagates while waiting for an unreachable server`() = runBlocking<Unit> {
        val builder = InProcessChannelBuilder.forName(InProcessServerBuilder.generateName()).directExecutor()
        ChronicleConnection(ChronicleConnectionOptions(), builder).use { connection ->
            assertFailsWith<TimeoutCancellationException> {
                withTimeout(100.milliseconds) { connection.connect() }
            }
        }
    }

    @Test
    fun `connection status follows readiness through a restart and disconnect`() = runBlocking {
        val name = InProcessServerBuilder.generateName()
        fun startServer() = InProcessServerBuilder.forName(name).directExecutor().build().start()

        val server = startServer()
        try {
            val builder = InProcessChannelBuilder.forName(name).directExecutor()
            ChronicleConnection(ChronicleConnectionOptions(), builder).use { connection ->
                connection.connect(Duration.ofSeconds(2))
                assertTrue(connection.isConnected)

                server.shutdownNow()
                withTimeout(2.seconds) {
                    while (connection.isConnected) delay(10.milliseconds)
                }
                val reconnect = async(start = CoroutineStart.UNDISPATCHED) {
                    connection.connect(Duration.ofSeconds(5))
                }
                assertFalse(reconnect.isCompleted)

                val restartedServer = startServer()
                try {
                    reconnect.await()
                    assertTrue(connection.isConnected)

                    connection.disconnect()
                    assertFalse(connection.isConnected)
                } finally {
                    restartedServer.shutdownNow()
                }
            }
        } finally {
            server.shutdownNow()
        }
    }
}
