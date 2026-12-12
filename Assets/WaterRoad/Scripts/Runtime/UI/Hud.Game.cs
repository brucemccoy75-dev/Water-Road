using UnityEngine.InputSystem;
using WaterRoad.Net;

namespace WaterRoad
{
    /// <summary>HUD parts that later milestones grow: target frame, hotbar and the windows.</summary>
    public sealed partial class Hud
    {
        const string HelpLine = "WASD move, Shift run, Space jump, right mouse look, wheel zoom, E use, X sit, Enter chat, Esc menu";
        bool TypingInWindow => false;
        /// <summary>Esc closes the top window first; returns true if one was closed.</summary>
        public static bool CloseTopWindow() => false;

        void AwakeWindows() { }
        void DestroyWindows() { }
        void OnChatLine(ChatMessage m) { }
        void UpdateKeys(Keyboard kb) { }
        void UpdateWindows() { }
        void DrawGame(PlayerCharacter me) { }
    }
}
