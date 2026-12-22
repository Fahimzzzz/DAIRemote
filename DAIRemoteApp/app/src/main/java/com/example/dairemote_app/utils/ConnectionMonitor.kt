package com.example.dairemote_app.utils

import androidx.lifecycle.viewModelScope
import com.example.dairemote_app.viewmodels.ConnectionViewModel
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

private var HEARTBEAT_INTERVAL_MS = 5000L
private var HEARTBEAT_TIMEOUT_MS: Int = 1000
private var MAX_MISSED_HEARTBEATS = 3

class ConnectionMonitor(
    private var connectionManager: ConnectionManager,
    private val viewModel: ConnectionViewModel
) {
    private var heartbeatSocket: SocketManager? = null
    private var heartbeatJob: Job? = null

    fun getConnectionManager(): ConnectionManager {
        return this.connectionManager
    }

    fun setConnectionManager(manager: ConnectionManager) {
        this.connectionManager = manager
    }

    fun setHeartbeatInterval(intervalMs: Long) {
        HEARTBEAT_INTERVAL_MS = intervalMs
    }

    fun setHeartbeatTimeout(timeoutMs: Int) {
        HEARTBEAT_TIMEOUT_MS = timeoutMs
    }

    fun setHeartbeatMaxMissed(maxMissed: Int) {
        MAX_MISSED_HEARTBEATS = maxMissed
    }

    private enum class HeartbeatStatus {
        ACK,
        RECONNECT_REQUIRED,
        FAILED
    }

    fun startHeartbeat(scope: CoroutineScope, delayMs: Int = 250) {
        stopHeartbeat()

        try {
            val inetAddress = ConnectionManager.getInetAddress()
            val port = ConnectionManager.getPort()
            heartbeatSocket = SocketManager(inetAddress, port)
        } catch (e: Exception) {
            handleConnectionLoss()
            return
        }

        heartbeatJob = scope.launch(Dispatchers.IO) {
            if (delayMs > 0) {
                delay(delayMs.toLong())
            }

            var missedHeartbeats = 0

            while (isActive && connectionManager.getConnectionEstablished()) {
                when (sendHeartbeat()) {
                    HeartbeatStatus.ACK -> {
                        //Log.d("Heartbeat", "ACK received")
                        missedHeartbeats = 0
                        delay(HEARTBEAT_INTERVAL_MS)
                    }

                    HeartbeatStatus.RECONNECT_REQUIRED -> {
                        // Desktop notified session dropped; attempt immediate re-handshake
                        //Log.d("Heartbeat", "ReconnectRequired received")
                        val reconnected = viewModel.tryReconnect()
                        if (reconnected) {
                            missedHeartbeats = 0
                            delay(HEARTBEAT_INTERVAL_MS)
                        } else {
                            withContext(Dispatchers.Main) {
                                handleConnectionLoss()
                            }
                            break
                        }
                    }

                    HeartbeatStatus.FAILED -> {
                        missedHeartbeats++
                        //Log.d("Heartbeat", "Heartbeat failed")
                        if (missedHeartbeats >= MAX_MISSED_HEARTBEATS) {
                            withContext(Dispatchers.Main) {
                                handleConnectionLoss()
                            }
                            break
                        }
                        delay(250L)
                    }
                }
            }
        }
    }

    fun startHeartbeat(delay: Int) {
        startHeartbeat(viewModel.viewModelScope, delay)
    }

    private suspend fun sendHeartbeat(): HeartbeatStatus = withContext(Dispatchers.IO) {
        try {
            val socket = heartbeatSocket ?: return@withContext HeartbeatStatus.FAILED
            socket.sendData("DroidHeartBeat")
            val response = socket.waitForResponse(HEARTBEAT_TIMEOUT_MS)
            heartbeatResponse = response

            when {
                response.equals("HeartBeat Ack", ignoreCase = true) -> HeartbeatStatus.ACK
                response.equals(
                    "ReconnectRequired",
                    ignoreCase = true
                ) -> HeartbeatStatus.RECONNECT_REQUIRED

                else -> HeartbeatStatus.FAILED
            }
        } catch (e: Exception) {
            HeartbeatStatus.FAILED
        }
    }

    private fun handleConnectionLoss() {
        viewModel.updateConnectionState(false)
        shutDownHeartbeat()
        connectionManager.resetConnectionManager()
        connectionManager.closeUDPSocket()
    }

    fun stopHeartbeat() {
        //Log.d("Heartbeat", "Stopping")
        heartbeatJob?.cancel()
        heartbeatJob = null
    }

    fun shutDownHeartbeat() {
        stopHeartbeat()
        try {
            heartbeatSocket?.closeSocket()
        } catch (ignored: Exception) {
        }
        heartbeatSocket = null
    }

    companion object {
        @Volatile
        private var connectionMonitorInstance: ConnectionMonitor? = null
        private var heartbeatResponse: String? = null

        fun getInstance(
            manager: ConnectionManager,
            viewModel: ConnectionViewModel
        ): ConnectionMonitor {
            val instance = connectionMonitorInstance
            if (instance == null || instance.connectionManager != manager) {
                synchronized(this) {
                    val newInstance = ConnectionMonitor(manager, viewModel)
                    connectionMonitorInstance = newInstance
                    return newInstance
                }
            }
            return instance
        }

        fun resetInstance() {
            synchronized(this) {
                connectionMonitorInstance?.shutDownHeartbeat()
                connectionMonitorInstance = null
            }
        }

        fun setHeartbeatResponse(response: String?) {
            heartbeatResponse = response
        }

        fun getHeartbeatResponse(): String? {
            return heartbeatResponse
        }
    }
}