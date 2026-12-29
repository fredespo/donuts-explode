// Place this file in: Assets/Plugins/Android/GPGSPlugin.java
package com.unity3d.player;

import android.app.Activity;
import android.content.Intent;
import android.util.Log;
import com.unity3d.player.UnityPlayer;
import com.google.android.gms.games.GamesSignInClient;
import com.google.android.gms.games.PlayGames;
import com.google.android.gms.games.PlayGamesSdk;
import com.google.android.gms.games.AuthenticationResult;
import com.google.android.gms.common.api.ApiException;
import com.google.android.gms.tasks.OnCompleteListener;
import com.google.android.gms.tasks.OnFailureListener;
import com.google.android.gms.tasks.OnSuccessListener;
import com.google.android.gms.tasks.Task;

public class GPGSPlugin {
    private static final String CLIENT_OBJECT = "GooglePlayGamesServices";
    private static final String TAG = "GPGSPlugin";
    private static Activity currentActivity;
    private static GamesSignInClient gamesSignInClient;
    private static boolean isSignedIn = false;
    private static boolean isInitialized = false;
    private static boolean isSigningIn = false;
    private static final int LEADERBOARD_REQUEST_CODE = 9004;

    // Initialize the plugin
    public static void initialize() {
        currentActivity = UnityPlayer.currentActivity;

        // Initialize Play Games SDK
        PlayGamesSdk.initialize(currentActivity);
        gamesSignInClient = PlayGames.getGamesSignInClient(currentActivity);
        isInitialized = true;

        Log.d(TAG, "GPGS Plugin initialized");

        // Check authentication status after a brief delay
        currentActivity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                checkAuthenticationStatus();
            }
        });
    }

    private static void checkAuthenticationStatus() {
        if (!isInitialized || gamesSignInClient == null) {
            Log.e(TAG, "Plugin not initialized properly");
            return;
        }

        gamesSignInClient.isAuthenticated().addOnCompleteListener(authenticationCompleteListener);
    }

    // Sign in to Google Play Games Services
    public static void signIn() {
        if (currentActivity == null) {
            Log.e(TAG, "Activity is null");
            UnityPlayer.UnitySendMessage(CLIENT_OBJECT, "OnSignInFailed", "Activity is null");
            return;
        }

        if (!isInitialized || gamesSignInClient == null) {
            Log.e(TAG, "Plugin not initialized");
            UnityPlayer.UnitySendMessage(CLIENT_OBJECT, "OnSignInFailed", "Plugin not initialized");
            return;
        }

        if (isSigningIn) {
            Log.d(TAG, "Sign in already in progress");
            return;
        }

        isSigningIn = true;
        Log.d(TAG, "Attempting to sign in...");

        gamesSignInClient.signIn().addOnCompleteListener(authenticationCompleteListener);
    }

    public static void submitScore(String leaderboardId, long score) {
        if (!isInitialized) {
            Log.e(TAG, "Plugin not initialized");
            return;
        }

        PlayGames.getLeaderboardsClient(currentActivity).submitScore(leaderboardId, score);
    }

    // Shows the leaderboard, prompting the player to sign in first if needed
    public static void showLeaderboard(final String leaderboardId) {
        if (!isInitialized || gamesSignInClient == null) {
            UnityPlayer.UnitySendMessage(CLIENT_OBJECT, "OnLeaderboardFailed", "Plugin not initialized");
            return;
        }

        gamesSignInClient.isAuthenticated().addOnCompleteListener(new OnCompleteListener<AuthenticationResult>() {
            @Override
            public void onComplete(Task<AuthenticationResult> task) {
                if (isAuthenticated(task)) {
                    openLeaderboard(leaderboardId);
                    return;
                }

                gamesSignInClient.signIn().addOnCompleteListener(new OnCompleteListener<AuthenticationResult>() {
                    @Override
                    public void onComplete(Task<AuthenticationResult> signInTask) {
                        onSignInComplete(signInTask);
                        if (isAuthenticated(signInTask)) {
                            openLeaderboard(leaderboardId);
                        }
                    }
                });
            }
        });
    }

    private static boolean isAuthenticated(Task<AuthenticationResult> task) {
        return task.isSuccessful() && task.getResult() != null && task.getResult().isAuthenticated();
    }

    private static void openLeaderboard(String leaderboardId) {
        PlayGames.getLeaderboardsClient(currentActivity)
            .getLeaderboardIntent(leaderboardId)
            .addOnSuccessListener(new OnSuccessListener<Intent>() {
                @Override
                public void onSuccess(Intent intent) {
                    currentActivity.startActivityForResult(intent, LEADERBOARD_REQUEST_CODE);
                }
            })
            .addOnFailureListener(new OnFailureListener() {
                @Override
                public void onFailure(Exception e) {
                    Log.e(TAG, "Could not open leaderboard", e);
                    UnityPlayer.UnitySendMessage(CLIENT_OBJECT, "OnLeaderboardFailed", String.valueOf(e.getMessage()));
                }
            });
    }

    // Single reusable listener for all authentication operations
    private static final OnCompleteListener<AuthenticationResult> authenticationCompleteListener = new OnCompleteListener<AuthenticationResult>() {
        @Override
        public void onComplete(Task<AuthenticationResult> task) {
            isSigningIn = false;
            onSignInComplete(task);
        }
    };

    private static void onSignInComplete(Task<AuthenticationResult> signInTask) {
        AuthenticationResult result = signInTask.isSuccessful() ? signInTask.getResult() : null;
        if (result != null && result.isAuthenticated()) {
            isSignedIn = true;
            Log.d(TAG, "Sign in successful");
            UnityPlayer.UnitySendMessage(CLIENT_OBJECT, "OnSignInSuccess", "");
        } else {
            isSignedIn = false;
            String errorMsg;

            Exception exception = signInTask.getException();
            if (exception != null) {
                errorMsg = exception.getClass().getSimpleName() + ": " + exception.getMessage();
                if (exception instanceof ApiException) {
                    errorMsg += " (status code " + ((ApiException) exception).getStatusCode() + ")";
                }
                Log.e(TAG, "Sign in failed: " + errorMsg, exception);
            } else if (signInTask.isCanceled()) {
                errorMsg = "Authentication task was canceled.";
                Log.w(TAG, errorMsg);
            } else if (result != null) {
                errorMsg = "Authentication completed without signing in.";
                Log.w(TAG, errorMsg);
            } else {
                errorMsg = "Authentication returned no result.";
                Log.w(TAG, errorMsg + " Task successful: " + signInTask.isSuccessful());
            }

            UnityPlayer.UnitySendMessage(CLIENT_OBJECT, "OnSignInFailed", errorMsg);
        }
    }

    // Check if signed in
    public static boolean isSignedIn() {
        return isSignedIn;
    }

    // Get more detailed error information
    public static void getLastError() {
        Log.d(TAG, "Initialized: " + isInitialized + ", Signed in: " + isSignedIn);
        if (gamesSignInClient != null) {
            Log.d(TAG, "GamesSignInClient is available");
        } else {
            Log.d(TAG, "GamesSignInClient is null");
        }
    }
}
