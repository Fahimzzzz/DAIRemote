package com.example.dairemote_app

import android.os.Bundle
import android.view.MenuItem
import androidx.appcompat.app.AppCompatActivity
import androidx.core.view.GravityCompat
import androidx.navigation.NavController
import androidx.navigation.NavOptions
import androidx.navigation.fragment.NavHostFragment
import androidx.navigation.ui.AppBarConfiguration
import androidx.navigation.ui.navigateUp
import androidx.navigation.ui.setupActionBarWithNavController
import com.example.dairemote_app.databinding.ActivityMainBinding
import com.google.android.material.navigation.NavigationView

class MainActivity : AppCompatActivity(), NavigationView.OnNavigationItemSelectedListener {
    private lateinit var navController: NavController
    private lateinit var binding: ActivityMainBinding
    private lateinit var appBarConfiguration: AppBarConfiguration

    private val topLevelDestinations = setOf(
        R.id.mainFragment,
        R.id.interactionFragment,
        R.id.serversFragment,
        R.id.instructionsFragment,
        R.id.aboutFragment,
        R.id.settingsFragment
    )

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        binding = ActivityMainBinding.inflate(layoutInflater)
        setContentView(binding.root)

        setupNavigationDrawer()
    }

    private fun setupNavigationDrawer() {
        // Set up toolbar
        setSupportActionBar(binding.toolbar)
        supportActionBar?.title = "" // Remove title

        // Get the NavHostFragment and its NavController
        val navHostFragment = supportFragmentManager
            .findFragmentById(R.id.nav_host_fragment) as NavHostFragment
        navController = navHostFragment.navController

        navController.addOnDestinationChangedListener { _, destination, _ ->
            val menuItemId = when (destination.id) {
                R.id.mainFragment -> R.id.nav_home
                R.id.interactionFragment -> R.id.nav_remote
                R.id.serversFragment -> R.id.nav_server
                R.id.instructionsFragment -> R.id.nav_help
                R.id.aboutFragment -> R.id.nav_about
                R.id.settingsFragment -> R.id.nav_settings
                else -> null
            }
            if (menuItemId != null) {
                binding.navView.setCheckedItem(menuItemId)
            }
        }

        appBarConfiguration = AppBarConfiguration(
            topLevelDestinations,
            binding.drawerLayout
        )

        setupActionBarWithNavController(navController, appBarConfiguration)
        binding.navView.setNavigationItemSelectedListener(this)
    }

    override fun onNavigationItemSelected(item: MenuItem): Boolean {
        val destinationId = when (item.itemId) {
            R.id.nav_home -> R.id.mainFragment
            R.id.nav_remote -> R.id.interactionFragment
            R.id.nav_server -> R.id.serversFragment
            R.id.nav_help -> R.id.instructionsFragment
            R.id.nav_about -> R.id.aboutFragment
            R.id.nav_settings -> R.id.settingsFragment
            else -> null
        }

        if (destinationId != null && navController.currentDestination?.id != destinationId) {
            val navOptions = NavOptions.Builder()
                .setLaunchSingleTop(true)
                .setPopUpTo(
                    R.id.mainFragment,
                    inclusive = false
                )
                .build()

            navController.navigate(destinationId, null, navOptions)
        }

        binding.drawerLayout.closeDrawer(GravityCompat.START)
        return true
    }

    override fun onSupportNavigateUp(): Boolean {
        return navController.navigateUp(appBarConfiguration) || super.onSupportNavigateUp()
    }
}