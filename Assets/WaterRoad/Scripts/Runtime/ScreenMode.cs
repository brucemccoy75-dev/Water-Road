using UnityEngine;
using UnityEngine.InputSystem;

namespace WaterRoad
{
    /// <summary>
    /// F11 switches between full screen at the monitor's resolution and a window.
    /// The choice is remembered, so the next start opens the same way whatever the launcher asked for.
    /// </summary>
    public sealed class ScreenMode : MonoBehaviour
    {
        const string Key = "WaterRoad.Fullscreen";
        static Vector2Int windowSize = new Vector2Int(1600, 900);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (Application.isBatchMode || Application.isEditor) return;
            var go = new GameObject("ScreenMode");
            DontDestroyOnLoad(go);
            go.AddComponent<ScreenMode>();
            if (!Screen.fullScreen) windowSize = new Vector2Int(Screen.width, Screen.height);
            if (PlayerPrefs.HasKey(Key)) Set(PlayerPrefs.GetInt(Key) == 1);
        }

        public static void Set(bool full)
        {
            if (full)
            {
                if (!Screen.fullScreen) windowSize = new Vector2Int(Screen.width, Screen.height);
                Resolution r = Screen.currentResolution;
                Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow);
            }
            else Screen.SetResolution(windowSize.x, windowSize.y, FullScreenMode.Windowed);
            PlayerPrefs.SetInt(Key, full ? 1 : 0);
            PlayerPrefs.Save();
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f11Key.wasPressedThisFrame)
                Set(Screen.fullScreenMode != FullScreenMode.FullScreenWindow && Screen.fullScreenMode != FullScreenMode.ExclusiveFullScreen);
        }
    }
}
