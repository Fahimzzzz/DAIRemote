package com.example.dairemote_app.fragments

import android.annotation.SuppressLint
import android.content.Context
import android.graphics.Color
import android.graphics.Rect
import android.os.Bundle
import android.text.Editable
import android.text.TextWatcher
import android.view.KeyEvent
import android.view.LayoutInflater
import android.view.View
import android.view.ViewGroup
import android.view.ViewTreeObserver
import android.view.inputmethod.EditorInfo
import android.view.inputmethod.InputMethodManager
import android.widget.Button
import android.widget.ImageButton
import android.widget.ImageView
import android.widget.SeekBar
import android.widget.SeekBar.OnSeekBarChangeListener
import android.widget.TextView
import android.widget.Toast
import androidx.constraintlayout.widget.ConstraintLayout
import androidx.core.content.ContextCompat
import androidx.core.view.isGone
import androidx.core.view.isVisible
import androidx.fragment.app.Fragment
import androidx.lifecycle.DefaultLifecycleObserver
import androidx.lifecycle.LifecycleOwner
import androidx.lifecycle.ProcessLifecycleOwner
import androidx.lifecycle.ViewModelProvider
import androidx.recyclerview.widget.LinearLayoutManager
import androidx.recyclerview.widget.RecyclerView
import com.example.dairemote_app.R
import com.example.dairemote_app.databinding.FragmentInteractionBinding
import com.example.dairemote_app.utils.AudioRecyclerAdapter
import com.example.dairemote_app.utils.BackspaceEditText
import com.example.dairemote_app.utils.ConnectionMonitor
import com.example.dairemote_app.utils.DisplayProfilesRecyclerAdapter
import com.example.dairemote_app.utils.Haptics
import com.example.dairemote_app.utils.KeyboardToolbar
import com.example.dairemote_app.utils.ReconnectingIndicator
import com.example.dairemote_app.utils.SharedPrefsHelper
import com.example.dairemote_app.utils.TouchpadController
import com.example.dairemote_app.utils.handleBackPress
import com.example.dairemote_app.utils.returnToMain
import com.example.dairemote_app.viewmodels.ConnectionViewModel
import java.net.SocketException

class InteractionFragment : Fragment() {
    private var _binding: FragmentInteractionBinding? = null
    private val binding get() = _binding!!
    private lateinit var viewModel: ConnectionViewModel
    private var connectionMonitor: ConnectionMonitor? = null
    private lateinit var sharedPrefsHelper: SharedPrefsHelper
    private val haptics by lazy { Haptics(requireContext()) }

    private lateinit var editText: BackspaceEditText
    private lateinit var interactionsHelpText: TextView
    private lateinit var startTutorial: TextView
    private lateinit var toolbar: KeyboardToolbar
    private var keyboardLayoutListener: ViewTreeObserver.OnGlobalLayoutListener? = null

    // Audio Control Panel and Host Audio Devices variables
    private lateinit var audioControlPanel: ConstraintLayout
    private lateinit var volumeSlider: SeekBar
    private lateinit var currentVolume: TextView
    private lateinit var expandButton: Button
    private lateinit var expandArrowUp: ImageView
    private lateinit var expandArrowDown: ImageView
    private lateinit var audioRecyclerViewOptions: RecyclerView
    private lateinit var audioRecyclerAdapter: AudioRecyclerAdapter
    private var audioListVisible = false
    private var audioMuted = false
    private lateinit var audioToggleMuteButton: ImageButton

    // Host Display Profiles variables
    private lateinit var displayRecyclerViewOptions: RecyclerView
    private lateinit var displayProfilesRecyclerAdapter: DisplayProfilesRecyclerAdapter
    private var displayListVisible = false

    // Backgrounding only pauses the heartbeat. On return, the heartbeat finds out
    // whether the host kept the session, and reconnects silently if it did not.
    private val appLifecycleObserver = object : DefaultLifecycleObserver {
        override fun onStop(owner: LifecycleOwner) {
            connectionMonitor?.shutDownHeartbeat()
        }
    }

    private fun connectionLossHandler() {
        cleanUp()

        if (!isAdded) return

        returnToMain()
    }

    fun messageHost(message: String) {
        if (!viewModel.messageHost(message)) {
            connectionLossHandler()
        }
    }

    private fun notifyUser(message: String) {
        Toast.makeText(requireContext(), message, Toast.LENGTH_SHORT).show()
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        viewModel = ViewModelProvider(requireActivity())[ConnectionViewModel::class.java]

        connectionMonitor =
            viewModel.connectionManager?.let { ConnectionMonitor.getInstance(it, viewModel) }
    }

    override fun onCreateView(
        inflater: LayoutInflater,
        container: ViewGroup?,
        savedInstanceState: Bundle?
    ): View {
        _binding = FragmentInteractionBinding.inflate(inflater, container, false)
        return binding.root
    }

    override fun onViewCreated(view: View, savedInstanceState: Bundle?) {
        super.onViewCreated(view, savedInstanceState)

        interactionsHelpText = binding.interationsHelpTextView
        startTutorial = binding.tutorialStartBtn

        // Audio Control Panel
        volumeSlider = binding.volumeSlider
        volumeSlider.progress = 100
        expandButton = binding.expandAudioButton
        expandArrowUp = binding.expandArrowup
        expandArrowDown = binding.expandArrowdown
        audioToggleMuteButton = binding.audioTogglemuteButton
        currentVolume = binding.audioSliderVolume
        audioControlPanel = binding.audioControlPanel
        audioRecyclerViewOptions = binding.audioRecyclerview

        audioRecyclerViewOptions.setLayoutManager(LinearLayoutManager(requireContext()))
        audioRecyclerAdapter = AudioRecyclerAdapter(ArrayList(), viewModel.connectionManager)
        audioRecyclerViewOptions.setAdapter(audioRecyclerAdapter)

        // Display Recycler
        displayRecyclerViewOptions = binding.displayRecyclerview
        displayRecyclerViewOptions.setLayoutManager(LinearLayoutManager(requireContext()))
        displayProfilesRecyclerAdapter =
            DisplayProfilesRecyclerAdapter(ArrayList(), viewModel.connectionManager)
        displayRecyclerViewOptions.setAdapter(displayProfilesRecyclerAdapter)
        sharedPrefsHelper = SharedPrefsHelper(requireContext())

        ProcessLifecycleOwner.get().lifecycle.addObserver(appLifecycleObserver)

        setupViews()
    }

    private fun setupViews() {
        if (viewModel.connectionManager == null) {
            notifyUser("Connection lost")
            connectionLossHandler()
            return
        }
        setupTouchControls()
        setupKeyboard()
        setupBackPressHandler()
        setupAudioControls()
        setupAudioObservers()
        setupDisplayControls()
        setupManualDisconnect()

        val indicator = ReconnectingIndicator(binding.touchpadFrame)
        viewModel.reconnecting.observe(viewLifecycleOwner) { indicator.show(it) }

        viewModel.connectionState.observe(viewLifecycleOwner) { isConnected ->
            if (!isConnected) {
                notifyUser("Connection lost")
                connectionLossHandler()
            }
        }
    }

    private fun setupConnectionMonitoring(delay: Int) {
        connectionMonitor =
            viewModel.connectionManager?.let { ConnectionMonitor.getInstance(it, viewModel) }
        connectionMonitor?.setHeartbeatTimeout(sharedPrefsHelper.getHeartbeatTimeout())
        connectionMonitor?.setHeartbeatInterval(sharedPrefsHelper.getHeartbeatInterval())
        connectionMonitor?.setHeartbeatMaxMissed(sharedPrefsHelper.getMaxMissedHeartbeats())
        connectionMonitor?.startHeartbeat(delay)
    }

    // Back closes open panels first, then leaves the page
    private fun setupBackPressHandler() {
        handleBackPress {
            when {
                audioListVisible -> setAudioListVisible(false)
                binding.audioControlPanel.isVisible -> binding.audioControlPanel.visibility =
                    View.GONE

                displayListVisible -> hideDisplayProfilesList()
                else -> returnToMain()
            }
        }
    }

    @SuppressLint("ClickableViewAccessibility")
    private fun setupTouchControls() {
        binding.touchpadFrame.setOnTouchListener(
            TouchpadController(requireContext(), ::messageHost) { haptics.tick() }
        )
    }

    private fun setupAudioObservers() {
        viewModel.audioState.observe(viewLifecycleOwner) { state ->
            state?.let {
                if (it.error != null) {
                    notifyUser(it.error)
                    if (it.error == "Connection lost") {
                        connectionLossHandler()
                    }
                    return@observe
                }

                // Update UI with new state
                audioRecyclerAdapter.updateOptions(it.devices)
                audioRecyclerAdapter.setSelectedPosition(it.defaultDevice)

                binding.volumeSlider.progress = it.currentVolume
                binding.audioSliderVolume.text = it.currentVolume.toString()

                showMuteState(it.isMuted)
                audioMuted = it.isMuted
            }
        }
    }

    private fun showMuteState(muted: Boolean) {
        val color =
            ContextCompat.getColor(requireContext(), if (muted) R.color.black else R.color.grey)
        binding.audioTogglemuteButton.setColorFilter(color)
        binding.audioSliderVolume.setTextColor(color)
    }

    private fun setupAudioControls() {
        binding.audiocycle.setOnClickListener {
            if (audioControlPanel.isGone) {
                hideDisplayProfilesList()
                audioControlPanel.visibility = View.VISIBLE
                try {
                    viewModel.requestAudioDevices()
                } catch (e: SocketException) {
                    throw RuntimeException(e)
                }
            } else {
                hideAudioControlPanel()
            }
        }

        // Handle Expand Button Click
        binding.expandAudioButton.setOnClickListener {
            setAudioListVisible(!audioListVisible)
        }

        binding.audioPlayPauseButton.setOnClickListener { messageHost("AUDIO TogglePlay") }
        binding.audioPreviousButton.setOnClickListener { messageHost("AUDIO PreviousTrack") }
        binding.audioNextButton.setOnClickListener { messageHost("AUDIO NextTrack") }

        binding.audioCycleButton.setOnClickListener {
            messageHost("AUDIO CycleDevices")
            audioRecyclerAdapter.cyclePosition()
        }

        binding.audioCycleButton.setOnLongClickListener {
            messageHost("AUDIO RefreshDevices")
            haptics.tick()
            viewModel.requestAudioDevices()
            true
        }

        binding.audioTogglemuteButton.setOnClickListener {
            audioMuted = !audioMuted
            messageHost("AUDIO MUTE")
            showMuteState(audioMuted)
        }

        binding.volumeSlider.setOnSeekBarChangeListener(object : OnSeekBarChangeListener {
            override fun onProgressChanged(seekBar: SeekBar, progress: Int, fromUser: Boolean) {
                if (fromUser) {
                    messageHost("AudioVolume $progress")
                    binding.audioSliderVolume.text = progress.toString()
                }
            }

            override fun onStartTrackingTouch(seekBar: SeekBar) = Unit

            override fun onStopTrackingTouch(seekBar: SeekBar) = Unit
        })
    }

    private fun setupKeyboard() {
        editText = binding.editText

        editText.apply {
            isFocusable = true
            isFocusableInTouchMode = true
            setOnFocusChangeListener { _, hasFocus ->
                if (hasFocus) {
                    val imm =
                        context.getSystemService(Context.INPUT_METHOD_SERVICE) as InputMethodManager
                    imm.showSoftInput(this, InputMethodManager.SHOW_IMPLICIT)
                }
            }
        }

        editText.setOnEditorActionListener { _, actionId, event ->
            if (actionId == EditorInfo.IME_ACTION_DONE ||
                (event?.keyCode == KeyEvent.KEYCODE_ENTER && event.action == KeyEvent.ACTION_DOWN)
            ) {
                if (!toolbar.modifierToggled) {
                    messageHost("KEYBOARD_WRITE {ENTER}")
                    toolbar.getKeyboardTextView().text = ""
                }
                true
            } else {
                false
            }
        }

        editText.onBackspacePressed = {
            val cursorPosition = editText.selectionStart
            if (cursorPosition > 0) {
                editText.text?.delete(cursorPosition - 1, cursorPosition)
                val textViewText = toolbar.getKeyboardTextView().text.toString()
                if (textViewText.isNotEmpty()) {
                    toolbar.getKeyboardTextView().text =
                        textViewText.substring(0, textViewText.length - 1)
                }
            }
            if (!toolbar.modifierToggled) {
                messageHost("KEYBOARD_WRITE {BS}")
            }
        }

        editText.addTextChangedListener(object : TextWatcher {
            override fun beforeTextChanged(s: CharSequence, start: Int, count: Int, after: Int) =
                Unit

            override fun onTextChanged(s: CharSequence, start: Int, before: Int, count: Int) {
                if (count > before) {
                    val addedChar = s[start + count - 1]
                    if (!toolbar.modifierToggled) {
                        messageHost("KEYBOARD_WRITE $addedChar")
                    } else {
                        toolbar.appendKeyCombination(addedChar)
                    }
                    toolbar.getKeyboardTextView().append(addedChar.toString())
                }
            }

            override fun afterTextChanged(s: Editable?) = Unit
        })

        // Initialize row 2 and 3 button arrays for keyboardToolbar
        toolbar = KeyboardToolbar(
            moreOpts = binding.moreOpt,
            modifiers = listOf(
                binding.winKey,
                binding.fnKey,
                binding.altKey,
                binding.ctrlKey,
                binding.shiftKey
            ),
            keyboardTextInputView = binding.keyboardInputView,
            keyboardToolbar = binding.keyboardToolbar,
            keyboardExtraBtnsLayout = binding.keyboardExtraButtonsGrid,
            p1RowsButtons = arrayOf(
                binding.insertKey, binding.deleteKey, binding.printScreenKey, binding.tabKey,
                binding.upKey, binding.escKey, binding.soundUpKey, binding.soundDownKey,
                binding.muteKey, binding.leftKey, binding.downKey, binding.rightKey
            ),
            p2RowsButtons = arrayOf(
                binding.f1Key, binding.f2Key, binding.f3Key, binding.f4Key,
                binding.f5Key, binding.f6Key, binding.f7Key, binding.f8Key,
                binding.f9Key, binding.f10Key, binding.f11Key, binding.f12Key
            )
        )

        binding.moreOpt.setOnClickListener {
            toolbar.keyboardExtraSetRowVisibility(toolbar.nextToolbarPage())
        }

        // Set up click listeners for all toolbar buttons
        toolbar.setupButtonClickListeners { view -> extraToolbarOnClick(view) }

        binding.keyboardImgBtn.setOnClickListener {
            hideAudioControlPanel()
            hideDisplayProfilesList()

            editText.run {
                visibility = View.VISIBLE
                isCursorVisible = false
                requestFocus()
            }
        }

        // Create and store the listener
        keyboardLayoutListener = ViewTreeObserver.OnGlobalLayoutListener {
            if (!isAdded || isRemoving) return@OnGlobalLayoutListener

            val rect = Rect()
            binding.root.getWindowVisibleDisplayFrame(rect)

            val screenHeight = binding.root.rootView.height
            val keypadHeight = screenHeight - rect.bottom

            if (keypadHeight > screenHeight * 0.15) {
                toolbar.toggleKeyboardToolbar(true)
                toolbar.getKeyboardTextView().visibility = View.VISIBLE
            } else {
                toolbar.toggleKeyboardToolbar(false)
                clearEditText()
                toolbar.getKeyboardTextView().text = ""
                toolbar.getKeyboardTextView().visibility = View.GONE
            }
        }

        binding.root.viewTreeObserver.addOnGlobalLayoutListener(keyboardLayoutListener)
    }

    private fun setupManualDisconnect() {
        binding.disconnectHost.setOnClickListener {
            if (viewModel.connectionManager?.getConnectionEstablished() == true) {
                viewModel.connectionManager?.shutdown()
            }

            notifyUser("Disconnected from host")
            connectionLossHandler()
        }

        // Stays on this page while the desktop restarts
        binding.disconnectHost.setOnLongClickListener {
            if (viewModel.connectionManager?.getConnectionEstablished() == true) {
                haptics.tick()
                notifyUser("Restarting Host Application")
                connectionMonitor?.restartHost()
            }
            true
        }
    }

    private fun setupDisplayControls() {
        binding.displays.setOnClickListener {
            if (binding.displayRecyclerview.isGone) {
                hideAudioControlPanel()
                binding.displayRecyclerview.visibility = View.VISIBLE
                viewModel.requestDisplayProfiles()
            } else {
                binding.displayRecyclerview.visibility = View.GONE
            }
        }

        viewModel.displayProfiles.observe(viewLifecycleOwner) { result ->
            when (result) {
                is com.example.dairemote_app.viewmodels.Result.Loading -> {
                    // Show loading indicator if needed
                }

                is com.example.dairemote_app.viewmodels.Result.Success -> {
                    displayProfilesRecyclerAdapter.updateOptions(result.data)
                    displayListVisible = true
                }

                is com.example.dairemote_app.viewmodels.Result.Error -> {
                    notifyUser(result.message)
                    if (result.message == "Connection lost") {
                        connectionLossHandler()
                    } else {
                        displayProfilesRecyclerAdapter.updateOptions(listOf("Failed to load profiles"))
                    }
                }
            }
        }
    }

    private fun cleanUp() {
        keyboardLayoutListener?.let {
            binding.root.viewTreeObserver.removeOnGlobalLayoutListener(it)
        }
        keyboardLayoutListener = null

        haptics.cancel()

        viewModel.audioState.removeObservers(viewLifecycleOwner)
        viewModel.displayProfiles.removeObservers(viewLifecycleOwner)
        viewModel.connectionState.removeObservers(viewLifecycleOwner)
        viewModel.reconnecting.removeObservers(viewLifecycleOwner)

        _binding = null
    }

    override fun onDestroyView() {
        cleanUp()

        super.onDestroyView()

        ProcessLifecycleOwner.get().lifecycle.removeObserver(appLifecycleObserver)
    }

    private fun clearEditText() {
        // Hide the EditText
        editText.setText("")
        editText.visibility = View.GONE
        editText.clearFocus()
    }

    private val modifierActiveState by lazy {
        mapOf(
            R.id.winKey to { toolbar.winActive },
            R.id.fnKey to { toolbar.fnActive },
            R.id.altKey to { toolbar.altActive },
            R.id.ctrlKey to { toolbar.ctrlActive },
            R.id.shiftKey to { toolbar.shiftActive }
        )
    }

    private fun extraToolbarOnClick(view: View) {
        val viewId = view.id

        // Modifier button path
        modifierActiveState[viewId]?.let { isActive ->
            if (isActive()) {
                val combo = toolbar.getKeyCombination()
                if (combo.isNotEmpty()) {
                    toolbar.addParentheses()
                    messageHost("KEYBOARD_WRITE ${toolbar.getKeyCombination()}")
                }
                resetKeyboardModifiers()
                return
            }

            toolbar.keyboardToolbarModifier(viewId)
            updateModifierButtonColors()
            return
        }

        // Regular button path
        val page = if (toolbar.getCurrentToolbarPage() == 0) 0 else 1
        val buttons = toolbar.getButtons(page)
        val index = buttons.indexOfFirst { it.id == viewId }
        if (index == -1) return

        val key = toolbar.getKeys(page)[index]
        val isAudio = page == 0 && index in 6..8

        // Visual feedback
        view.setBackgroundColor(Color.LTGRAY)
        view.postDelayed({ view.setBackgroundColor(Color.TRANSPARENT) }, 75L)

        if (toolbar.modifierToggled && !isAudio) {
            toolbar.appendToKeyCombination(key, key)
            return
        }

        resetKeyboardModifiers()

        if (isAudio) {
            toolbar.getKeyboardTextView().text = ""
            messageHost("AUDIO $key")
        } else if (key.isNotEmpty()) {
            messageHost("KEYBOARD_WRITE $key")
        }
    }

    private fun updateModifierButtonColors() {
        listOf(
            binding.winKey to toolbar.winActive,
            binding.fnKey to toolbar.fnActive,
            binding.altKey to toolbar.altActive,
            binding.ctrlKey to toolbar.ctrlActive,
            binding.shiftKey to toolbar.shiftActive
        ).forEach { (button, active) ->
            button.setBackgroundColor(if (active) Color.LTGRAY else Color.TRANSPARENT)
        }
    }

    private fun resetKeyboardModifiers() {
        toolbar.resetKeyboardModifiers()
        updateModifierButtonColors()
        editText.setText("")
    }

    override fun onStart() {
        super.onStart()
        setupConnectionMonitoring(250)
    }

    private fun setAudioListVisible(visible: Boolean) {
        audioListVisible = visible
        audioRecyclerViewOptions.visibility = if (visible) View.VISIBLE else View.GONE
        expandArrowUp.visibility = if (visible) View.GONE else View.VISIBLE
        expandArrowDown.visibility = if (visible) View.VISIBLE else View.GONE
    }

    private fun hideAudioControlPanel() {
        audioControlPanel.visibility = View.GONE
        setAudioListVisible(false)
    }

    private fun hideDisplayProfilesList() {
        if (displayListVisible) {
            displayRecyclerViewOptions.visibility = View.GONE
            displayListVisible = false
        }
    }
}