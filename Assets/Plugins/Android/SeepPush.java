package com.seep.push;

import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.Notification;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;

import com.google.firebase.FirebaseApp;
import com.google.firebase.FirebaseOptions;
import com.google.firebase.messaging.FirebaseMessaging;
import com.google.firebase.messaging.FirebaseMessagingService;
import com.google.firebase.messaging.RemoteMessage;

/** Shows "your turn" while the app is not on the screen. The game server sends only a signal; the text is the app's own. */
public class SeepPush extends FirebaseMessagingService {
    private static final String STORE = "seep.push";
    private static final String CHANNEL = "turn";
    private static final int NOTIFICATION = 1;
    private static volatile boolean visible;
    private static volatile String token = "";

    /** Called by the app once it knows the Firebase project of its server. */
    public static void start(Context context, String projectId, String appId, String apiKey, String senderId) {
        store(context).edit().putString("projectId", projectId).putString("appId", appId).putString("apiKey", apiKey).putString("senderId", senderId).apply();
        if (!connect(context)) return;
        FirebaseMessaging.getInstance().getToken().addOnCompleteListener(task -> {
            if (task.isSuccessful()) token = task.getResult();
        });
    }

    /** Empty until Firebase has answered. */
    public static String token() {
        return token;
    }

    public static void setTexts(Context context, String title, String text) {
        store(context).edit().putString("title", title).putString("text", text).apply();
    }

    /** Nothing is shown while the player looks at the app, and an old notification goes away. */
    public static void setVisible(Context context, boolean isVisible) {
        visible = isVisible;
        if (isVisible) context.getSystemService(NotificationManager.class).cancel(NOTIFICATION);
    }

    @Override
    public void onCreate() {
        super.onCreate();
        connect(this);
    }

    @Override
    public void onMessageReceived(RemoteMessage message) {
        if ("turn".equals(message.getData().get("kind")) && !visible) show(this);
    }

    public static void show(Context context) {
        SharedPreferences texts = store(context);
        String title = texts.getString("title", "Seep");
        NotificationManager manager = context.getSystemService(NotificationManager.class);
        manager.createNotificationChannel(new NotificationChannel(CHANNEL, title, NotificationManager.IMPORTANCE_HIGH));
        Intent open = context.getPackageManager().getLaunchIntentForPackage(context.getPackageName());
        manager.notify(NOTIFICATION, new Notification.Builder(context, CHANNEL)
            .setSmallIcon(context.getResources().getIdentifier("ic_turn", "drawable", context.getPackageName()))
            .setContentTitle(title)
            .setContentText(texts.getString("text", ""))
            .setContentIntent(PendingIntent.getActivity(context, 0, open, PendingIntent.FLAG_IMMUTABLE))
            .setAutoCancel(true)
            .build());
    }

    private static boolean connect(Context context) {
        if (!FirebaseApp.getApps(context).isEmpty()) return true;
        SharedPreferences s = store(context);
        if (!s.contains("appId")) return false;
        FirebaseApp.initializeApp(context, new FirebaseOptions.Builder()
            .setProjectId(s.getString("projectId", "")).setApplicationId(s.getString("appId", ""))
            .setApiKey(s.getString("apiKey", "")).setGcmSenderId(s.getString("senderId", "")).build());
        return true;
    }

    private static SharedPreferences store(Context context) {
        return context.getSharedPreferences(STORE, Context.MODE_PRIVATE);
    }
}
