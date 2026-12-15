using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using WaterRoad.Combat;
using WaterRoad.Data;

namespace WaterRoad
{
    /// <summary>
    /// Buffs and debuffs on you (12-13): a row of tiles just above the hotbar, each with the skill's
    /// icon (or two letters), the time left under it, a red edge if it hurts you, and a tooltip on hover
    /// saying what it does. Replaces the small text chips under the unit frame that were easy to miss.
    /// </summary>
    public sealed partial class Hud
    {
        /// <summary>The skill an effect comes from (for its icon and description).</summary>
        static string EffectSkill(string effect) => effect switch
        {
            EffectIds.Brace => "brace",
            EffectIds.Warcry => "warcry",
            EffectIds.Fortify => "fortify",
            EffectIds.Lamp => "lamp_of_clarity",
            EffectIds.ChargeSkin => "charge_skin",
            EffectIds.Mend => "mend",
            EffectIds.Sight => "sight_of_makers",
            _ => null,
        };

        static string EffectText(string id) => id switch
        {
            EffectIds.Rebirth => "You came back weak: slower and softer for a while. Sit by the stone until it passes.",
            EffectIds.RationXp => "25% more experience while it lasts.",
            EffectIds.RationSpeed => "You move faster.",
            EffectIds.RationRecovery => "Health and energy come back faster.",
            EffectIds.Stun => "You can't act.",
            EffectIds.Root => "You can't move.",
            EffectIds.Slow => "You move slower.",
            EffectIds.Taunted => "Something has your attention: you must attack it.",
            EffectIds.Returning => "Folding the world back to your stone.",
            EffectIds.NightSight => "You see better in the dark.",
            EffectIds.FoodAttack => "You hit a little harder (+8%).",
            EffectIds.FoodDefence => "Your armour counts for a little more (+10%).",
            EffectIds.FoodSpeed => "You move a little faster (+8%).",
            EffectIds.FoodRecovery => "Health and energy come back a little faster (+20%).",
            _ => null,
        };

        static string EffectFace(string id)
        {
            string n = EffectIds.Name(id);
            string[] w = n.Split(' ');
            return w.Length > 1 ? $"{w[0][0]}{w[1][0]}" : n.Substring(0, Mathf.Min(2, n.Length));
        }

        static string TimeLeft(float left) => left < 0 ? "" : left >= 60 ? $"{Mathf.CeilToInt(left / 60f)}m" : $"{Mathf.CeilToInt(left)}s";

        static string EffectTip(EffectState e, float left)
        {
            string skill = EffectSkill(e.Id);
            AbilityDef d = skill != null ? GameData.Get().Ability(skill) : null;
            string what = d != null ? d.description : EffectText(e.Id) ?? "";
            string mag = e.Id == EffectIds.Rebirth ? $" (-{e.Magnitude:P0})" : "";
            string time = left < 0 ? "" : $"   <size=13><color=#a8987f>{TimeLeft(left)} left</color></size>";
            string colour = EffectIds.IsHarmful(e.Id) ? "#ff9a8a" : "#9fe58a";
            return $"<b><color={colour}>{EffectIds.Name(e.Id)}{mag}</color></b>{time}\n{what}";
        }

        static Texture2D EffectIcon(string id) => Icons.Skill(EffectSkill(id));

        static List<EffectState> MyEffects(PlayerCharacter me) =>
            me != null && me.Effects != null ? me.Effects.All().Where(e => e.Id != EffectIds.Readying).ToList() : new List<EffectState>();

        // ---- Classic HUD ----

        /// <summary>Tiles above the hotbar (classic HUD, Z = 1), with a tooltip on hover.</summary>
        void DrawBuffs(PlayerCharacter me)
        {
            var list = MyEffects(me);
            if (list.Count == 0) return;
            const float size = 40, gap = 6;
            float x0 = Screen.width / 2f - (6 * 54 + 5 * 6) / 2f, y = Screen.height - 128 - 22 - size - 8;   // above the readying bar
            var face = new GUIStyle(UI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15, fontStyle = FontStyle.Bold };
            var time = new GUIStyle(UI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = 13 };
            time.normal.textColor = FogWhite;
            int over = -1;
            for (int i = 0; i < list.Count; i++)
            {
                EffectState e = list[i];
                Rect r = new Rect(x0 + i * (size + gap), y, size, size);
                bool harm = EffectIds.IsHarmful(e.Id);
                Fill(r, harm ? new Color(0.85f, 0.3f, 0.25f, 0.95f) : new Color(0.5f, 0.85f, 0.45f, 0.9f));
                Rect inner = new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4);
                Fill(inner, new Color(0.08f, 0.07f, 0.06f, 0.92f));
                Texture2D pic = EffectIcon(e.Id);
                if (pic != null) Pic(inner, pic, 1f);
                else { face.normal.textColor = harm ? new Color(1f, 0.6f, 0.55f) : new Color(0.75f, 0.95f, 0.7f); UI.Label(inner, EffectFace(e.Id), face); }
                UI.Label(new Rect(r.x - 6, r.yMax + 1, r.width + 12, 18), TimeLeft(me.Effects.Remaining(e)), time);
                if (r.Contains(MouseP)) over = i;
            }
            if (over >= 0 && Event.current.type == EventType.Repaint)
                HotbarTooltipBox(EffectTip(list[over], me.Effects.Remaining(list[over])), new Rect(x0 + over * (size + gap), y, size, size));
        }

        // ---- Modern HUD ----

        List<EffectState> shownEffects = new List<EffectState>();
        int buffOver = -1;

        /// <summary>Each frame (modern HUD): one tile per effect in the row above the hotbar.</summary>
        void UpdateBuffs(PlayerCharacter me)
        {
            shownEffects = MyEffects(me);
            while (effectsRow.childCount < shownEffects.Count) NewBuffTile(effectsRow.childCount);
            for (int i = 0; i < effectsRow.childCount; i++)
            {
                VisualElement tile = effectsRow[i];
                if (i >= shownEffects.Count) { tile.style.display = DisplayStyle.None; continue; }
                EffectState e = shownEffects[i];
                bool harm = EffectIds.IsHarmful(e.Id);
                tile.EnableInClassList("harm", harm);
                var icon = tile.Q(className: "buff-icon");
                Texture2D pic = EffectIcon(e.Id);
                if (icon.userData as Texture2D != pic)
                {
                    icon.userData = pic;
                    icon.style.backgroundImage = pic != null ? new StyleBackground(pic) : new StyleBackground(StyleKeyword.None);
                    icon.style.display = pic != null ? DisplayStyle.Flex : DisplayStyle.None;
                }
                tile.Q<Label>(className: "buff-face").text = pic != null ? "" : EffectFace(e.Id);
                tile.Q<Label>(className: "buff-time").text = TimeLeft(me.Effects.Remaining(e));
                tile.style.display = DisplayStyle.Flex;
            }
            if (buffOver >= 0)
            {
                if (buffOver >= shownEffects.Count) { buffOver = -1; if (hotTip != null) hotTip.style.display = DisplayStyle.None; }
                else ShowBuffTip(buffOver);
            }
        }

        void NewBuffTile(int k)
        {
            var tile = E(effectsRow, "buff", PickingMode.Position);
            E(tile, "buff-icon");
            L(tile, "buff-face");
            L(tile, "buff-time");
            tile.RegisterCallback<PointerEnterEvent>(_ => { buffOver = k; ShowBuffTip(k); });
            tile.RegisterCallback<PointerLeaveEvent>(_ => { if (buffOver == k) { buffOver = -1; if (hotTip != null) hotTip.style.display = DisplayStyle.None; } });
        }

        void ShowBuffTip(int k)
        {
            if (hotTip == null || k < 0 || k >= shownEffects.Count || k >= effectsRow.childCount) return;
            PlayerCharacter me = PlayerCharacter.Local;
            if (me == null || me.Effects == null) return;
            string tip = EffectTip(shownEffects[k], me.Effects.Remaining(shownEffects[k]));
            if (hotTipText.text != tip) hotTipText.text = tip;
            Rect tb = effectsRow[k].worldBound;
            float panelW = hotTip.parent != null ? hotTip.parent.worldBound.width : 1920f;
            float panelH = hotTip.parent != null ? hotTip.parent.worldBound.height : 1080f;
            hotTip.style.left = Mathf.Clamp(tb.center.x - 170f, 6f, panelW - 346f);
            hotTip.style.top = StyleKeyword.Auto;
            hotTip.style.bottom = panelH - tb.y + 8f;
            hotTip.style.display = DisplayStyle.Flex;
            hotTip.BringToFront();
        }
    }
}
