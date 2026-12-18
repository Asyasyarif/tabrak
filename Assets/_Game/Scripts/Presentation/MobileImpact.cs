namespace RoadCombat.Presentation
{
    // Optional, short platform feedback. Never vibrate once per automatic round.
    internal static class MobileImpact
    {
#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void TabrakImpact(float intensity);
#elif UNITY_ANDROID && !UNITY_EDITOR
        private static readonly System.Action Tap = AndroidTap;
        private static void AndroidTap()
        {
            try
            {
                var activity = UnityEngine.Android.AndroidApplication.currentActivity;
                if (activity == null) return;
                using var window = activity.Call<UnityEngine.AndroidJavaObject>("getWindow");
                using var view = window.Call<UnityEngine.AndroidJavaObject>("getDecorView");
                using var constants = new UnityEngine.AndroidJavaClass("android.view.HapticFeedbackConstants");
                view.Call<bool>("performHapticFeedback", constants.GetStatic<int>("VIRTUAL_KEY"));
            }
            catch (UnityEngine.AndroidJavaException) { /* Optional when the activity is unavailable. */ }
        }
#endif
        public static void Play(float strength)
        {
#if UNITY_IOS && !UNITY_EDITOR
            TabrakImpact(strength);
#elif UNITY_ANDROID && !UNITY_EDITOR
            UnityEngine.Android.AndroidApplication.InvokeOnUIThread(Tap);
#endif
        }
    }
}
