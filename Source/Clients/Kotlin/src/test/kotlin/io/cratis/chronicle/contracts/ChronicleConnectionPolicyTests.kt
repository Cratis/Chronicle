// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

package io.cratis.chronicle.contracts

import Cratis.Chronicle.Contracts.Clients.Clients.ConnectRequest
import Cratis.Chronicle.Contracts.Clients.Clients.ConnectionKeepAlive
import Cratis.Chronicle.Contracts.Clients.ConnectionServiceGrpcKt
import Cratis.Chronicle.Contracts.Host.Host.ServerVersionInfo
import Cratis.Chronicle.Contracts.Host.ServerGrpcKt
import com.google.protobuf.Empty
import io.grpc.Context
import io.grpc.Deadline
import io.grpc.ForwardingChannelBuilder2
import io.grpc.inprocess.InProcessChannelBuilder
import io.grpc.inprocess.InProcessServerBuilder
import java.time.Duration
import java.util.concurrent.TimeUnit
import java.util.concurrent.atomic.AtomicReference
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNotNull
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlinx.coroutines.flow.flowOf
import kotlinx.coroutines.flow.single
import kotlinx.coroutines.runBlocking

class ChronicleConnectionPolicyTests {
    @Test
    fun `ordinary unary calls have a one minute budget by default`() = runBlocking {
        val deadline = serverDeadline { it.services.server.getVersionInfo(Empty.getDefaultInstance()) }

        assertTrue(assertNotNull(deadline).timeRemaining(TimeUnit.MILLISECONDS) in 55_000L..60_000L)
    }

    @Test
    fun `ordinary unary calls keep the caller's longer budget`() = runBlocking {
        val deadline = serverDeadline {
            it.services.server.withDeadlineAfter(2, TimeUnit.MINUTES).getVersionInfo(Empty.getDefaultInstance())
        }

        assertTrue(assertNotNull(deadline).timeRemaining(TimeUnit.MILLISECONDS) in 115_000L..120_000L)
    }

    @Test
    fun `long running unary calls do not receive a default deadline`() = runBlocking {
        val deadline = serverDeadline { it.services.server.resetKernelState(Empty.getDefaultInstance()) }

        assertNull(deadline)
    }

    @Test
    fun `streams do not receive a default deadline`() = runBlocking {
        val deadline = serverDeadline { it.connectionService.connect(ConnectRequest.getDefaultInstance()).single() }

        assertNull(deadline)
    }

    @Test
    fun `zero disables the default deadline for ordinary unary calls`() = runBlocking {
        val deadline = serverDeadline(ChronicleConnectionOptions(defaultCallDeadline = Duration.ZERO)) {
            it.services.server.getVersionInfo(Empty.getDefaultInstance())
        }

        assertNull(deadline)
    }

    @Test
    fun `the channel builder receives the configured HTTP2 keepalive policy`() {
        val options = ChronicleConnectionOptions(
            keepAliveTime = Duration.ofMillis(90_125),
            keepAliveTimeout = Duration.ofMillis(20_250),
            keepAliveWithoutCalls = false,
        )
        val builder = KeepAliveRecordingBuilder()

        ChronicleConnection(options, builder).use {
            assertEquals(options.keepAliveTime, builder.time)
            assertEquals(options.keepAliveTimeout, builder.timeout)
            assertEquals(options.keepAliveWithoutCalls, builder.withoutCalls)
        }
    }

    private suspend fun serverDeadline(
        options: ChronicleConnectionOptions = ChronicleConnectionOptions(),
        call: suspend (ChronicleConnection) -> Unit,
    ): Deadline? {
        val deadline = AtomicReference<Deadline?>()
        val serverService = object : ServerGrpcKt.ServerCoroutineImplBase() {
            override suspend fun getVersionInfo(request: Empty): ServerVersionInfo {
                deadline.set(Context.current().deadline)
                return ServerVersionInfo.getDefaultInstance()
            }

            override suspend fun resetKernelState(request: Empty): Empty {
                deadline.set(Context.current().deadline)
                return Empty.getDefaultInstance()
            }
        }
        val connectionService = object : ConnectionServiceGrpcKt.ConnectionServiceCoroutineImplBase() {
            override fun connect(request: ConnectRequest) = flowOf(ConnectionKeepAlive.getDefaultInstance()).also {
                deadline.set(Context.current().deadline)
            }
        }
        val name = InProcessServerBuilder.generateName()
        val server = InProcessServerBuilder.forName(name).directExecutor()
            .addService(serverService).addService(connectionService).build().start()
        try {
            val builder = InProcessChannelBuilder.forName(name).directExecutor()
            ChronicleConnection(options, builder).use { call(it) }
            return deadline.get()
        } finally {
            server.shutdownNow()
        }
    }

    private class KeepAliveRecordingBuilder : ForwardingChannelBuilder2<KeepAliveRecordingBuilder>() {
        private val channelBuilder = InProcessChannelBuilder.forName(InProcessServerBuilder.generateName())

        var time: Duration? = null
            private set
        var timeout: Duration? = null
            private set
        var withoutCalls: Boolean? = null
            private set

        override fun delegate() = channelBuilder

        override fun keepAliveTime(value: Long, unit: TimeUnit) = apply {
            time = Duration.ofNanos(unit.toNanos(value))
        }

        override fun keepAliveTimeout(value: Long, unit: TimeUnit) = apply {
            timeout = Duration.ofNanos(unit.toNanos(value))
        }

        override fun keepAliveWithoutCalls(value: Boolean) = apply {
            withoutCalls = value
        }
    }
}
