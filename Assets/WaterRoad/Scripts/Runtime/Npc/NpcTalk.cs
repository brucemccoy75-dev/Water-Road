using UnityEngine;
using WaterRoad.World;

namespace WaterRoad
{
    /// <summary>
    /// Lets you talk to an NPC that is also a fighter (E), while its synced form says it is willing:
    /// the basement cat, and Ezra once she has been brought down. Added on server and client to NPCs
    /// whose EnemyDef sets <c>talkForms</c>. The server answers "npc:&lt;def id&gt;" like any talker.
    /// </summary>
    public sealed class NpcTalk : MonoBehaviour, IInteractable
    {
        Npc npc;

        public static void Attach(Npc n)
        {
            if (n.Def == null || string.IsNullOrEmpty(n.Def.talkForms) || n.GetComponent<NpcTalk>() != null) return;
            n.gameObject.AddComponent<NpcTalk>().npc = n;
        }

        public string InteractId => "npc:" + (npc != null ? npc.DefId.Value : "");
        public string Prompt => $"E  Talk to {(npc != null ? npc.DisplayName : "them")}";
        public Vector3 Position => transform.position;
        public float Range => 4f;

        /// <summary>Only in a form that talks ("cat", "woman"), and never while dead. A companion (a group mate) only
        /// while you have them targeted (Bruce 12-18: no E prompt hanging over whoever walks beside you).</summary>
        public bool Available => npc != null && npc.Vitals != null && !npc.Vitals.Dead.Value && Talks(npc) && (!npc.IsCompanion || TargetedByLocal(npc));

        static bool TargetedByLocal(Npc n)
        {
            var me = PlayerCharacter.Local != null ? PlayerCharacter.Local.GetComponent<WaterRoad.Combat.Combatant>() : null;
            return me != null && me.Target.Value != null && me.Target.Value == n.NetworkObject;
        }

        public static bool Talks(Npc n) =>
            n != null && n.Def != null && !string.IsNullOrEmpty(n.Def.talkForms) &&
            System.Array.IndexOf(n.Def.talkForms.Split(','), string.IsNullOrEmpty(n.Form.Value) ? "default" : n.Form.Value) >= 0;

        private void OnEnable() => Interactables.Add(this);
        private void OnDisable() => Interactables.Remove(this);
    }
}
