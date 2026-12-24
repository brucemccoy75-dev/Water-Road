using UnityEngine;
using UnityEngine.UIElements;
using WaterRoad.Data;

namespace WaterRoad
{
    /// <summary>The recall stone's button, just after hotbar slot 6 (Bruce 12-23): click it to go to your bound stone.
    /// Shut during a fight and for a minute after one or after a use, shown like any other cooldown.</summary>
    public sealed partial class Hud
    {
        VisualElement recallSlot, recallCd;
        Label recallText;
        PlayerView recallSeen;
        float recallReadyAt;
        bool recallHover;

        void BuildRecall(VisualElement root, VisualElement bar)
        {
            recallSlot = E(bar, "slot", PickingMode.Position);
            recallSlot.style.marginLeft = 14;
            recallSlot.style.display = DisplayStyle.None;
            var icon = E(recallSlot, "slot-icon");
            Texture2D pic = Icons.Skill("recall");
            if (pic != null) { icon.style.backgroundImage = new StyleBackground(pic); icon.style.display = DisplayStyle.Flex; }   // slot icons start hidden (Hud.uss)
            else L(recallSlot, "slot-face", "R");
            recallCd = E(recallSlot, "slot-cd");
            recallText = L(recallSlot, "slot-cdtext");
            recallSlot.RegisterCallback<ClickEvent>(_ => PlayerActions.Local?.CmdItem("recall", "", null));
            recallSlot.RegisterCallback<PointerEnterEvent>(_ => recallHover = true);
            recallSlot.RegisterCallback<PointerLeaveEvent>(_ => { recallHover = false; if (hotTip != null && mOver < 0) hotTip.style.display = DisplayStyle.None; });
        }

        /// <summary>Test bots: what the button shows, then a click on it.</summary>
        void BotPressRecall()
        {
            Debug.Log($"[WaterRoad] bot: recall button {(recallSlot.style.display == DisplayStyle.None ? "hidden" : "shown")}, says '{recallText.text}'");
            using (var click = ClickEvent.GetPooled()) { click.target = recallSlot; recallSlot.SendEvent(click); }
        }

        void UpdateRecall(PlayerCharacter me)
        {
            if (recallSlot == null) return;
            PlayerView v = PlayerView.Current;
            if (!ReferenceEquals(v, recallSeen)) { recallSeen = v; recallReadyAt = Time.time + v.recallIn; }
            recallSlot.style.display = v.recallStone ? DisplayStyle.Flex : DisplayStyle.None;
            if (!v.recallStone) return;
            bool fighting = me.Vitals != null && me.Vitals.InCombat.Value;
            float left = Mathf.Max(0f, recallReadyAt - Time.time);
            recallCd.style.display = fighting || left > 0.05f ? DisplayStyle.Flex : DisplayStyle.None;
            recallCd.style.height = Length.Percent(fighting ? 100f : Mathf.Clamp01(left / Server.GameServer.RecallWait) * 100f);
            recallText.text = !fighting && left > 0.05f ? Mathf.CeilToInt(left).ToString() : "";
            if (!recallHover || hotTip == null) return;
            hotTipText.text = "<b>Recall stone</b>\n" + (string.IsNullOrEmpty(v.recallTo) ? "Takes you to the stone you are bound to. You aren't bound to one yet." : $"Takes you to {v.recallTo}.")
                + "\n<size=14><color=#a8987f>Not in a fight, and a minute's wait after a fight or a use.</color></size>";
            Rect sb = recallSlot.worldBound;
            float panelW = hotTip.parent != null ? hotTip.parent.worldBound.width : 1920f, panelH = hotTip.parent != null ? hotTip.parent.worldBound.height : 1080f;
            hotTip.style.left = Mathf.Clamp(sb.center.x - 170f, 6f, panelW - 346f);
            hotTip.style.top = StyleKeyword.Auto;
            hotTip.style.bottom = panelH - sb.y + 14f;
            hotTip.style.display = DisplayStyle.Flex;
            hotTip.BringToFront();
        }
    }
}
