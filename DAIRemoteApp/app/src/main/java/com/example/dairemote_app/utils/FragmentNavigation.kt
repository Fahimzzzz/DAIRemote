package com.example.dairemote_app.utils

import androidx.activity.OnBackPressedCallback
import androidx.core.view.GravityCompat
import androidx.drawerlayout.widget.DrawerLayout
import androidx.fragment.app.Fragment
import androidx.navigation.NavOptions
import androidx.navigation.fragment.findNavController
import com.example.dairemote_app.R

fun Fragment.returnToMain() {
    val navController = findNavController()
    if (!navController.popBackStack(R.id.mainFragment, false)) {
        navController.navigate(R.id.mainFragment)
    }
}

fun Fragment.openInteractionPage() {
    if (!isAdded) return
    val navController = findNavController()
    if (navController.currentDestination?.id == R.id.interactionFragment) return

    val navOptions = NavOptions.Builder().setLaunchSingleTop(true).build()
    val target =
        if (navController.currentDestination?.getAction(R.id.action_to_interaction) != null) {
            R.id.action_to_interaction
        } else {
            R.id.interactionFragment
        }
    navController.navigate(target, null, navOptions)
}

/** Back closes the drawer if it is open. Otherwise, it runs [onBack]. */
fun Fragment.handleBackPress(onBack: () -> Unit) {
    val callback = object : OnBackPressedCallback(true) {
        override fun handleOnBackPressed() {
            val drawerLayout = requireActivity().findViewById<DrawerLayout>(R.id.drawer_layout)
            if (drawerLayout.isDrawerOpen(GravityCompat.START)) {
                drawerLayout.closeDrawer(GravityCompat.START)
            } else {
                onBack()
            }
        }
    }
    requireActivity().onBackPressedDispatcher.addCallback(viewLifecycleOwner, callback)
}
