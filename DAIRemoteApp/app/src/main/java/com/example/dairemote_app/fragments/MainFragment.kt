package com.example.dairemote_app.fragments

import android.os.Bundle
import android.view.LayoutInflater
import android.view.View
import android.view.ViewGroup
import android.widget.Toast
import androidx.appcompat.app.AlertDialog
import androidx.fragment.app.Fragment
import androidx.fragment.app.activityViewModels
import com.example.dairemote_app.databinding.FragmentMainBinding
import com.example.dairemote_app.utils.ConnectionManager
import com.example.dairemote_app.utils.MdnsHostDiscovery
import com.example.dairemote_app.utils.SharedPrefsHelper
import com.example.dairemote_app.utils.TutorialMediator
import com.example.dairemote_app.utils.handleBackPress
import com.example.dairemote_app.utils.openInteractionPage
import com.example.dairemote_app.viewmodels.ConnectionViewModel
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

class MainFragment : Fragment() {
    private var _binding: FragmentMainBinding? = null
    private val binding get() = _binding!!
    private val viewModel: ConnectionViewModel by activityViewModels()
    private lateinit var sharedPrefsHelper: SharedPrefsHelper
    private var mdns: MdnsHostDiscovery? = null
    private var scope: CoroutineScope? = null
    private val tutorial by lazy {
        TutorialMediator.GetInstance(AlertDialog.Builder(requireContext()))
    }

    override fun onCreateView(
        inflater: LayoutInflater,
        container: ViewGroup?,
        savedInstanceState: Bundle?
    ): View {
        _binding = FragmentMainBinding.inflate(inflater, container, false)
        return binding.root
    }

    override fun onViewCreated(view: View, savedInstanceState: Bundle?) {
        super.onViewCreated(view, savedInstanceState)

        sharedPrefsHelper = SharedPrefsHelper(requireContext())

        if (sharedPrefsHelper.getAutoConnectionSetting()) {
            // Check for saved host and attempt automatic connection
            val savedHost = sharedPrefsHelper.getLastConnectedHost()
            if (savedHost != null && viewModel.connectionState.value != true) {
                attemptConnection()
            }
        }

        handleBackPress { requireActivity().moveTaskToBack(true) }

        binding.DAIRemoteLogoBtn.setOnClickListener {
            val isConnected = viewModel.connectionState.value ?: false
            if (!isConnected) {
                animateConnectionButton(it)
                attemptConnection()
            } else {
                openInteractionPage()
            }
        }
    }

    private fun animateConnectionButton(view: View) {
        view.animate().scaleX(1.2f).scaleY(1.2f).setDuration(150)
            .withEndAction {
                view.animate().scaleX(1f).scaleY(1f).setDuration(150).start()
            }.start()
    }

    private fun attemptConnection() {
        binding.connectionLoading.visibility = View.VISIBLE
        viewModel.searchForHosts().observe(viewLifecycleOwner) { result ->
            when (result) {
                is ConnectionViewModel.HostSearchResult.Success -> {
                    binding.connectionLoading.visibility = View.GONE
                    handleHostSearchResult(result.hosts)
                }

                is ConnectionViewModel.HostSearchResult.Error -> startMdnsFallback()
            }
        }
    }

    private fun startMdnsFallback() {
        scope = CoroutineScope(Dispatchers.Main + SupervisorJob())
        mdns = MdnsHostDiscovery(requireContext())
        scope!!.launch {
            // Start discovery with 5 second timeout
            mdns?.startDiscovery(timeoutMillis = 5000L) { discoveredHosts ->
                binding.connectionLoading.visibility = View.GONE
                if (discoveredHosts.isEmpty()) {
                    notifyUser("No hosts found")
                } else {
                    handleHostSearchResult(discoveredHosts)
                }
            }
        }
    }

    private fun handleHostSearchResult(hosts: List<String>) {
        if (hosts.size == 1) {
            connectToHost(hosts[0])
            return
        }

        // Multiple hosts: prefer the previous one, otherwise ask
        val lastConnectedHost = sharedPrefsHelper.getLastConnectedHost()
        if (lastConnectedHost != null && hosts.contains(lastConnectedHost)) {
            connectToHost(lastConnectedHost)
        } else {
            showHostSelectionDialog(hosts)
        }
    }

    private fun connectToHost(hostAddress: String) {
        val manager = ConnectionManager(hostAddress, viewModel)
        viewModel.connectionManager = manager
        sharedPrefsHelper.saveLastConnectedHost(hostAddress)

        CoroutineScope(Dispatchers.IO).launch {
            // initializeConnection throws after its last retry
            val connected = try {
                manager.initializeConnection()
            } catch (e: Exception) {
                false
            }

            withContext(Dispatchers.Main) {
                viewModel.updateConnectionState(connected)
                manager.setConnectionEstablished(connected)

                if (connected) {
                    notifyUser("Connection approved")
                    if (isAdded && !isDetached) {
                        openInteractionPage()
                    }
                } else {
                    notifyUser("Denied connection")
                    sharedPrefsHelper.clearLastConnectedHost()
                    manager.resetConnectionManager()
                }
            }
        }
    }

    private fun showHostSelectionDialog(hosts: List<String>) {
        AlertDialog.Builder(requireContext())
            .setTitle("Select a host")
            .setItems(hosts.toTypedArray()) { _, which -> connectToHost(hosts[which]) }
            .setNegativeButton("Cancel", null)
            .show()
    }

    private fun notifyUser(message: String) {
        Toast.makeText(requireContext(), message, Toast.LENGTH_SHORT).show()
    }

    override fun onDestroyView() {
        super.onDestroyView()
        _binding = null
    }

    override fun onDestroy() {
        super.onDestroy()
        mdns?.destroy()
    }
}