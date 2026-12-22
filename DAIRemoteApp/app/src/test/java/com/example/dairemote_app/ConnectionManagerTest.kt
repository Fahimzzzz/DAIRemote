package com.example.dairemote_app

import com.example.dairemote_app.utils.ConnectionManager
import com.example.dairemote_app.viewmodels.ConnectionViewModel
import org.junit.jupiter.api.AfterEach
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.BeforeEach
import org.junit.jupiter.api.Test

internal class ConnectionManagerTest {
    private lateinit var connectionManager: ConnectionManager
    private lateinit var viewModel: ConnectionViewModel

    @BeforeEach
    fun setup() {
        connectionManager = ConnectionManager("192.168.1.1", null)
    }

    @AfterEach
    fun cleanup() {
        connectionManager.resetConnectionManager()
    }

    @Test
    fun test_getHostAddress_Initialization() {
        assertEquals(
            "192.168.1.1",
            ConnectionManager.getInetAddress().toString().drop(1),
            "Testing GetServerAddress() after initialization with '192.168.1.1'"
        )
    }

    @Test
    fun test_setHostName_PC() {
        connectionManager.setHostName("HostName: PC")
        assertEquals(
            "PC",
            connectionManager.getHostName(),
            "Testing SetHostName() with 'PC'"
        )
    }

    @Test
    fun test_getHostName_PC2() {
        connectionManager.setHostName("HostName: PC2")
        assertEquals(
            "PC2",
            connectionManager.getHostName(),
            "Testing GetHostName() with 'PC2'"
        )
    }

    @Test
    fun test_getHostName_Empty() {
        connectionManager.setHostName("HostName: ")
        assertEquals(
            "",
            connectionManager.getHostName(),
            "Testing GetHostName() with no name"
        )
    }

    @Test
    fun test_setHostName_WithColonsAndSpaces() {
        connectionManager.setHostName("HostName: Gaming PC: Living Room")
        assertEquals("Gaming PC: Living Room", connectionManager.getHostName())
    }

    @Test
    fun test_resetConnectionManager_ClearsHostName() {
        connectionManager.setHostName("HostName: Desktop")
        connectionManager.resetConnectionManager()
        assertEquals("", connectionManager.getHostName())
    }
}