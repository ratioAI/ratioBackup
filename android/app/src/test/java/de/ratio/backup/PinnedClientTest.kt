package de.ratio.backup

import de.ratio.backup.net.PinnedClient
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.mockwebserver.MockResponse
import okhttp3.mockwebserver.MockWebServer
import okhttp3.tls.HandshakeCertificates
import okhttp3.tls.HeldCertificate
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertThrows
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test
import java.io.IOException
import java.lang.reflect.Proxy
import java.security.cert.Certificate
import java.security.cert.X509Certificate
import javax.net.ssl.SSLSession

/** Das Handy spricht nur mit dem PC, dessen Zertifikat es beim Koppeln gespeichert hat. */
class PinnedClientTest {
    private val pcCert = HeldCertificate.Builder().commonName("RatioBackup").build()
    private val otherCert = HeldCertificate.Builder().commonName("RatioBackup").build()
    private lateinit var server: MockWebServer

    @Before fun start() {
        server = MockWebServer().apply {
            useHttps(HandshakeCertificates.Builder().heldCertificate(pcCert).build().sslSocketFactory(), false)
            start()
        }
    }

    @After fun stop() = server.shutdown()

    private fun pinnedTo(cert: HeldCertificate) = PinnedClient.create(PinnedClient.fingerprint(cert.certificate))

    private fun status(client: OkHttpClient): Int =
        client.newCall(Request.Builder().url(server.url("/status")).build()).execute().use { it.code }

    @Test
    fun acceptsPinnedCertificate() {
        server.enqueue(MockResponse().setBody("{}"))
        assertEquals(200, status(pinnedTo(pcCert)))
    }

    @Test
    fun rejectsOtherCertificate() {
        assertThrows(IOException::class.java) { status(pinnedTo(otherCert)) }
    }

    @Test
    fun hostnameCheck_acceptsOnlyPinnedCertificate() {
        val verifier = pinnedTo(pcCert).hostnameVerifier
        assertTrue(verifier.verify("192.168.178.20", sessionShowing(pcCert.certificate)))
        assertFalse(verifier.verify("192.168.178.20", sessionShowing(otherCert.certificate)))
    }

    private fun sessionShowing(cert: X509Certificate): SSLSession =
        Proxy.newProxyInstance(SSLSession::class.java.classLoader, arrayOf(SSLSession::class.java)) { _, method, _ ->
            if (method.name == "getPeerCertificates") arrayOf<Certificate>(cert) else null
        } as SSLSession
}
