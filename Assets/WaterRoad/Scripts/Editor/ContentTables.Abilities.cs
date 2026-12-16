using System.IO;
using WaterRoad.Data;

namespace WaterRoad.EditorTools
{
    public static partial class ContentTables
    {
        static AbilityDef A(string dir, string id, string name, string expertise, int rank, float cost, float ready, float cd,
            AbilityTarget target, string desc, string icon)
        {
            Directory.CreateDirectory(dir + "/Abilities");
            var a = GameDataBuilder.Asset<AbilityDef>($"{dir}/Abilities/{id}.asset");
            a.id = id; a.displayName = name; a.expertise = expertise; a.rank = rank; a.cost = cost; a.readying = ready;
            a.cooldown = cd; a.target = target; a.description = desc; a.iconText = icon;
            a.range = target == AbilityTarget.Enemy ? 20f : 0f;
            return a;
        }

        /// <summary>The design doc's ability table. Costs are a share of the full pool.</summary>
        public static AbilityDef[] Abilities(string dir)
        {
            var taunt = A(dir, "taunt", "Taunt", "building", 1, 0.10f, 0f, 8f, AbilityTarget.Enemy,
                "Jump to the top of the target's hate list plus 10%; it must attack you for 3 s.", "Ta");
            taunt.range = 12f;
            var kick = A(dir, "kick", "Kick", "building", 1, 0.08f, 0f, 10f, AbilityTarget.Enemy,
                "A hard kick to an enemy within reach: physical damage (more with STR), through their armour.", "Ki");
            kick.range = 4f; kick.damageType = DamageType.Physical; kick.damageMin = 6; kick.damageMax = 10; kick.hate = 3f;
            // Bait (Bruce 12-14): the Warrior's crowd control. Split one of a pair off before the fight.
            var bait = A(dir, "bait", "Bait", "building", 1, 0.05f, 0f, 20f, AbilityTarget.Enemy,
                "Toss a coin near an enemy that hasn't seen you: it wanders over alone to look, and if you take it on there its friends stay put. It may spot you as you throw (less likely with LUCK, and a little with DEX).", "Ba");
            bait.range = 25f;
            var brace = A(dir, "brace", "Brace", "building", 1, 0.15f, 0f, 20f, AbilityTarget.Self,
                "Take 30% less damage and block 15% more for 6 s.", "Br");
            brace.duration = 6f; brace.magnitude = 0.3f;
            var warcry = A(dir, "warcry", "Warcry", "building", 2, 0.15f, 0f, 30f, AbilityTarget.Self,
                "Deal 30% more damage but have 20% less armour and block for 10 s; enemies fighting within 10 m turn on you.", "Wc");
            warcry.duration = 10f; warcry.magnitude = 0.3f; warcry.radius = 10f; warcry.hate = 6f;
            var wall = A(dir, "quick_wall", "Quick Wall", "building", 2, 0.25f, 1.5f, 30f, AbilityTarget.Self,
                "Raise a 4 m barricade in front of you for 10 s. It blocks movement and arrows; enemies must go around.", "QW");
            wall.duration = 10f;
            var fortify = A(dir, "fortify", "Fortify", "building", 3, 0.40f, 2f, 60f, AbilityTarget.Self,
                "Everyone within 10 m gets +25% armour and resists for 15 s.", "Fo");
            fortify.duration = 15f; fortify.magnitude = 0.25f; fortify.radius = 10f;
            // Mend (Bruce 12-14): the Warrior binds their own wounds. Its id is field_mend: "mend" is the Echo.
            var fieldMend = A(dir, "field_mend", "Mend", "building", 3, 0.15f, 0f, 45f, AbilityTarget.Self,
                "Bind your wounds: heal 20 to 50% of the health you are missing. Out of a fight it always works. In one it may fail (CON, and a little INT, make it surer), and with bad luck it goes wrong and costs you 20% of your health.", "Md");
            // Dual Wield (Bruce 12-15): a Warrior passive. The numbers live in CombatRules (Off*).
            var dualWield = A(dir, "dual_wield", "Dual Wield", "building", 3, 0f, 0f, 0f, AbilityTarget.Self,
                "Passive. Carry a one-handed weapon in your off hand (no shield then). It swings on its own, 20% slower than it would in your main hand, hits for half (1% more for every 2 DEX over 10, up to 10% more) and misses 10% more often. Its stats count at half.", "DW");
            dualWield.passive = true;

            var spark = A(dir, "spark", "Spark", "electronics", 1, 0.10f, 1f, 6f, AbilityTarget.Enemy,
                "Shock damage to one target.", "Sp");
            spark.damageType = DamageType.Shock; spark.damageMin = 7; spark.damageMax = 12;
            var snare = A(dir, "galvanic_snare", "Galvanic Snare", "electronics", 1, 0.20f, 1.5f, 20f, AbilityTarget.Enemy,
                "Root the target for 6 s (damage can break it after 2 s) and pull its attention to you.", "GS");
            snare.damageType = DamageType.Shock; snare.duration = 6f; snare.hate = 8f;
            var lamp = A(dir, "lamp_of_clarity", "Lamp of Clarity", "electronics", 2, 0.25f, 2f, 45f, AbilityTarget.Self,
                "Set down a lamp for 15 s: everyone within 8 m regains energy twice as fast and resists shock. Its light shows hidden things.", "La");
            lamp.duration = 15f; lamp.radius = 8f; lamp.magnitude = 1f;
            var arc = A(dir, "arc_chain", "Arc Chain", "electronics", 3, 0.40f, 2.5f, 30f, AbilityTarget.Enemy,
                "Shock damage to up to 3 enemies within 8 m of each other; the first is stunned for 2 s.", "AC");
            arc.damageType = DamageType.Shock; arc.damageMin = 10; arc.damageMax = 16; arc.duration = 2f; arc.radius = 8f;
            // Recharge (Bruce 12-15): the Inventor's own blood for current. 10% of full health for 5% of full Charge.
            var recharge = A(dir, "recharge", "Recharge", "electronics", 1, 0f, 0f, 15f, AbilityTarget.Self,
                "Push your own body into the cells: lose 10% of your full health and gain 5% of your full Charge. It won't take your last health.", "Rg");
            recharge.magnitude = 0.05f;
            // Electrify (Bruce 12-15): a small shock and a building damage over time for 20 s.
            var electrify = A(dir, "electrify", "Electrify", "electronics", 2, 0.20f, 1.5f, 20f, AbilityTarget.Enemy,
                "A small shock, then current that builds on the target for 20 s: every 2 s it hurts a little more than before (shock damage, more with INT).", "El");
            electrify.damageType = DamageType.Shock; electrify.damageMin = 4; electrify.damageMax = 6; electrify.duration = 20f; electrify.magnitude = 30f;
            // Charge Skin (Bruce 12-15): a damage shield. Cast on the friend you target (a player or a companion), else yourself.
            var chargeSkin = A(dir, "charge_skin", "Charge Skin", "electronics", 2, 0.15f, 1f, 8f, AbilityTarget.Self,
                "Wrap yourself, or the friend you target, in crackling charge for 3 minutes: anything that strikes them up close takes shock damage back, INT/5 (rounded up) every hit.", "CS");
            chargeSkin.range = 30f; chargeSkin.duration = 180f; chargeSkin.damageType = DamageType.Shock;
            // Mechanical Med Kit (Bruce 12-15): a big heal on yourself or the friend you target, at a big Charge price.
            var medKit = A(dir, "med_kit", "Mechanical Med Kit", "electronics", 2, 0.50f, 1.5f, 60f, AbilityTarget.Self,
                "Unfold a clicking kit of clamps, wire stitches and a jolt to the heart: heal yourself, or the friend you target, for 50% of their full health. Costs half your Charge.", "MK");
            medKit.range = 30f; medKit.magnitude = 0.5f;

            // Echoes: architect nanite tech, learned from Memory Threads (any Era, any expertise). WIS powers them.
            var recall = A(dir, "recall", "Recall", "echo", 0, 0.20f, 4f, 600f, AbilityTarget.Self,
                "Fold the world and step out at the stone you are bound to. 4 s to ready; any hit can break it.", "Rc");
            var mend = A(dir, "mend", "Mend", "echo", 0, 0.20f, 1f, 30f, AbilityTarget.Self,
                "Hum the three notes: heal 30% of your health over 12 s (more with WIS).", "Me");
            mend.duration = 12f; mend.magnitude = 0.3f;
            var sight = A(dir, "sight_of_makers", "Sight of the Makers", "echo", 0, 0.10f, 0f, 60f, AbilityTarget.Self,
                "For 30 s (longer with WIS) see the architects' hidden markings within 40 m.", "Si");
            sight.duration = 30f; sight.radius = 40f;

            // Skills come with levels now (Classes.SkillLevel has the same table for old assets).
            taunt.level = 1; kick.level = 1; bait.level = 2; brace.level = 2; warcry.level = 3; wall.level = 5; fieldMend.level = 6; dualWield.level = 6; fortify.level = 7;
            spark.level = 1; recharge.level = 1; snare.level = 2; chargeSkin.level = 3; medKit.level = 3; lamp.level = 4; electrify.level = 5; arc.level = 6;

            return new[] { taunt, kick, bait, brace, warcry, wall, fieldMend, dualWield, fortify, spark, recharge, snare, chargeSkin, medKit, lamp, electrify, arc, recall, mend, sight };
        }
    }
}
