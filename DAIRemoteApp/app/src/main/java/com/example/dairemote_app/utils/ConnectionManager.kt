package com.example.dairemote_app.utils

import android.os.Build
import com.example.dairemote_app.viewmodels.ConnectionViewModel
import java.io.IOException
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetAddress
import java.util.Arrays
import java.util.concurrent.ExecutorService
import java.util.concurrent.Executors
import java.util.concurrent.TimeUnit
import java.util.concurrent.atomic.AtomicBoolean

private const val MAX_RETRIES = 3
private const val INITIAL_RETRY_DELAY_MS = 500L
private const val SOCKET_TIMEOUT_MS = 5000L
private const val SHUTDOWN_SEND_TIMEOUT_MS = 200L
private const val RECONNECT_WINDOW_MS = 30_000L // The one limit for every kind of reconnect
private const val RECONNECT_REPLY_TIMEOUT_MS = 2000

class ConnectionManager(
    serverAddress: String,
    private val connectionViewModel: ConnectionViewModel?
) {
    private var validAddress = false

    @Volatile
    private var closed = false // Set by shutdown(), so a running reconnect gives up
    private var hostName: String? = null
    private var hostAudioList: String? = null
    private var hostDisplayProfileList: String? = null

    init {
        try {
            setServerAddress(InetAddress.getByName(serverAddress))
            validAddress = true
        } catch (ignored: Exception) {
        }
    }

    fun setConnectionEstablished(status: Boolean) {
        connectionEstablished.set(status)
    }

    fun getConnectionEstablished(): Boolean = connectionEstablished.get()

    fun getHostAudioList(): String? = this.hostAudioList

    fun getHostDisplayProfilesList(): String? = this.hostDisplayProfileList

    fun setHostName(name: String?) {
        this.hostName = name
    }

    fun getHostName(): String = hostName?.substring("HostName: ".length) ?: ""

    // Wait for server response
    private fun waitForResponse(timeout: Int) {
        try {
            getUDPSocket().soTimeout = timeout
            receiveData()
            getUDPSocket().soTimeout = 75

            setServerResponse(String(receivePacket.data, 0, receivePacket.length))
        } catch (ignored: Exception) {
            setServerResponse("")
        }
    }

    private inline fun runWithRetry(maxRetries: Int, block: (attempt: Int) -> Boolean): Boolean {
        var lastException: Exception? = null

        for (attempt in 0 until maxRetries) {
            try {
                return block(attempt)
            } catch (e: Exception) {
                lastException = e
                if (attempt < maxRetries - 1) {
                    Thread.sleep(INITIAL_RETRY_DELAY_MS * (attempt + 1))
                }
            }
        }

        throw lastException ?: IllegalStateException("No exception recorded")
    }

    fun connectToHost() {
        sendData("Connection requested by ${getDeviceName()}", getInetAddress())
    }

    // Returns true if approved, false if refused, and null if the host did not answer.
    private fun handshake(replyTimeoutMs: Int): Boolean? {
        setServerResponse("")
        connectToHost()
        waitForResponse(replyTimeoutMs)

        if (getServerResponse().equals("wait", ignoreCase = true)) {
            waitForApproval()
            if (!getServerResponse().equals("approved", ignoreCase = true)) return false
        }

        return when (getServerResponse()?.lowercase()) {
            "approved" -> {
                onApproved()
                !closed
            }

            "declined" -> false
            else -> null
        }
    }

    // First connection. The lock stops other requests from reading the handshake replies.
    fun initializeConnection(): Boolean = synchronized(requestLock) {
        // Without this, a bad address would connect to the previous host
        if (!validAddress) return false

        runWithRetry(MAX_RETRIES) { attempt ->
            if (closed) return false
            try {
                val approved = handshake((SOCKET_TIMEOUT_MS * (attempt + 1)).toInt())
                    ?: throw IOException("Invalid server response ${getServerResponse()}")
                if (!approved) resetConnectionManager()
                approved
            } catch (e: Exception) {
                if (attempt == MAX_RETRIES - 1) {
                    resetConnectionManager()
                }
                throw e
            }
        }
    }

    // Asks often until the window ends, so a returning host is picked up quickly.
    fun reconnect(): Boolean = synchronized(requestLock) {
        if (!validAddress) return false

        val deadline = System.nanoTime() + TimeUnit.MILLISECONDS.toNanos(RECONNECT_WINDOW_MS)
        while (!closed && System.nanoTime() < deadline) {
            try {
                val approved = handshake(RECONNECT_REPLY_TIMEOUT_MS)
                if (approved != null) {
                    if (!approved) resetConnectionManager()
                    return approved
                }
            } catch (e: IOException) {
                Thread.sleep(RECONNECT_REPLY_TIMEOUT_MS.toLong()) // No network yet
            }
        }
        resetConnectionManager()
        false
    }

    private fun onApproved() {
        if (closed) return
        connectionViewModel?.let { ConnectionMonitor.getInstance(this, it) }
        setConnectionEstablished(true)
        connectionViewModel?.markConnected()
    }

    private fun waitForApproval() {
        var approvalTimeout = 0
        setServerResponse("")
        while (getServerResponse().isNullOrEmpty() && approvalTimeout <= 5) {
            waitForResponse(10000)
            approvalTimeout++
        }
    }

    // Send message to the server
    fun sendHostMessage(msg: String): Boolean = sendHostMessage(msg, getInetAddress())

    fun sendHostMessage(msg: String, inetAddress: InetAddress): Boolean {
        if (!getConnectionEstablished()) return false
        sender.execute { sendQuietly(msg, inetAddress) }
        return true
    }

    private fun sendQuietly(message: String, inetAddress: InetAddress) {
        try {
            sendData(message, inetAddress)
        } catch (ignored: Exception) {
        }
    }

    // Returns the reply that starts with replyPrefix, or null after five attempts.
    private fun hostRequester(replyPrefix: String, request: String): String? =
        synchronized(requestLock) {
            repeat(5) {
                sendQuietly(request, getInetAddress())
                waitForResponse(5000)
                val response = getServerResponse()
                if (response != null && response.startsWith(replyPrefix)) return response
            }
            null
        }

    // Retrieve audio devices from host
    fun requestHostAudioDevices(): Boolean {
        hostAudioList = hostRequester("AudioDevices", "AUDIO Devices") ?: return false
        return true
    }

    // Retrieve display profiles from host
    fun requestHostDisplayProfiles(): Boolean {
        hostDisplayProfileList =
            hostRequester("DisplayProfiles", "DISPLAY Profiles") ?: return false
        return true
    }

    fun resetConnectionManager() {
        setConnectionEstablished(false)
        setServerResponse(null)
        setHostName(null)
    }

    // Shutdown the connection
    fun shutdown() {
        closed = true
        connectionViewModel?.let {
            ConnectionMonitor.getInstance(this, it).shutDownHeartbeat()
            it.updateConnectionState(false)
            it.setReconnecting(false)
        }
        if (getConnectionEstablished()) {
            val address = getInetAddress()
            try {
                // Wait, so that the message leaves before the socket closes
                sender.submit { sendQuietly("Shutdown requested", address) }
                    .get(SHUTDOWN_SEND_TIMEOUT_MS, TimeUnit.MILLISECONDS)
            } catch (ignored: Exception) {
            }
        }
        resetConnectionManager()
        closeUDPSocket()
    }

    fun closeUDPSocket() {
        if (!getUDPSocket().isClosed) {
            getUDPSocket().close()
        }
    }

    companion object {
        // One thread, so input arrives in the order it was made. It lives as long as the app.
        private val sender: ExecutorService = Executors.newSingleThreadExecutor()
        private val requestLock = Any()
        private val connectionEstablished = AtomicBoolean(false)
        private var serverResponse: String? = null
        private lateinit var inetAddress: InetAddress
        private const val SERVER_PORT = 9416

        private var receiveData: ByteArray = ByteArray(1024)
        private var receivePacket: DatagramPacket = DatagramPacket(receiveData, receiveData.size)
        private var udpSocket: DatagramSocket = DatagramSocket()

        fun getUDPSocket(): DatagramSocket {
            if (udpSocket.isClosed) {
                udpSocket = DatagramSocket()
            }
            return udpSocket
        }

        fun setServerAddress(address: InetAddress) {
            inetAddress = address
        }

        fun getInetAddress(): InetAddress = inetAddress

        fun getPort(): Int = SERVER_PORT

        private fun setServerResponse(response: String?) {
            serverResponse = response
        }

        fun getServerResponse(): String? = serverResponse

        @Throws(IOException::class)
        fun sendData(message: String, address: InetAddress?) {
            val bytes = message.toByteArray()
            getUDPSocket().send(DatagramPacket(bytes, bytes.size, address, getPort()))
        }

        @Throws(IOException::class)
        fun receiveData() {
            // Clear prior data
            Arrays.fill(receiveData, 0.toByte())
            getUDPSocket().receive(receivePacket)
        }

        // Utility to get the device name
        fun getDeviceName(): String {
            val manufacturer = Build.MANUFACTURER
            val model = Build.MODEL
            return if (model.startsWith(manufacturer)) {
                model
            } else {
                "$manufacturer $model"
            }
        }
    }
}