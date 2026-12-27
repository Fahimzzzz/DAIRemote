package com.example.dairemote_app.utils

import android.annotation.SuppressLint
import android.content.Context
import android.view.GestureDetector
import android.view.MotionEvent
import android.view.View

/** Turns touchpad gestures into mouse commands for the host. */
class TouchpadController(
    context: Context,
    private val send: (String) -> Unit,
    private val onHold: () -> Unit
) : View.OnTouchListener {
    private var currentX = 0f
    private var currentY = 0f
    private var startTime = 0L
    private var rmbDetected = false // Suppress movement during rmb
    private var scrolling = false // Suppress other inputs during scroll
    private var initialPointerCount = 0

    private val gestureDetector =
        GestureDetector(context, object : GestureDetector.SimpleOnGestureListener() {
            override fun onSingleTapUp(e: MotionEvent): Boolean {
                send("MOUSE_LMB")
                return true
            }

            override fun onDoubleTap(e: MotionEvent): Boolean {
                send("MOUSE_LMB")
                return true
            }

            override fun onLongPress(e: MotionEvent) {
                send("MOUSE_LMB_HOLD")
                onHold()
            }

            override fun onScroll(
                e1: MotionEvent?,
                e2: MotionEvent,
                distanceX: Float,
                distanceY: Float
            ): Boolean {
                if (e2.pointerCount != 2) return false
                scrolling = true
                send("MOUSE_SCROLL $distanceY") // Negative for natural scrolling
                return true
            }
        })

    @SuppressLint("ClickableViewAccessibility")
    override fun onTouch(view: View, event: MotionEvent): Boolean {
        gestureDetector.onTouchEvent(event)

        when (event.actionMasked) {
            MotionEvent.ACTION_DOWN -> {
                currentX = event.x
                currentY = event.y
            }

            MotionEvent.ACTION_MOVE -> move(event.x, event.y)

            MotionEvent.ACTION_POINTER_DOWN -> {
                currentX = event.x
                currentY = event.y
                startTime = System.currentTimeMillis()
                initialPointerCount = event.pointerCount
                scrolling = true
                rmbDetected = true
            }

            MotionEvent.ACTION_POINTER_UP -> pointerUp(event.pointerCount)

            MotionEvent.ACTION_UP -> releaseGesture()

            else -> return false
        }
        return true
    }

    private fun move(x: Float, y: Float) {
        if (rmbDetected || scrolling) return
        send("MOUSE_MOVE ${(x - currentX) * SENSITIVITY} ${(y - currentY) * SENSITIVITY}")
        currentX = x
        currentY = y
    }

    // A quick two or three finger tap is a right or middle click
    private fun pointerUp(pointerCount: Int) {
        val heldMs = (System.currentTimeMillis() - startTime).toFloat()
        val isTap = heldMs in MIN_TAP_MS..MAX_TAP_MS
        when {
            initialPointerCount == 2 && isTap -> {
                send("MOUSE_RMB")
                initialPointerCount = 0
            }

            initialPointerCount == 3 && isTap -> {
                send("MOUSE_MMB")
                initialPointerCount = 0
            }

            pointerCount <= 1 -> releaseGesture()
        }
    }

    private fun releaseGesture() {
        scrolling = false
        rmbDetected = false
    }

    private companion object {
        const val MIN_TAP_MS = 10f
        const val MAX_TAP_MS = 125f
        const val SENSITIVITY = 1f
    }
}
