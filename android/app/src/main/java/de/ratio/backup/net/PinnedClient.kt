package de.ratio.backup.net

import okhttp3.OkHttpClient
import java.security.MessageDigest
import java.security.cert.Certificate
import java.security.cert.CertificateException
import java.security.cert.X509Certificate
import java.util.concurrent.TimeUnit
import javax.net.ssl.SSLContext
import javax.net.ssl.X509TrustManager

/** OkHttp-Client, der nur das PC-Zertifikat mit genau diesem SHA-256-Fingerabdruck akzeptiert. */
object PinnedClient {
    fun fingerprint(cert: X509Certificate): String =
        MessageDigest.getInstance("SHA-256").digest(cert.encoded).joinToString("") { "%02x".format(it) }

    private fun isPinned(cert: Certificate?, pinnedFingerprint: String): Boolean =
        cert is X509Certificate && fingerprint(cert).equals(pinnedFingerprint, ignoreCase = true)

    fun create(fingerprint: String): OkHttpClient {
        val trust = object : X509TrustManager {
            override fun checkClientTrusted(chain: Array<X509Certificate>, authType: String) =
                throw CertificateException("Nicht unterstützt")

            override fun checkServerTrusted(chain: Array<X509Certificate>, authType: String) {
                if (!isPinned(chain.firstOrNull(), fingerprint))
                    throw CertificateException("Unbekannter PC (Zertifikat passt nicht)")
            }

            override fun getAcceptedIssuers(): Array<X509Certificate> = emptyArray()
        }
        val ssl = SSLContext.getInstance("TLS").apply { init(null, arrayOf(trust), null) }
        return OkHttpClient.Builder()
            .sslSocketFactory(ssl.socketFactory, trust)
            // Der PC wird per IP im Heimnetz angesprochen, sein Name zählt nicht: Die Identität sichert der Fingerabdruck.
            .hostnameVerifier { _, session -> isPinned(runCatching { session.peerCertificates.firstOrNull() }.getOrNull(), fingerprint) }
            .connectTimeout(5, TimeUnit.SECONDS)
            .readTimeout(180, TimeUnit.SECONDS)
            .writeTimeout(60, TimeUnit.SECONDS)
            .build()
    }
}
