using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using WaterRoad.Data;
using WaterRoad.Server;

namespace WaterRoad
{
    /// <summary>
    /// Who a player object is: name, Era, Expertise, level and stats, set by the server from the
    /// save file and synced to everyone. Draws a nameplate over the head for the other players.
    /// </summary>
    public sealed class PlayerCharacter : NetworkBehaviour
    {
        public readonly SyncVar<string> CharacterName = new SyncVar<string>();
        public readonly SyncVar<string> Era = new SyncVar<string>();
        public readonly SyncVar<string> Expertise = new SyncVar<string>();
        public readonly SyncVar<int> Level = new SyncVar<int>(1);
        public readonly SyncVar<long> Xp = new SyncVar<long>();
        public readonly SyncVar<Stats> Stats = new SyncVar<Stats>();

        public static PlayerCharacter Local { get; private set; }

        TextMesh nameplate;

        /// <summary>Server, before Spawn: copy the saved character onto the synced fields.</summary>
        public void ServerSetup(CharacterRecord c, GameData data)
        {
            CharacterName.Value = c.Name;
            Era.Value = c.Era;
            Expertise.Value = c.Expertise;
            Level.Value = c.Level;
            Xp.Value = c.Xp;
            Stats.Value = c.TotalStats(data);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (IsOwner) Local = this;
            else MakeNameplate();
            CharacterName.OnChange += (_, __, ___) => Refresh();
            Level.OnChange += (_, __, ___) => Refresh();
            Refresh();
        }

        public override void OnStopClient()
        {
            base.OnStopClient();
            if (Local == this) Local = null;
        }

        void MakeNameplate()
        {
            var go = new GameObject("Nameplate");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0, 2.25f, 0);
            nameplate = go.AddComponent<TextMesh>();
            nameplate.anchor = TextAnchor.MiddleCenter;
            nameplate.alignment = TextAlignment.Center;
            nameplate.characterSize = 0.06f;
            nameplate.fontSize = 48;
            nameplate.color = new Color(1f, 0.95f, 0.8f);
            nameplate.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            go.GetComponent<MeshRenderer>().sharedMaterial = nameplate.font.material;
        }

        void Refresh()
        {
            gameObject.name = $"{CharacterName.Value}{(IsOwner ? " (you)" : "")}";
            if (nameplate != null) nameplate.text = $"{CharacterName.Value}\n<size=36>level {Level.Value}</size>";
        }

        private void LateUpdate()
        {
            if (nameplate == null) return;
            Camera cam = Camera.main;
            if (cam != null) nameplate.transform.rotation = Quaternion.LookRotation(nameplate.transform.position - cam.transform.position);
        }
    }
}
