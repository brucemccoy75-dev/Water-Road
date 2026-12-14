using UnityEngine;
using UnityEngine.UIElements;

namespace WaterRoad
{
    /// <summary>
    /// The stamina bar (Bruce 12-14): a small bar just under your character that shows only while
    /// you run or swim, or while it fills back up, then fades away. Gold while you have breath,
    /// red and pulsing when you are spent in deep water (you are drowning). The numbers live in
    /// PlayerMotor.Swim.cs.
    /// </summary>
    public sealed partial class Hud
    {
        VisualElement staminaBox, staminaFill;
        Label staminaText;
        float staminaAlpha;

        void BuildStamina()
        {
            staminaBox = E(root, "");
            staminaBox.style.position = Position.Absolute;
            staminaBox.style.left = Length.Percent(50);
            staminaBox.style.top = Length.Percent(63);
            staminaBox.style.width = 170;
            staminaBox.style.marginLeft = -85;
            staminaBox.style.opacity = 0f;
            var track = E(staminaBox, "bar thin");
            track.style.height = 7;
            staminaFill = E(track, "bar-fill");
            staminaFill.style.backgroundColor = (Color)new Color32(0xE8, 0xD0, 0x6A, 255);
            staminaText = L(staminaBox, "");
            staminaText.style.fontSize = 13;
            staminaText.style.color = new Color(1f, 0.55f, 0.48f);
            staminaText.style.unityTextAlign = TextAnchor.UpperCenter;
            staminaText.style.display = DisplayStyle.None;
        }

        void UpdateStamina()
        {
            if (staminaBox == null) return;
            float max = Mathf.Max(1f, PlayerMotor.MaxStamina);
            float frac = Mathf.Clamp01(PlayerMotor.Stamina / max);
            bool show = PlayerMotor.StaminaInUse || frac < 0.995f;
            staminaAlpha = Mathf.MoveTowards(staminaAlpha, show ? 1f : 0f, Time.unscaledDeltaTime * (show ? 6f : 1.5f));
            staminaBox.style.opacity = staminaAlpha;
            if (staminaAlpha <= 0f) return;
            staminaFill.style.width = Length.Percent(frac * 100f);
            bool drowning = PlayerMotor.Drowning;
            Color c = drowning ? Color.Lerp(new Color(0.88f, 0.28f, 0.24f), new Color(1f, 0.6f, 0.5f), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 9f))
                : PlayerMotor.Winded ? new Color(0.78f, 0.52f, 0.3f)
                : (Color)new Color32(0xE8, 0xD0, 0x6A, 255);
            staminaFill.style.backgroundColor = c;
            staminaText.text = drowning ? "Out of breath: get out of the water!" : "";
            staminaText.style.display = drowning ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
