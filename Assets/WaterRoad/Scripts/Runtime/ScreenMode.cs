using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WaterRoad
{
    /// <summary>
    /// F11 switches between full screen at the monitor's own resolution and a window.
    /// The choice (and the window's size) is remembered in our own keys and applied on every normal start.
    ///
    /// Why it re-applies every start: Unity remembers the last window size of ANY run of this game,
    /// including the small test and bot clients (960x540, 640x360, 480x270) that Tools/*.ps1 and
    /// BotLauncher start with -screen-width. A player's next start then came up "full screen" at that
    /// tiny size, stretched over the monitor: blurry and blocky, with black bars. So a start without
    /// -screen-width/-screen-height always goes to full screen at the display's native size (or the
    /// player's own window size), and runs that pass a size (tests, bots) are left alone and never saved.
    /// -screen-fullscreen or -window-mode alone (the desktop Start.bat passes them) don't count as a size.
    ///
    /// F11 works in every client, sized runs included (the desktop Client.bat opens a 1600x900 window with
    /// -screen-width, and F11 used to do nothing there because this component was never made). A sized run
    /// still starts at its own size and never saves anything.
    /// </summary>
    public sealed class ScreenMode : MonoBehaviour
    {
        const string Key = "WaterRoad.Fullscreen";
        const string WinW = "WaterRoad.WindowW", WinH = "WaterRoad.WindowH";
        static Vector2Int windowSize = new Vector2Int(1600, 900);
        /// <summary>The command line chose the window size (tests, bots, Client.bat): leave the start alone, save nothing.</summary>
        static bool sized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (Application.isBatchMode || Application.isEditor) return;
            // Test and bot clients choose their own window; leave them, and don't let them touch the player's choice.
            sized = Array.Exists(Environment.GetCommandLineArgs(), a =>
                a.Equals("-screen-width", StringComparison.OrdinalIgnoreCase) || a.Equals("-screen-height", StringComparison.OrdinalIgnoreCase));
            var go = new GameObject("ScreenMode");
            DontDestroyOnLoad(go);
            go.AddComponent<ScreenMode>();
            if (sized) { windowSize = new Vector2Int(Mathf.Max(800, Screen.width), Mathf.Max(450, Screen.height)); return; }
            windowSize = new Vector2Int(PlayerPrefs.GetInt(WinW, 1600), PlayerPrefs.GetInt(WinH, 900));
            if (windowSize.x < 1280 || windowSize.y < 720) windowSize = new Vector2Int(1600, 900);   // a test window got saved once
            Set(PlayerPrefs.GetInt(Key, 1) == 1, starting: true);
        }

        /// <summary>The monitor's own resolution, whatever size the game window is right now.</summary>
        static Vector2Int Native()
        {
            Display d = Display.main;
            if (d != null && d.systemWidth > 0 && d.systemHeight > 0) return new Vector2Int(d.systemWidth, d.systemHeight);
            DisplayInfo info = Screen.mainWindowDisplayInfo;
            if (info.width > 0 && info.height > 0) return new Vector2Int(info.width, info.height);
            Resolution r = Screen.currentResolution;
            return new Vector2Int(r.width, r.height);
        }

        public static void Set(bool full) => Set(full, starting: false);

        /// <param name="starting">At start the current window is whatever size Unity remembered (maybe a test
        /// window), so it is not saved as the player's window size.</param>
        static void Set(bool full, bool starting)
        {
            Vector2Int n = Native();
            if (full)
            {
                if (!starting && !Screen.fullScreen) RememberWindow();
                Screen.SetResolution(n.x, n.y, FullScreenMode.FullScreenWindow);
            }
            else
            {
                int w = Mathf.Clamp(windowSize.x, 800, Mathf.Max(800, n.x));
                int h = Mathf.Clamp(windowSize.y, 450, Mathf.Max(450, n.y));
                Screen.SetResolution(w, h, FullScreenMode.Windowed);
            }
            if (sized) return;
            PlayerPrefs.SetInt(Key, full ? 1 : 0);
            PlayerPrefs.Save();
        }

        static void RememberWindow()
        {
            if (sized) { windowSize = new Vector2Int(Screen.width, Screen.height); return; }
            if (Screen.width < 1280 || Screen.height < 720) return;
            windowSize = new Vector2Int(Screen.width, Screen.height);
            PlayerPrefs.SetInt(WinW, windowSize.x);
            PlayerPrefs.SetInt(WinH, windowSize.y);
        }

        private void OnApplicationQuit()
        {
            if (!Screen.fullScreen) { RememberWindow(); PlayerPrefs.Save(); }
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
