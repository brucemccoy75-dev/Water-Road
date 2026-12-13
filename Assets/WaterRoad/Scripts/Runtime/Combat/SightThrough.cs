using UnityEngine;

namespace WaterRoad.Combat
{
    /// <summary>
    /// On a collider that blocks movement but not sight: a coarse blocker box around something whose real
    /// shape is lower (the dungeon stairs: a full-height box over steps that start ankle-high). Line of sight
    /// (Combatant.Sees, nameplates) looks through it; the real shape carries its own collider for sight.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SightThrough : MonoBehaviour { }
}
