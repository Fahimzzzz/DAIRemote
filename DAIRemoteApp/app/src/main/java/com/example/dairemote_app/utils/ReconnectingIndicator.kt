package com.example.dairemote_app.utils

import android.graphics.Color
import android.view.Gravity
import android.view.View
import android.widget.FrameLayout
import android.widget.LinearLayout
import android.widget.ProgressBar
import android.widget.TextView

/** A "Reconnecting..." badge centered over the touchpad. */
class ReconnectingIndicator(container: FrameLayout) {
    private val badge = LinearLayout(container.context).apply {
        val padding = (16 * resources.displayMetrics.density).toInt()
        orientation = LinearLayout.VERTICAL
        gravity = Gravity.CENTER
        setPadding(padding, padding, padding, padding)
        //setBackgroundColor(Color.parseColor("#CC222324"))
        visibility = View.GONE

        addView(ProgressBar(context))
        addView(TextView(context).apply {
            text = "Reconnecting..."
            textSize = 18f
            setTextColor(Color.WHITE)
        })
    }

    init {
        container.addView(
            badge,
            FrameLayout.LayoutParams(
                FrameLayout.LayoutParams.WRAP_CONTENT,
                FrameLayout.LayoutParams.WRAP_CONTENT,
                Gravity.CENTER
            )
        )
    }

    fun show(visible: Boolean) {
        badge.visibility = if (visible) View.VISIBLE else View.GONE
    }
}