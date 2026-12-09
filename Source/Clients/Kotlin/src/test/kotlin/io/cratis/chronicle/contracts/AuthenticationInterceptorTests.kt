// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

package io.cratis.chronicle.contracts

import com.google.protobuf.Empty
import com.sun.net.httpserver.HttpServer
import io.grpc.CallOptions
import io.grpc.Channel
import io.grpc.ClientCall
import io.grpc.ClientInterceptors
import io.grpc.Metadata
import io.grpc.MethodDescriptor
import io.grpc.ServerCall
import io.grpc.ServerCallHandler
import io.grpc.ServerServiceDefinition
import io.grpc.Status
import io.grpc.inprocess.InProcessChannelBuilder
import io.grpc.inprocess.InProcessServerBuilder
import io.grpc.protobuf.ProtoUtils
import java.net.InetSocketAddress
import java.net.URI
import java.util.concurrent.CompletableFuture
import java.util.concurrent.CountDownLatch
import java.util.concurrent.LinkedBlockingQueue
import java.util.concurrent.TimeUnit
import java.util.concurrent.atomic.AtomicInteger
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNotNull
import kotlin.test.assertTrue

class AuthenticationInterceptorTests {
    private val authorizationKey = Metadata.Key.of("authorization", Metadata.ASCII_STRING_MARSHALLER)
    private val serviceName = "test.Writes"
    private val empty = Empty.getDefaultInstance()
    private val method = MethodDescriptor.newBuilder<Empty, Empty>()
        .setType(MethodDescriptor.MethodType.UNARY)
        .setFullMethodName(MethodDescriptor.generateFullMethodName(serviceName, "Write"))
        .setRequestMarshaller(ProtoUtils.marshaller(empty))
        .setResponseMarshaller(ProtoUtils.marshaller(empty))
        .build()

    @Test
    fun `a rejected write fails without replay and stale rejections do not refresh the new token`() {
        val tokenA = "test-bearer-a"
        val tokenB = "test-bearer-b"
        val tokenFetches = AtomicInteger()
        val refreshStarted = CountDownLatch(1)
        val releaseRefresh = CountDownLatch(1)
        val endpoint = HttpServer.create(InetSocketAddress("127.0.0.1", 0), 0)
        endpoint.createContext("/token") { exchange ->
            exchange.use {
                val token = if (tokenFetches.incrementAndGet() == 1) {
                    tokenA
                } else {
                    refreshStarted.countDown()
                    if (!releaseRefresh.await(10, TimeUnit.SECONDS)) return@createContext
                    tokenB
                }
                val body = """{"access_token":"$token"}""".toByteArray()
                exchange.sendResponseHeaders(200, body.size.toLong())
                exchange.responseBody.use { it.write(body) }
            }
        }
        endpoint.start()

        val writes = AtomicInteger()
        val received = LinkedBlockingQueue<ReceivedWrite>()
        val serverName = InProcessServerBuilder.generateName()
        val service = ServerServiceDefinition.builder(serviceName)
            .addMethod(method, ServerCallHandler { call, headers ->
                call.request(1)
                object : ServerCall.Listener<Empty>() {
                    override fun onHalfClose() {
                        writes.incrementAndGet()
                        received.add(ReceivedWrite(call, headers.get(authorizationKey)))
                    }
                }
            })
            .build()
        val server = InProcessServerBuilder.forName(serverName).directExecutor().addService(service).build().start()
        val baseChannel = InProcessChannelBuilder.forName(serverName).directExecutor().build()
        try {
            val provider = OAuthTokenProvider(URI("http://127.0.0.1:${endpoint.address.port}/token"), "my-client", "test-fixture")
            val channel = ClientInterceptors.intercept(baseChannel, AuthenticationInterceptor(provider, null))

            val oldWrites = List(3) {
                val status = write(channel)
                val request = assertNotNull(received.poll(2, TimeUnit.SECONDS))
                assertTrue(request.authorization == "Bearer $tokenA")
                status to request.call
            }
            for ((status, call) in oldWrites.take(2)) {
                call.close(Status.UNAUTHENTICATED, Metadata())
                assertEquals(Status.Code.UNAUTHENTICATED, status.get(2, TimeUnit.SECONDS))
            }
            assertTrue(refreshStarted.await(2, TimeUnit.SECONDS))
            releaseRefresh.countDown()
            checkSuccessfulWrite(channel, received, tokenB)

            val (lateStatus, lateCall) = oldWrites.last()
            lateCall.close(Status.UNAUTHENTICATED, Metadata())
            assertEquals(Status.Code.UNAUTHENTICATED, lateStatus.get(2, TimeUnit.SECONDS))
            checkSuccessfulWrite(channel, received, tokenB)
            assertEquals(2, tokenFetches.get())
            assertEquals(5, writes.get())
        } finally {
            releaseRefresh.countDown()
            baseChannel.shutdownNow()
            server.shutdownNow()
            endpoint.stop(0)
        }
    }

    private fun write(channel: Channel): CompletableFuture<Status.Code> {
        val status = CompletableFuture<Status.Code>()
        val call = channel.newCall(method, CallOptions.DEFAULT.withDeadlineAfter(10, TimeUnit.SECONDS))
        call.start(object : ClientCall.Listener<Empty>() {
            override fun onClose(result: Status, trailers: Metadata) {
                status.complete(result.code)
            }
        }, Metadata())
        call.request(1)
        call.sendMessage(empty)
        call.halfClose()
        return status
    }

    private fun checkSuccessfulWrite(channel: Channel, received: LinkedBlockingQueue<ReceivedWrite>, token: String) {
        val status = write(channel)
        val request = assertNotNull(received.poll(2, TimeUnit.SECONDS))
        assertTrue(request.authorization == "Bearer $token")
        request.call.sendHeaders(Metadata())
        request.call.sendMessage(empty)
        request.call.close(Status.OK, Metadata())
        assertEquals(Status.Code.OK, status.get(2, TimeUnit.SECONDS))
    }

    private class ReceivedWrite(val call: ServerCall<Empty, Empty>, val authorization: String?)
}
