package com.example.dairemote_app.utils

import android.view.View
import android.widget.GridLayout
import android.widget.TextView
import androidx.appcompat.widget.Toolbar
import com.example.dairemote_app.R

class KeyboardToolbar internal constructor(
    var moreOpts: View,
    private val modifiers: List<View>,
    private val keyboardTextInputView: TextView,
    private val keyboardToolbar: Toolbar,
    private val keyboardExtraBtnsLayout: GridLayout,
    private val p1RowsButtons: Array<TextView>,
    private val p2RowsButtons: Array<TextView>
) {
    private data class ModifierSpec(
        val keyComb: String,
        val displayText: String,
        val countParen: Boolean = true,
        var active: Boolean = false
    )

    private val modifierSpecs = linkedMapOf(
        R.id.winKey to ModifierSpec("WIN(", "Win("),
        R.id.fnKey to ModifierSpec("", "", countParen = false),
        R.id.altKey to ModifierSpec("%(", "Alt("),
        R.id.ctrlKey to ModifierSpec("^(", "Ctrl("),
        R.id.shiftKey to ModifierSpec("+(", "Shift(")
    )

    private val pages = listOf(p1RowsButtons, p2RowsButtons)
    private val keyCombination = StringBuilder()

    var modifierToggled = false
        private set

    private var parenthesesCount = 0
    private var currentPageIndex = 0

    val winActive get() = modifierSpecs[R.id.winKey]?.active == true
    val ctrlActive get() = modifierSpecs[R.id.ctrlKey]?.active == true
    val shiftActive get() = modifierSpecs[R.id.shiftKey]?.active == true
    val altActive get() = modifierSpecs[R.id.altKey]?.active == true
    val fnActive get() = modifierSpecs[R.id.fnKey]?.active == true

    fun getKeyboardToolbar(): Toolbar = keyboardToolbar
    fun getKeyboardTextView(): TextView = keyboardTextInputView
    fun getCurrentToolbarPage(): Int = currentPageIndex
    fun getKeyCombination(): String = keyCombination.toString()

    fun getKeys(page: Int): Array<String> = if (page == 0) P1_KEYS else P2_KEYS
    fun getButtons(page: Int): Array<TextView> = pages.getOrElse(page) { p1RowsButtons }

    fun nextToolbarPage(): Int {
        currentPageIndex = (currentPageIndex + 1) % pages.size
        return currentPageIndex
    }

    fun appendKeyCombination(character: Char) {
        keyCombination.append(character)
    }

    fun appendToKeyCombination(key: String, displayLabel: String = key) {
        keyCombination.append(key)
        keyboardTextInputView.append(displayLabel)
    }

    fun getParenthesesCount(): Int {
        return this.parenthesesCount
    }

    fun addParentheses() {
        if (parenthesesCount > 0) {
            repeat(parenthesesCount) { keyCombination.append(')') }
            parenthesesCount = 0
            keyboardTextInputView.text = ""
        }
    }

    fun toggleKeyboardToolbar(open: Boolean) {
        val targetVisibility = if (open) View.VISIBLE else View.GONE
        if (keyboardToolbar.visibility == targetVisibility) return

        keyboardToolbar.visibility = targetVisibility
        keyboardExtraBtnsLayout.visibility = targetVisibility
        if (open) {
            keyboardExtraSetRowVisibility(currentPageIndex)
        }
    }

    fun keyboardExtraSetRowVisibility(pageIndex: Int) {
        val activePage = if (pageIndex == 0) 0 else 1
        pages.forEachIndexed { idx, buttons ->
            val visibility = if (idx == activePage) View.VISIBLE else View.GONE
            buttons.forEach { it.visibility = visibility }
        }
    }

    fun keyboardToolbarModifier(viewID: Int): Boolean {
        if (viewID == R.id.moreOpt) return true

        val spec = modifierSpecs[viewID] ?: return false
        spec.active = !spec.active
        if (!spec.active) return false

        keyCombination.append(spec.keyComb)
        if (spec.displayText.isNotEmpty()) {
            keyboardTextInputView.append(spec.displayText)
        }
        if (spec.countParen) {
            parenthesesCount++
        }
        modifierToggled = true
        return true
    }

    fun setupButtonClickListeners(listener: View.OnClickListener) {
        pages.forEach { buttons -> buttons.forEach { it.setOnClickListener(listener) } }
        modifiers.forEach { it.setOnClickListener(listener) }
    }

    fun resetKeyboardModifiers() {
        modifierSpecs.values.forEach { it.active = false }
        modifierToggled = false
        parenthesesCount = 0
        keyCombination.clear()
    }

    companion object {
        private val P1_KEYS = arrayOf(
            "{INS}", "{DEL}", "{PRTSC}", "{TAB}", "{UP}", "{ESC}",
            "UP", "DOWN", "MUTE", "{LEFT}", "{DOWN}", "{RIGHT}"
        )
        private val P2_KEYS = arrayOf(
            "{F1}", "{F2}", "{F3}", "{F4}", "{F5}", "{F6}",
            "{F7}", "{F8}", "{F9}", "{F10}", "{F11}", "{F12}"
        )
    }
}