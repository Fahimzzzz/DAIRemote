package com.example.dairemote_app.utils

import com.example.dairemote_app.viewmodels.ConnectionViewModel.AudioState
import com.example.dairemote_app.viewmodels.Result

/** Parses the text replies sent by the desktop host. */
object HostResponseParser {
    private const val AUDIO_PREFIX = "AudioDevices: "
    private const val VOLUME_PREFIX = "Volume: "
    private const val DEFAULT_DEVICE_PREFIX = "DefaultAudioDevice: "
    private const val MUTE_PREFIX = "Mute: "
    private const val DISPLAY_PREFIX = "DisplayProfiles: "

    /** Returns null if the reply is not an audio device reply. */
    fun parseAudioState(response: String): AudioState? {
        if (!response.startsWith(AUDIO_PREFIX)) return null

        val parts = response.split("|")
        if (parts.size < 4) return null

        val devices = splitList(parts[0].substring(AUDIO_PREFIX.length))
        return AudioState(
            devices = devices.ifEmpty { listOf("No audio devices") },
            defaultDevice = parts[2].substring(DEFAULT_DEVICE_PREFIX.length),
            currentVolume = parts[1].substring(VOLUME_PREFIX.length).toIntOrNull() ?: 100,
            isMuted = parts[3].substring(MUTE_PREFIX.length).equals("true", ignoreCase = true),
            isLoading = false
        )
    }

    fun parseDisplayProfiles(response: String): Result<List<String>> {
        if (!response.startsWith(DISPLAY_PREFIX)) return Result.error("Invalid response format")

        val profiles = splitList(response.substring(DISPLAY_PREFIX.length))
        return Result.success(profiles.ifEmpty { listOf("No display profiles") })
    }

    private fun splitList(text: String): List<String> = text.split(",").filter { it.isNotBlank() }
}
