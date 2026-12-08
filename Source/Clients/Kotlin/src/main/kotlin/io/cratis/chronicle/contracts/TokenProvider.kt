// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

package io.cratis.chronicle.contracts

import java.net.URI
import java.net.URLEncoder
import java.net.http.HttpClient
import java.net.http.HttpRequest
import java.net.http.HttpResponse
import java.nio.charset.StandardCharsets
import java.time.Duration
import java.time.Instant
import java.util.concurrent.CompletableFuture
import java.util.concurrent.CompletionException
import java.util.concurrent.ExecutionException
import java.util.concurrent.TimeUnit

interface TokenProvider {
    fun getAccessToken(): String?

    fun refresh(): String?
}

class NoOpTokenProvider : TokenProvider {
    override fun getAccessToken(): String? = null

    override fun refresh(): String? = null
}

class OAuthTokenProvider(
    private val tokenEndpoint: URI,
    private val clientId: String,
    private val clientSecret: String,
    private val httpClient: HttpClient = HttpClient.newBuilder().connectTimeout(CONNECT_TIMEOUT).build(),
) : TokenProvider {
    private data class CachedToken(val value: String, val expiry: Instant)

    private data class FailedFetch(val message: String, val retryAt: Long, val delay: Long)

    private val lock = Any()
    private var cachedToken: CachedToken? = null
    private var rejectedToken: String? = null
    private var inFlight: CompletableFuture<String>? = null
    private var failedFetch: FailedFetch? = null

    override fun getAccessToken(): String? {
        val fetch = synchronized(lock) {
            cachedToken?.let { if (Instant.now().isBefore(it.expiry)) return it.value }
            fetchAccessToken()
        }
        return await(fetch)
    }

    override fun refresh(): String? {
        val fetch = synchronized(lock) {
            cachedToken = null
            fetchAccessToken()
        }
        return await(fetch)
    }

    /** Starts a refresh without blocking the gRPC listener, but only for the token that was sent. */
    internal fun refreshRejectedToken(token: String) {
        synchronized(lock) {
            if (cachedToken?.value != token) return
            rejectedToken = token
            cachedToken = null
            fetchAccessToken()
        }
    }

    // The caller owns the lock while choosing the fetch, never while waiting for it.
    private fun fetchAccessToken(): CompletableFuture<String> {
        inFlight?.let { return it }
        failedFetch?.let {
            if (System.nanoTime() - it.retryAt < 0) {
                return CompletableFuture.failedFuture(IllegalStateException(it.message))
            }
        }

        val fetch = CompletableFuture<String>()
        inFlight = fetch
        val request = try {
            requestToken()
        } catch (failure: Throwable) {
            // A client that throws an Error or returns no future must not leave every later caller waiting on this fetch.
            inFlight = null
            throw failure
        }
        request.whenComplete { token, failure ->
            val error = synchronized(lock) { recordFetch(token, failure?.let(::unwrapCompletion)) }
            if (error != null) fetch.completeExceptionally(error) else fetch.complete(token.value)
        }
        return fetch
    }

    private fun recordFetch(token: CachedToken?, failure: Throwable?): Throwable? {
        inFlight = null
        val error = failure ?: if (token?.value == rejectedToken) {
            IllegalStateException("Token endpoint returned the rejected access token")
        } else {
            null
        }
        if (error != null) {
            val delay = failedFetch?.let { minOf(it.delay * 2, MAX_BACKOFF.toNanos()) } ?: INITIAL_BACKOFF.toNanos()
            failedFetch = FailedFetch(error.message ?: "Token request failed", System.nanoTime() + delay, delay)
        } else {
            cachedToken = token
            failedFetch = null
        }
        return error
    }

    private fun buildRequest(): HttpRequest {
        val requestBody = buildString {
            append("grant_type=client_credentials")
            append("&client_id=")
            append(urlEncode(clientId))
            append("&client_secret=")
            append(urlEncode(clientSecret))
        }

        return HttpRequest.newBuilder(tokenEndpoint)
            .timeout(REQUEST_TIMEOUT)
            .header("Content-Type", "application/x-www-form-urlencoded")
            .POST(HttpRequest.BodyPublishers.ofString(requestBody))
            .build()
    }

    private fun requestToken(): CompletableFuture<CachedToken> {
        val response = try {
            httpClient.sendAsync(buildRequest(), HttpResponse.BodyHandlers.ofString())
        } catch (failure: RuntimeException) {
            return CompletableFuture.failedFuture(transportFailure(failure))
        }

        // Bound the body read as well as the response headers. Time out a copy so the
        // original HTTP exchange can still be canceled, releasing the connection.
        return response.copy().orTimeout(REQUEST_TIMEOUT.toMillis(), TimeUnit.MILLISECONDS).handle { result, failure ->
            if (failure != null) {
                response.cancel(true)
                throw transportFailure(unwrapCompletion(failure))
            }
            parseToken(result)
        }
    }

    private fun parseToken(response: HttpResponse<String>): CachedToken {
        if (response.statusCode() != 200) {
            // Never include the response body, reason phrase or error_description: a token endpoint can reflect the submitted credentials.
            throw IllegalStateException("Token request failed with status ${response.statusCode()} (${OAuthErrorCodes.describe(response.body())})")
        }

        val body = response.body()
        val token = Regex("\"access_token\"\\s*:\\s*\"([^\"]+)\"")
            .find(body)
            ?.groupValues
            ?.get(1)
            ?.takeIf { it.isNotBlank() }
            ?: throw IllegalStateException("Token response did not include access_token")

        val expiresIn = Regex("\"expires_in\"\\s*:\\s*(\\d+)")
            .find(body)
            ?.groupValues
            ?.get(1)
            ?.toLongOrNull()
            ?: 3600L

        return CachedToken(token, Instant.now().plusSeconds((expiresIn - 60).coerceAtLeast(1)))
    }

    private fun await(fetch: CompletableFuture<String>): String =
        try {
            fetch.get()
        } catch (_: InterruptedException) {
            Thread.currentThread().interrupt()
            throw IllegalStateException("Token request was interrupted")
        } catch (failure: ExecutionException) {
            throw failure.cause ?: failure
        }

    private fun unwrapCompletion(failure: Throwable): Throwable =
        if (failure is CompletionException) failure.cause ?: failure else failure

    // A transport failure can contain text from the endpoint. Keep only its type, never its cause.
    private fun transportFailure(failure: Throwable) =
        IllegalStateException("Token request failed (${failure.javaClass.simpleName})")

    private fun urlEncode(value: String) = URLEncoder.encode(value, StandardCharsets.UTF_8)

    private companion object {
        /** Connection establishment budget for the default OAuth HTTP client. */
        val CONNECT_TIMEOUT: Duration = Duration.ofSeconds(3)

        /** End-to-end HTTP budget for a token response, including its body. */
        val REQUEST_TIMEOUT: Duration = Duration.ofSeconds(5)

        val INITIAL_BACKOFF: Duration = Duration.ofMillis(500)
        val MAX_BACKOFF: Duration = Duration.ofSeconds(5)
    }
}

/**
 * Extracts the loggable part of a failed token response: the standard OAuth error code and nothing else.
 */
internal object OAuthErrorCodes {
    const val NO_ERROR_CODE = "no standard OAuth error code in the response"

    private val allowed = setOf(
        "invalid_request",
        "invalid_client",
        "invalid_grant",
        "unauthorized_client",
        "unsupported_grant_type",
        "invalid_scope",
        "access_denied",
        "unsupported_response_type",
        "server_error",
        "temporarily_unavailable",
    )

    private val errorPattern = Regex("\"error\"\\s*:\\s*\"([^\"]*)\"")

    fun describe(responseBody: String?): String {
        val code = responseBody?.let { errorPattern.find(it)?.groupValues?.get(1) }
        return if (code != null && code in allowed) "error=$code" else NO_ERROR_CODE
    }
}
