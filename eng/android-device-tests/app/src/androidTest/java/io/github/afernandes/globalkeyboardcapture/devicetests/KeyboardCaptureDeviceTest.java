package io.github.afernandes.globalkeyboardcapture.devicetests;

import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertTrue;

import android.app.Instrumentation;
import android.content.Context;
import android.content.Intent;
import android.os.SystemClock;
import android.util.Log;
import android.view.InputDevice;
import android.view.KeyCharacterMap;
import android.view.KeyEvent;

import androidx.test.ext.junit.runners.AndroidJUnit4;
import androidx.test.platform.app.InstrumentationRegistry;
import androidx.test.uiautomator.By;
import androidx.test.uiautomator.BySelector;
import androidx.test.uiautomator.Direction;
import androidx.test.uiautomator.UiDevice;
import androidx.test.uiautomator.UiObject2;
import androidx.test.uiautomator.Until;

import org.junit.Test;
import org.junit.runner.RunWith;

@RunWith(AndroidJUnit4.class)
public final class KeyboardCaptureDeviceTest {
    private static final String TAG = "GKC.DeviceTest";
    private static final String TARGET_PACKAGE =
        "com.companyname.globalkeyboardcapturemauisample";
    private static final long TIMEOUT_MILLISECONDS = 10_000;

    @Test
    public void capturesFunctionNumpadAndScannerInput() {
        Instrumentation instrumentation = InstrumentationRegistry.getInstrumentation();
        UiDevice device = UiDevice.getInstance(instrumentation);
        Context context = instrumentation.getContext();
        launchSample(context, device);
        // Wait for the actual output label. A nearby control can be visible while the label is offscreen.
        assertTrue("The diagnostics page did not load.",
            device.wait(Until.hasObject(By.text("Keyboard diagnostics")), 30_000));
        scrollAndWaitForText(device, "Press a physical keyboard key\u2026");
        device.waitForIdle();

        pressAndExpect(device, KeyEvent.KEYCODE_F1, "F1");
        pressAndExpect(device, KeyEvent.KEYCODE_F12, "F12");

        assertTrue("Numpad Enter could not be injected.",
            device.pressKeyCode(KeyEvent.KEYCODE_NUMPAD_ENTER));
        waitForText(device, "Enter");
        waitForTextContaining(device, "native=160");
        waitForTextContaining(device, "location=Numpad");
        Log.i(TAG, "PASS NumpadEnter");

        scrollAndWaitForText(device, "No completed scan yet.");
        device.waitForIdle();
        int[] barcodeKeys = new int[] {
            KeyEvent.KEYCODE_1,
            KeyEvent.KEYCODE_2,
            KeyEvent.KEYCODE_3,
            KeyEvent.KEYCODE_4,
            KeyEvent.KEYCODE_5,
            KeyEvent.KEYCODE_ENTER
        };
        // A keyboard wedge sends a burst of independent presses. Waiting for the UI
        // after each key can exceed the real scanner profile on a busy emulator.
        // Model a completed 10 ms/character scan in the platform uptime clock.
        // Binder latency on the emulator must not define the test input speed.
        long eventTime = SystemClock.uptimeMillis() - barcodeKeys.length * 10L;
        for (int keyCode : barcodeKeys) {
            injectScannerKey(instrumentation, eventTime, keyCode, KeyEvent.ACTION_DOWN);
            injectScannerKey(instrumentation, eventTime, keyCode, KeyEvent.ACTION_UP);
            eventTime += 10L;
        }
        waitForText(device, "12345");
        Log.i(TAG, "PASS KeyboardWedgeScanner");
    }

    private static void injectScannerKey(
            Instrumentation instrumentation, long downTime, int keyCode, int action) {
        KeyEvent event = new KeyEvent(
            downTime, downTime + (action == KeyEvent.ACTION_UP ? 1L : 0L), action, keyCode, 0, 0,
            KeyCharacterMap.VIRTUAL_KEYBOARD, 0, 0, InputDevice.SOURCE_KEYBOARD);
        assertTrue("Scanner key injection failed for " + keyCode + " action " + action,
            instrumentation.getUiAutomation().injectInputEvent(event, false));
    }

    private static void launchSample(Context context, UiDevice device) {
        Intent intent = context.getPackageManager().getLaunchIntentForPackage(TARGET_PACKAGE);
        assertNotNull("The MAUI sample is not installed.", intent);
        intent.addFlags(Intent.FLAG_ACTIVITY_CLEAR_TASK | Intent.FLAG_ACTIVITY_NEW_TASK);
        context.startActivity(intent);

        assertTrue("The MAUI sample did not reach the foreground.",
            device.wait(Until.hasObject(By.pkg(TARGET_PACKAGE).depth(0)), 45_000));
        Log.i(TAG, "PASS SampleLaunched");
    }

    private static void pressAndExpect(UiDevice device, int keyCode, String text) {
        assertTrue("Key code " + keyCode + " could not be injected.",
            device.pressKeyCode(keyCode));
        waitForText(device, text);
        Log.i(TAG, "PASS " + text);
    }

    private static void waitForText(UiDevice device, String text) {
        assertRendered(device, By.text(text), text);
    }

    private static void waitForTextContaining(UiDevice device, String text) {
        assertRendered(device, By.textContains(text), text);
    }

    private static void assertRendered(UiDevice device, BySelector selector, String text) {
        if (device.wait(Until.hasObject(selector), TIMEOUT_MILLISECONDS))
            return;

        // A layout pass can move the result outside the accessibility viewport.
        // Find the same rendered value without injecting the key a second time.
        Log.i(TAG, "Looking for offscreen output: " + text);
        findInPage(device, selector, text);
    }

    private static void scrollAndWaitForText(UiDevice device, String text) {
        findInPage(device, By.text(text), text);
    }

    private static void findInPage(UiDevice device, BySelector selector, String text) {
        if (device.hasObject(selector))
            return;

        for (Direction direction : new Direction[] { Direction.DOWN, Direction.UP }) {
            UiObject2 scrollable = device.findObject(By.scrollable(true));
            assertNotNull("No scrollable view was rendered.", scrollable);
            if (scrollable.scrollUntil(direction, Until.findObject(selector)) != null)
                break;
        }
        assertTrue("Text was not rendered while scrolling: " + text,
            device.wait(Until.hasObject(selector), TIMEOUT_MILLISECONDS));
    }
}
