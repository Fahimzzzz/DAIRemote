package com.example.dairemote_app

import com.example.dairemote_app.utils.SocketManager
import org.junit.jupiter.api.AfterEach
import org.junit.jupiter.api.Assertions.assertArrayEquals
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertNotNull
import org.junit.jupiter.api.Assertions.assertSame
import org.junit.jupiter.api.Assertions.assertThrows
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.BeforeEach
import org.junit.jupiter.api.Test
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetAddress
import java.net.SocketException
import java.net.UnknownHostException
import java.nio.charset.StandardCharsets

internal class SocketManagerTest {

    private lateinit var socketManager: SocketManager
    private val loopbackAddress: InetAddress = InetAddress.getByName("127.0.0.1")

    @BeforeEach
    @Throws(UnknownHostException::class)
    fun setUp() {
        socketManager = SocketManager(loopbackAddress, 9999)
    }

    @AfterEach
    fun tearDown() {
        // Always release the underlying DatagramSocket to prevent port leaks across tests
        if (!socketManager.getRawSocket().isClosed) {
            socketManager.closeSocket()
        }
    }

    @Test
    fun testSetSocket() {
        socketManager.setSocket()
        assertNotNull(socketManager.getSocket(), "Socket should be created")
    }

    @Test
    fun testGetSocket() {
        val socket = socketManager.getSocket()
        assertNotNull(socket, "Socket should not be null")
    }

    @Test
    fun closeSocket() {
        socketManager.closeSocket()
        assertTrue(
            socketManager.getRawSocket().isClosed,
            "Socket should be closed after closeSocket() is called"
        )
    }

    @Test
    fun testGetData() {
        assertNotNull(socketManager.getData(), "Data array should not be null")
    }

    @Test
    fun testSetPacket() {
        val data = ByteArray(100)
        val packet = DatagramPacket(data, data.size)
        socketManager.setPacket(packet)
        assertSame(packet, socketManager.getPacket(), "Packet should be set correctly")
    }

    @Test
    fun testGetPacket() {
        val packet = socketManager.getPacket()
        assertNotNull(packet, "Packet should not be null")
    }

    @Test
    fun testLoopbackUdpSendAndReceive() {
        // Bind a temporary receiver socket to an OS-assigned free port (0)
        DatagramSocket(0, loopbackAddress).use { receiverSocket ->
            receiverSocket.soTimeout = 2000 // 2-second timeout so test never hangs

            val payload = "KEY:^(%(+()))".toByteArray(StandardCharsets.UTF_8)
            val outgoingPacket = DatagramPacket(
                payload,
                payload.size,
                loopbackAddress,
                receiverSocket.localPort
            )

            socketManager.setPacket(outgoingPacket)
            socketManager.getSocket().send(socketManager.getPacket())

            val receiveBuffer = ByteArray(1024)
            val incomingPacket = DatagramPacket(receiveBuffer, receiveBuffer.size)
            receiverSocket.receive(incomingPacket)

            val receivedBytes = incomingPacket.data.copyOf(incomingPacket.length)
            assertArrayEquals(
                payload,
                receivedBytes,
                "Received UDP payload should match sent bytes"
            )
            assertEquals("KEY:^(%(+()))", String(receivedBytes, StandardCharsets.UTF_8))
        }
    }

    @Test
    fun testCloseSocket_IsIdempotent() {
        socketManager.closeSocket()
        socketManager.closeSocket()
        assertTrue(socketManager.getRawSocket().isClosed)
    }

    @Test
    fun testGetSocket_ReopensWhenClosed() {
        val originalSocket = socketManager.getRawSocket()
        socketManager.closeSocket()
        assertTrue(originalSocket.isClosed, "Original socket should be closed")

        // Calling getSocket() should detect isClosed and initialize a new open socket
        val reopenedSocket = socketManager.getSocket()
        assertNotNull(reopenedSocket)
        assertTrue(!reopenedSocket.isClosed, "getSocket() should return a newly opened socket")
    }

    @Test
    fun testSendOnClosedRawSocket_ThrowsSocketException() {
        socketManager.closeSocket()

        val payload = "PING".toByteArray(StandardCharsets.UTF_8)
        val packet = DatagramPacket(payload, payload.size, loopbackAddress, 9999)

        assertThrows(SocketException::class.java) {
            socketManager.getRawSocket().send(packet)
        }
    }
}
