package com.example.dairemote_app.viewmodels

import android.content.Context
import androidx.lifecycle.LiveData
import androidx.lifecycle.MutableLiveData
import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.example.dairemote_app.HostSearchCallback
import com.example.dairemote_app.utils.ConnectionManager
import com.example.dairemote_app.utils.HostDiscovery
import com.example.dairemote_app.utils.HostResponseParser
import com.example.dairemote_app.utils.SharedPrefsHelper
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

class ConnectionViewModel : ViewModel() {
    // LiveData for connection state
    private val _connectionState = MutableLiveData<Boolean>()
    val connectionState: LiveData<Boolean> = _connectionState

    var connectionManager: ConnectionManager? = null

    private val _reconnecting = MutableLiveData<Boolean>()
    val reconnecting: LiveData<Boolean> = _reconnecting

    private val _displayProfiles = MutableLiveData<Result<List<String>>>()
    val displayProfiles: LiveData<Result<List<String>>> = _displayProfiles

    private val _audioState = MutableLiveData<AudioState>()
    val audioState: LiveData<AudioState> = _audioState

    data class AudioState(
        val devices: List<String> = emptyList(),
        val defaultDevice: String = "",
        val currentVolume: Int = 100,
        val isMuted: Boolean = false,
        val isLoading: Boolean = false,
        val error: String? = null
    )

    fun updateConnectionState(isConnected: Boolean) {
        _connectionState.value = isConnected
    }

    // postValue, because these are called from background threads too
    fun markConnected() = _connectionState.postValue(true)

    fun setReconnecting(active: Boolean) = _reconnecting.postValue(active)

    fun getSavedHost(context: Context): String? {
        return SharedPrefsHelper(context).getLastConnectedHost()
    }

    sealed class HostSearchResult {
        data class Success(val hosts: List<String>) : HostSearchResult()
        data class Error(val message: String) : HostSearchResult()
    }

    fun messageHost(message: String): Boolean {
        val manager = connectionManager ?: return false
        viewModelScope.launch(Dispatchers.IO) {
            val sentSuccessfully = try {
                manager.sendHostMessage(message)
            } catch (e: Exception) {
                false
            }
            // Input made while reconnecting is dropped, not treated as a lost connection
            if (!sentSuccessfully && _reconnecting.value != true) {
                withContext(Dispatchers.Main) {
                    updateConnectionState(false)
                }
            }
        }
        return true
    }

    suspend fun tryReconnect(): Boolean = withContext(Dispatchers.IO) {
        val manager = connectionManager ?: return@withContext false
        setReconnecting(true)
        try {
            manager.reconnect()
        } catch (e: Exception) {
            false
        } finally {
            setReconnecting(false)
        }
    }

    // Search for hosts in the background
    fun searchForHosts(message: String = "Hello, I'm"): LiveData<HostSearchResult> {
        val result = MutableLiveData<HostSearchResult>()

        viewModelScope.launch {
            withContext(Dispatchers.IO) {
                HostDiscovery.search(message, object : HostSearchCallback {
                    override fun onHostFound(serverIps: List<String>) {
                        result.postValue(HostSearchResult.Success(serverIps.distinct()))
                    }

                    override fun onError(error: String) {
                        result.postValue(HostSearchResult.Error(error))
                    }
                })
            }
        }

        return result
    }

    fun requestAudioDevices() {
        viewModelScope.launch {
            _audioState.value = _audioState.value?.copy(isLoading = true, error = null)

            try {
                val success = withContext(Dispatchers.IO) {
                    connectionManager?.requestHostAudioDevices()
                }

                if (success == true) {
                    val response = connectionManager?.getHostAudioList().orEmpty()
                    HostResponseParser.parseAudioState(response)?.let { _audioState.value = it }
                } else {
                    _audioState.value = _audioState.value?.copy(
                        error = "Connection lost",
                        isLoading = false
                    )
                }
            } catch (e: Exception) {
                _audioState.value = _audioState.value?.copy(
                    error = "Failed to get audio devices",
                    isLoading = false
                )
            }
        }
    }

    fun requestDisplayProfiles() {
        viewModelScope.launch {
            _displayProfiles.value = Result.loading()

            try {
                val success = withContext(Dispatchers.IO) {
                    connectionManager?.requestHostDisplayProfiles()
                }

                if (success == true) {
                    val response = connectionManager?.getHostDisplayProfilesList().orEmpty()
                    _displayProfiles.value = HostResponseParser.parseDisplayProfiles(response)
                } else {
                    _displayProfiles.value = Result.error("Connection lost")
                }
            } catch (e: Exception) {
                _displayProfiles.value = Result.error("Failed to get display profiles")
            }
        }
    }

    // Cleanup
    override fun onCleared() {
        connectionManager?.shutdown()
        updateConnectionState(false)
    }
}

sealed class Result<T> {
    data class Success<T>(val data: T) : Result<T>()
    data class Error<T>(val message: String) : Result<T>()
    class Loading<T> : Result<T>()

    companion object {
        fun <T> success(data: T): Result<T> = Success(data)
        fun <T> error(message: String): Result<T> = Error(message)
        fun <T> loading(): Result<T> = Loading()
    }
}