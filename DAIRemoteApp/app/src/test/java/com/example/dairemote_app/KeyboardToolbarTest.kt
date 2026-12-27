package com.example.dairemote_app

import android.view.View
import android.widget.GridLayout
import android.widget.TextView
import androidx.appcompat.widget.Toolbar
import com.example.dairemote_app.utils.KeyboardToolbar
import org.junit.jupiter.api.AfterEach
import org.junit.jupiter.api.Assertions
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertFalse
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.BeforeEach
import org.junit.jupiter.api.Test
import org.junit.jupiter.params.ParameterizedTest
import org.junit.jupiter.params.provider.Arguments
import org.junit.jupiter.params.provider.MethodSource
import org.mockito.Mock
import org.mockito.Mockito
import org.mockito.Mockito.`when`
import org.mockito.MockitoAnnotations
import java.util.stream.Stream

internal class KeyboardToolbarTest {
    private var result = false

    @Mock
    private lateinit var mockToolbar: Toolbar

    @Mock
    private lateinit var mockGridLayout: GridLayout

    @Mock
    private lateinit var mockTextView: TextView

    @Mock
    private lateinit var mockMoreOpts: View

    @Mock
    private lateinit var mockWinKey: View

    @Mock
    private lateinit var mockCtrlKey: View

    @Mock
    private lateinit var mockAltKey: View

    @Mock
    private lateinit var mockShiftKey: View

    @Mock
    private lateinit var mockFnKey: View

    private lateinit var keyboardToolbar: KeyboardToolbar

    @BeforeEach
    fun setUp() {
        MockitoAnnotations.openMocks(this)

        // Mock button arrays
        val mockPage1Buttons = arrayOf(
            Mockito.mock(TextView::class.java),
            Mockito.mock(TextView::class.java)
        )
        val mockPage2Buttons = arrayOf(
            Mockito.mock(TextView::class.java),
            Mockito.mock(TextView::class.java)
        )

        // Configure mock views to return their IDs when getId() is called
        `when`(mockMoreOpts.id).thenReturn(R.id.moreOpt)
        `when`(mockWinKey.id).thenReturn(R.id.winKey)
        `when`(mockCtrlKey.id).thenReturn(R.id.ctrlKey)
        `when`(mockAltKey.id).thenReturn(R.id.altKey)
        `when`(mockShiftKey.id).thenReturn(R.id.shiftKey)
        `when`(mockFnKey.id).thenReturn(R.id.fnKey)

        // Create instance of KeyboardToolbar with mock Views
        keyboardToolbar = KeyboardToolbar(
            moreOpts = mockMoreOpts,    // More options button
            modifiers = listOf(
                mockWinKey,      // Win key
                mockFnKey,       // Fn key
                mockAltKey,      // Alt key
                mockCtrlKey,     // Ctrl key
                mockShiftKey,    // Shift key
                mockTextView,    // Mock TextView for keyboard text input
            ),
            keyboardTextInputView = mockTextView,
            keyboardToolbar = mockToolbar,     // Mock Toolbar
            keyboardExtraBtnsLayout = mockGridLayout,  // Mock GridLayout for toolbar layout
            p1RowsButtons = mockPage1Buttons,// Mock buttons for page 1
            p2RowsButtons = mockPage2Buttons // Mock buttons for page 2
        )
    }

    @AfterEach
    fun cleanup() {
        keyboardToolbar.resetKeyboardModifiers()
    }

    @Test
    fun testKeyboardToolbarInitialization() {
        Assertions.assertNotNull(
            keyboardToolbar,
            "Ensuring keyboard toolbar is not null after initialization."
        )
        assertEquals(
            mockTextView,
            keyboardToolbar.getKeyboardTextView(),
            "Ensuring keyboard toolbar has access to TextView."
        )
        assertEquals(
            mockToolbar,
            keyboardToolbar.getKeyboardToolbar(),
            "Ensuring keyboard toolbar has access to regular toolbar."
        )
    }

    @Test
    fun testNextToolbarPage() {
        Assertions.assertEquals(
            0,
            keyboardToolbar.getCurrentToolbarPage(),
            "Testing GetCurrentToolbarPage(), ensuring start on page 0."
        )

        var nextPage = keyboardToolbar.nextToolbarPage()
        Assertions.assertEquals(1, nextPage, "Testing NextToolbarPage(), ensuring on page 1.")

        nextPage = keyboardToolbar.nextToolbarPage()
        Assertions.assertEquals(
            0,
            nextPage,
            "Testing NextToolbarPage(), ensuring last page circles to the beginning."
        )
    }

    @Test
    fun testKeyboardToolbarModifier_AddedModifier() {
        result = keyboardToolbar.keyboardToolbarModifier(R.id.ctrlKey)

        assertTrue(
            result,
            "Testing KeyboardToolbarModifier() to ensure it is accepting modifier keys, Ctrl Key in this case."
        )
        assertTrue(
            keyboardToolbar.getKeyCombination().contains("^("),
            "Testing KeyboardToolbarModifier() to ensure it is appending modifiers to keyCombination."
        )
        Assertions.assertEquals(
            1,
            keyboardToolbar.getParenthesesCount(),
            "Testing KeyboardToolbarModifier() to ensure it is appending modifiers to keyCombination."
        )
    }

    @Test
    fun testKeyboardToolbarModifier_RemovedModifier() {
        result = keyboardToolbar.keyboardToolbarModifier(R.id.ctrlKey)
        result = keyboardToolbar.keyboardToolbarModifier(R.id.ctrlKey)

        assertFalse(
            result,
            "Testing KeyboardToolbarModifier() to ensure it is removing modifier keys that are already present."
        )
    }

    @ParameterizedTest(name = "{2} -> {1}")
    @MethodSource("modifierPrefixCases")
    fun testModifierKeys_ProduceExpectedPrefixes(
        keyId: Int,
        expectedPrefix: String,
        label: String
    ) {
        assertTrue(keyboardToolbar.keyboardToolbarModifier(keyId))
        assertEquals(expectedPrefix, keyboardToolbar.getKeyCombination())
    }

    @Test
    fun testMultipleModifiers_StackingAndSendLifecycle() {
        // 1. Stack Ctrl -> Alt -> Shift in first-come, first-served order
        assertTrue(keyboardToolbar.keyboardToolbarModifier(R.id.ctrlKey))
        assertTrue(keyboardToolbar.keyboardToolbarModifier(R.id.altKey))
        assertTrue(keyboardToolbar.keyboardToolbarModifier(R.id.shiftKey))

        assertEquals("^(%(+(", keyboardToolbar.getKeyCombination())
        assertEquals(3, keyboardToolbar.getParenthesesCount())

        // 2. Toggling off any active modifier returns false while keeping the chord intact for sending
        assertFalse(keyboardToolbar.keyboardToolbarModifier(R.id.altKey))
        assertEquals("^(%(+(", keyboardToolbar.getKeyCombination())
        assertEquals(3, keyboardToolbar.getParenthesesCount())

        // 3. Closing parentheses and resetting prepares the toolbar for the next input
        keyboardToolbar.addParentheses()
        assertEquals("^(%(+()))", keyboardToolbar.getKeyCombination())

        keyboardToolbar.resetKeyboardModifiers()
        assertEquals("", keyboardToolbar.getKeyCombination())
        assertEquals(0, keyboardToolbar.getParenthesesCount())
    }

    @Test
    fun testInvalidModifierId_DoesNotAlterState() {
        val result = keyboardToolbar.keyboardToolbarModifier(-1)
        assertFalse(result)
        assertEquals(0, keyboardToolbar.getParenthesesCount())
        assertEquals("", keyboardToolbar.getKeyCombination())
    }

    companion object {
        @JvmStatic
        fun modifierPrefixCases(): Stream<Arguments> = Stream.of(
            Arguments.of(R.id.altKey, "%(", "Alt"),
            Arguments.of(R.id.shiftKey, "+(", "Shift"),
            Arguments.of(R.id.winKey, "WIN(", "Win")
        )
    }
}