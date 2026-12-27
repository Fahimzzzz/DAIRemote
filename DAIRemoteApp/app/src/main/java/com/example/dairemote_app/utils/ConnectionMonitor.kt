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
private const val RETRY_DELAY_MS = 250L
private const val RESTART_DELAY_MS = 1000 // Lets the old desktop process exit

class ConnectionMonitor(
    private var connectionManager: ConnectionManager,
    private val viewModel: ConnectionViewModel
) {
    private var heartbeatSocket: SocketManager? = null
    private var heartbeatJob: Job? = null

    fun getConnectionManager(): ConnectionManager = this.connectionManager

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

    private enum class HeartbeatStatus { ACK, RECONNECT_REQUIRED, FAILED }

    fun startHeartbeat(scope: CoroutineScope, delayMs: Int = 250, reconnectFirst: Boolean = false) {
        shutDownHeartbeat() // Also closes the previous socket

        try {
            heartbeatSocket =
                SocketManager(ConnectionManager.getInetAddress(), ConnectionManager.getPort())
        } catch (e: Exception) {
            handleConnectionLoss()
            return
        }

        heartbeatJob = scope.launch(Dispatchers.IO) {
            if (delayMs > 0) {
                delay(delayMs.toLong())
            }

            var missedHeartbeats = 0
            // Also covers a reconnect that failed while the app was in the background
            var reconnectNow = reconnectFirst || !connectionManager.getConnectionEstablished()

            while (isActive) {
                if (!reconnectNow) {
                    val status = sendHeartbeat()
                    if (status == HeartbeatStatus.ACK) {
                        missedHeartbeats = 0
                        viewModel.setReconnecting(false)
                        delay(HEARTBEAT_INTERVAL_MS)
                        continue
                    }

                    if (status == HeartbeatStatus.FAILED && ++missedHeartbeats < MAX_MISSED_HEARTBEATS) {
                        delay(RETRY_DELAY_MS)
                        continue
                    }
                }

                // Session expired, host silent or restarting: reconnect before reporting a loss
                if (!viewModel.tryReconnect()) {
                    withContext(Dispatchers.Main) { handleConnectionLoss() }
                    break
                }
                reconnectNow = false
                missedHeartbeats = 0
                delay(HEARTBEAT_INTERVAL_MS)
            }
        }
    }

    fun restartHost() {
        connectionManager.sendHostMessage("RestartApplication")
        viewModel.setReconnecting(true)
        startHeartbeat(viewModel.viewModelScope, RESTART_DELAY_MS, reconnectFirst = true)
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
                response.equals("ReconnectRequired", ignoreCase = true) ->
                    HeartbeatStatus.RECONNECT_REQUIRED

                else -> HeartbeatStatus.FAILED
            }
        } catch (e: Exception) {
            HeartbeatStatus.FAILED
        }
    }

    private fun handleConnectionLoss() {
        viewModel.updateConnectionState(false)
        viewModel.setReconnecting(false)
        shutDownHeartbeat()
        connectionManager.resetConnectionManager()
        connectionManager.closeUDPSocket()
    }

    fun stopHeartbeat() {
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
        ): ConnectionMonitor = synchronized(this) {
            val current = connectionMonitorInstance
            if (current != null && current.connectionManager == manager) {
                current
            } else {
                current?.shutDownHeartbeat() // Never leave an old heartbeat running
                ConnectionMonitor(manager, viewModel).also { connectionMonitorInstance = it }
            }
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

        fun getHeartbeatResponse(): String? = heartbeatResponse
    }
}