package com.example.dairemote_app.utils

import com.example.dairemote_app.HostSearchCallback
import java.io.IOException
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetAddress
import java.net.SocketTimeoutException
import java.util.concurrent.Executors

/** Finds desktop hosts by UDP broadcast, on a socket of its own. */
object HostDiscovery {
    private const val BROADCAST_ADDRESS = "255.255.255.255"
    private const val FIRST_REPLY_TIMEOUT_MS = 3000
    private const val NEXT_REPLY_TIMEOUT_MS = 75
    private const val RECEIVE_SIZE = 1024

    private val executor = Executors.newSingleThreadExecutor()

    fun search(message: String, callback: HostSearchCallback) {
        executor.execute {
            try {
                val hosts = broadcast(message)
                if (hosts.isEmpty()) callback.onError("No hosts found") else callback.onHostFound(
                    hosts
                )
            } catch (e: IOException) {
                callback.onError(e.message ?: "Host search failed")
            }
        }
    }

    private fun broadcast(message: String): List<String> = DatagramSocket().use { socket ->
        socket.broadcast = true
        val request = "$message ${ConnectionManager.getDeviceName()}".toByteArray()
        val target = InetAddress.getByName(BROADCAST_ADDRESS)
        socket.send(DatagramPacket(request, request.size, target, ConnectionManager.getPort()))
        socket.soTimeout = FIRST_REPLY_TIMEOUT_MS

        val hosts = mutableListOf<String>()
        try {
            while (true) {
                val reply = DatagramPacket(ByteArray(RECEIVE_SIZE), RECEIVE_SIZE)
                socket.receive(reply) // Ends the loop by timing out
                if (String(reply.data, 0, reply.length).contains("Hello, I'm")) {
                    reply.address.hostAddress?.let { hosts.add(it) }
                    socket.soTimeout = NEXT_REPLY_TIMEOUT_MS
                }
            }
        } catch (ignored: SocketTimeoutException) {
        }
        hosts
    }
}