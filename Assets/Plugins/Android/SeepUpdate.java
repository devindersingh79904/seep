package com.seep.update;

import android.app.Activity;
import android.util.Log;

import com.google.android.play.core.appupdate.AppUpdateInfo;
import com.google.android.play.core.appupdate.AppUpdateManager;
import com.google.android.play.core.appupdate.AppUpdateManagerFactory;
import com.google.android.play.core.appupdate.AppUpdateOptions;
import com.google.android.play.core.install.InstallState;
import com.google.android.play.core.install.model.AppUpdateType;
import com.google.android.play.core.install.model.InstallStatus;
import com.google.android.play.core.install.model.UpdateAvailability;

/** Asks Google Play for a newer version and starts Play's own update screens. The app reads the answers and decides what to show. */
public final class SeepUpdate {
    /** What became of the last start; the same numbers as UpdateOutcome in the app. */
    private static final int NONE = 0, RUNNING = 1, ACCEPTED = 2, DECLINED = 3, FAILED = 4;

    private static volatile String state = "";
    private static volatile int outcome = NONE;
    private static AppUpdateManager manager;
    private static AppUpdateInfo info;

    private SeepUpdate() { }

    /** Empty until Play has answered, then "available,installStatus,versionCode,priority". */
    public static String state() {
        return state;
    }

    public static int outcome() {
        return outcome;
    }

    public static void check(Activity activity) {
        activity.runOnUiThread(() -> manager(activity).getAppUpdateInfo().addOnSuccessListener(SeepUpdate::keep).addOnFailureListener(e -> {
            // Offline, no Google Play, or not installed from it: the game goes on without an offer.
            Log.i("Unity", "update check without an answer: " + e.getMessage());
            // An earlier answer stays, so that a critical update cannot be passed by going offline.
            if (state.isEmpty()) state = "0,0,0,0";
        }));
    }

    public static void start(Activity activity, boolean immediate) {
        outcome = RUNNING;
        activity.runOnUiThread(() -> {
            AppUpdateOptions options = AppUpdateOptions.defaultOptions(immediate ? AppUpdateType.IMMEDIATE : AppUpdateType.FLEXIBLE);
            if (info == null || !info.isUpdateTypeAllowed(options)) {
                outcome = FAILED;
                return;
            }
            manager.startUpdateFlow(info, activity, options).addOnCompleteListener(task -> {
                if (!task.isSuccessful()) outcome = FAILED;
                else if (task.getResult() == Activity.RESULT_OK) outcome = ACCEPTED;
                else outcome = task.getResult() == Activity.RESULT_CANCELED ? DECLINED : FAILED;
                // Play accepts each answer only once.
                check(activity);
            });
        });
    }

    /** Restarts the app in the downloaded version. */
    public static void install(Activity activity) {
        activity.runOnUiThread(() -> manager(activity).completeUpdate().addOnFailureListener(e -> outcome = FAILED));
    }

    private static AppUpdateManager manager(Activity activity) {
        if (manager == null) {
            manager = AppUpdateManagerFactory.create(activity.getApplicationContext());
            manager.registerListener(SeepUpdate::changed);
        }
        return manager;
    }

    private static void changed(InstallState install) {
        if (install.installStatus() == InstallStatus.FAILED) outcome = FAILED;
        if (info != null) write(info, install.installStatus());
    }

    private static void keep(AppUpdateInfo answer) {
        info = answer;
        write(answer, answer.installStatus());
    }

    private static void write(AppUpdateInfo answer, int installStatus) {
        int found = answer.updateAvailability();
        boolean available = found == UpdateAvailability.UPDATE_AVAILABLE || found == UpdateAvailability.DEVELOPER_TRIGGERED_UPDATE_IN_PROGRESS || installStatus == InstallStatus.DOWNLOADED;
        state = (available ? 1 : 0) + "," + installStatus + "," + answer.availableVersionCode() + "," + answer.updatePriority();
    }
}
