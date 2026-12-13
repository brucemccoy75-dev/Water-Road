using WaterRoad.Data;

namespace WaterRoad.EditorTools
{
    /// <summary>What Greg keeps (2 or 3 of these, need or greed): things prised out of the broken stone's wreck.</summary>
    public static partial class ContentTables
    {
        static partial void ItemsPlains()
        {
            var arm = W("sampling_arm", "Sampling arm", 19, 31, 3.0f, 0x2B2D33, "Greg's weapon: a jointed arm of architect metal prised out of the broken stone's wreck. It still twitches toward living things.");
            arm.rare = true; arm.boss = true; arm.damageType = DamageType.Shock; arm.stats = S(str: 2, intel: 2);
            var plate = Ar("architect_plate", "Architect plate", EquipSlot.Chest, 22, 0x2B2D33, "A curved panel from the wreck round the broken stone, which Greg wore strapped to his chest. Seamless. Warm.");
            plate.rare = true; plate.boss = true; plate.stats = S(con: 3); plate.resistNanite = 15;
            var lens = I("warden_lens", "Dark lens", ItemKind.Armour, EquipSlot.Charm, 0x5FE3E0, "A lens Greg kept on a cord and called the stone's eye. Dark now. Sometimes it lights for a moment when you're not looking at it.");
            lens.rare = true; lens.boss = true; lens.stats = S(intel: 2, wis: 3);
            var band = I("null_band", "Null band", ItemKind.Armour, EquipSlot.Ring, 0x5D6673, "A ring of no metal you know. Your pulse is quieter with it on.");
            band.rare = true; band.boss = true; band.stats = S(con: 2, luck: 2); band.resistNanite = 10;
            var greaves = Ar("lattice_greaves", "Lattice greaves", EquipSlot.Legs, 14, 0x3A3F46, "Leg plates woven from architect wire. They flex with you, a little ahead of you.");
            greaves.rare = true; greaves.boss = true; greaves.stats = S(con: 2, dex: 2);
        }
    }
}
