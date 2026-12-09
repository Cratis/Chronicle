// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

package io.cratis.chronicle.contracts

import com.sun.net.httpserver.HttpExchange
import com.sun.net.httpserver.HttpServer
import java.net.InetAddress
import java.net.InetSocketAddress
import java.net.ServerSocket
import java.net.URI
import java.util.concurrent.CountDownLatch
import java.util.concurrent.Executors
import java.util.concurrent.TimeUnit
import java.util.concurrent.atomic.AtomicInteger
import kotlin.concurrent.thread
import kotlin.test.Test
import kotlin.test.assertContains
import kotlin.test.assertEquals
import kotlin.test.assertFailsWith
import kotlin.test.assertFalse
import kotlin.test.assertNull
import kotlin.test.assertTrue

class OAuthTokenProviderFailureTests {
    private val secret = "s3cr3t-client-value"
    private val marker = "leak-marker"
    private val rejectedToken = "test-rejected-bearer"

    private fun failureFor(status: Int, body: String): Throwable {
        val server = HttpServer.create(InetSocketAddress("127.0.0.1", 0), 0)
        server.createContext("/token") { exchange ->
            val bytes = body.toByteArray()
            exchange.sendResponseHeaders(status, bytes.size.toLong())
            exchange.responseBody.use { it.write(bytes) }
        }
        server.start()
        try {
            val provider = OAuthTokenProvider(URI("http://127.0.0.1:${server.address.port}/token"), "my-client", secret)
            try {
                provider.getAccessToken()
            } catch (e: Throwable) {
                return e
            }
            throw AssertionError("Expected the token request to fail")
        } finally {
            server.stop(0)
        }
    }

    private fun everyText(failure: Throwable): List<String> =
        generateSequence(failure) { it.cause }.flatMap { sequenceOf(it.message ?: "", it.toString()) }.toList()

    private fun assertNoLeak(failure: Throwable) {
        for (text in everyText(failure)) {
            assertFalse(text.contains(marker), "Leaked response body")
            assertFalse(text.contains(secret), "Leaked client secret")
            assertFalse(text.contains(rejectedToken), "Leaked bearer token")
            assertFalse(text.contains("Authorization:", ignoreCase = true), "Leaked authorization header")
        }
    }

    private fun failsWithoutLeak(provider: OAuthTokenProvider) =
        assertNoLeak(assertFailsWith<IllegalStateException> { provider.getAccessToken() })

    private fun pollUntil(condition: () -> Boolean) {
        val deadline = System.nanoTime() + TimeUnit.SECONDS.toNanos(10)
        while (!condition()) {
            assertTrue(System.nanoTime() < deadline, "Condition not met within 10 seconds")
            Thread.sleep(50)
        }
    }

    @Test
    fun `response echoing the request does not leak the body`() {
        val body = """{"error":"invalid_client","error_description":"$marker client_secret=$secret"}"""
        val failure = failureFor(401, body)
        assertNoLeak(failure)
        assertContains(failure.message!!, "401")
        assertContains(failure.message!!, "invalid_client")
    }

    @Test
    fun `unparseable body echoing the request does not leak`() {
        val failure = failureFor(400, "grant_type=client_credentials&client_secret=$secret $marker")
        assertNoLeak(failure)
        assertContains(failure.message!!, "400")
        assertContains(failure.message!!, OAuthErrorCodes.NO_ERROR_CODE)
    }

    @Test
    fun `unknown error code maps to the generic value`() {
        val failure = failureFor(400, """{"error":"$marker-$secret"}""")
        assertNoLeak(failure)
        assertContains(failure.message!!, OAuthErrorCodes.NO_ERROR_CODE)
    }

    @Test
    fun `malformed status line does not leak through the transport exception`() {
        val server = ServerSocket(0, 1, InetAddress.getByName("127.0.0.1"))
        val responder = thread(isDaemon = true) {
            server.accept().use { socket ->
                val input = socket.getInputStream().bufferedReader()
                while (input.readLine()?.isNotEmpty() == true) { }
                socket.getOutputStream().write("HTTP/1.1 4$marker client_secret=$secret\r\n\r\n".toByteArray())
                socket.getOutputStream().flush()
            }
        }
        try {
            val provider = OAuthTokenProvider(URI("http://127.0.0.1:${server.localPort}/token"), "my-client", secret)
            val failure = try {
                provider.getAccessToken()
                throw AssertionError("Expected the token request to fail")
            } catch (e: IllegalStateException) {
                e
            }
            assertNoLeak(failure)
            assertNull(failure.cause)
        } finally {
            server.close()
            responder.join(5000)
        }
    }

    @Test
    fun `success without access_token does not leak the body`() {
        val failure = failureFor(200, """{"note":"$marker client_secret=$secret"}""")
        assertNoLeak(failure)
        assertTrue(failure.message!!.contains("access_token"))
    }

    @Test
    fun `concurrent callers time out together and back off before fetching again`() {
        val release = CountDownLatch(1)
        val denied = """{"error_description":"$marker Authorization: Bearer $rejectedToken client_secret=$secret"}"""
        withEndpoint({ exchange, request ->
            when (request) {
                1 -> release.await(10, TimeUnit.SECONDS)
                2 -> exchange.reply(503, denied)
                else -> exchange.reply(200, """{"access_token":"replacement"}""")
            }
        }) { provider, requests ->
            val pool = Executors.newFixedThreadPool(4)
            val ready = CountDownLatch(4)
            val start = CountDownLatch(1)
            try {
                val calls = List(4) {
                    pool.submit<IllegalStateException> {
                        ready.countDown()
                        assertTrue(start.await(2, TimeUnit.SECONDS))
                        assertFailsWith<IllegalStateException> { provider.getAccessToken() }
                    }
                }
                assertTrue(ready.await(2, TimeUnit.SECONDS))
                start.countDown()
                val deadline = System.nanoTime() + TimeUnit.SECONDS.toNanos(8)
                calls.forEach { assertNoLeak(it.get(deadline - System.nanoTime(), TimeUnit.NANOSECONDS)) }
                assertNoLeak(assertFailsWith<IllegalStateException> { provider.getAccessToken() })
                assertEquals(1, requests.get())

                release.countDown()
                // Calls inside the window fail without a request; once it ends, the next call fetches again.
                // Taken before the call that starts the second fetch, so its window ends at least one full window later.
                var secondFetchStarted = 0L
                pollUntil {
                    secondFetchStarted = System.nanoTime()
                    failsWithoutLeak(provider)
                    requests.get() == 2
                }
                assertNoLeak(assertFailsWith<IllegalStateException> { provider.getAccessToken() })
                assertEquals(2, requests.get())

                // The second failure's window is longer than the first. Only a lower bound on the wait is asserted,
                // so a slow runner cannot make this fail.
                var token: String? = null
                pollUntil { token = runCatching { provider.getAccessToken() }.getOrNull(); token != null }
                assertEquals("replacement", token)
                assertTrue(System.nanoTime() - secondFetchStarted >= TimeUnit.SECONDS.toNanos(1))
                assertEquals(3, requests.get())
            } finally {
                release.countDown()
                pool.shutdownNow()
            }
        }
    }

    @Test
    fun `the request budget covers a response that sends headers but stalls in the body`() {
        val release = CountDownLatch(1)
        val incomplete = "$marker Authorization: Bearer $rejectedToken client_secret=$secret".toByteArray()
        withEndpoint({ exchange, _ ->
            exchange.sendResponseHeaders(200, incomplete.size.toLong() + 1)
            exchange.responseBody.write(incomplete)
            exchange.responseBody.flush()
            release.await(10, TimeUnit.SECONDS)
        }) { provider, requests ->
            val pool = Executors.newSingleThreadExecutor()
            try {
                val call = pool.submit<IllegalStateException> {
                    assertFailsWith<IllegalStateException> { provider.getAccessToken() }
                }
                assertNoLeak(call.get(8, TimeUnit.SECONDS))
                assertEquals(1, requests.get())
            } finally {
                release.countDown()
                pool.shutdownNow()
            }
        }
    }

    @Test
    fun `a rejected token stays invalid if the refresh is denied or reissues it`() {
        val denied = """{"error_description":"$marker Authorization: Bearer $rejectedToken client_secret=$secret"}"""
        val sameToken = """{"access_token":"$rejectedToken"}"""
        for ((status, body) in listOf(401 to denied, 200 to sameToken)) {
            withEndpoint({ exchange, request ->
                if (request == 1) exchange.reply(200, sameToken) else exchange.reply(status, body)
            }) { provider, requests ->
                assertTrue(provider.getAccessToken() == rejectedToken)
                provider.refreshRejectedToken(rejectedToken)
                assertNoLeak(assertFailsWith<IllegalStateException> { provider.getAccessToken() })
                provider.refreshRejectedToken(rejectedToken)
                assertNoLeak(assertFailsWith<IllegalStateException> { provider.getAccessToken() })
                assertEquals(2, requests.get())
            }
        }
    }

    private fun withEndpoint(
        handle: (HttpExchange, Int) -> Unit,
        run: (OAuthTokenProvider, AtomicInteger) -> Unit,
    ) {
        val requests = AtomicInteger()
        val server = HttpServer.create(InetSocketAddress("127.0.0.1", 0), 0)
        server.createContext("/token") { exchange ->
            exchange.use { handle(it, requests.incrementAndGet()) }
        }
        server.start()
        try {
            val endpoint = URI("http://127.0.0.1:${server.address.port}/token")
            run(OAuthTokenProvider(endpoint, "my-client", secret), requests)
        } finally {
            server.stop(0)
        }
    }

    private fun HttpExchange.reply(status: Int, body: String) {
        val bytes = body.toByteArray()
        sendResponseHeaders(status, bytes.size.toLong())
        responseBody.use { it.write(bytes) }
    }
}
