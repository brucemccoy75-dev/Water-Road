using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using WaterRoad.Combat;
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
        /// <summary>Base + Era + allocated points.</summary>
        public readonly SyncVar<Stats> Stats = new SyncVar<Stats>();
        /// <summary>What the worn gear adds.</summary>
        public readonly SyncVar<Stats> GearStats = new SyncVar<Stats>();
        public readonly SyncVar<string> BoundMonolith = new SyncVar<string>();
        public readonly SyncVar<bool> RationReady = new SyncVar<bool>();
        /// <summary>Stat points earned by levelling and not yet spent.</summary>
        public readonly SyncVar<int> UnspentStats = new SyncVar<int>();
        /// <summary>Visible gear: item ids separated by '|' in HumanBodies.AppearanceSlots order (main hand,
        /// off hand, head, chest, arms, hands, legs, feet, back, waist).</summary>
        public readonly SyncVar<string> Appearance = new SyncVar<string>();
        /// <summary>Body type, hair, hair colour, skin and beard (HumanLook.Encode), chosen at creation.</summary>
        public readonly SyncVar<string> Look = new SyncVar<string>();

        public static PlayerCharacter Local { get; private set; }

        public Vitals Vitals { get; private set; }
        public StatusEffects Effects { get; private set; }

        TextMesh nameplate;
        Transform body;
        PersonBody person;

        /// <summary>The animated body, when the people art is installed (client only; null otherwise).</summary>
        public PersonBody Person => person;

        private void Awake()
        {
            Vitals = GetComponent<Vitals>();
            Effects = GetComponent<StatusEffects>();
            body = transform.Find("Body");
        }

        /// <summary>Server, before Spawn: copy the saved character onto the synced fields.</summary>
        public void ServerSetup(CharacterRecord c, GameData data)
        {
            CharacterName.Value = c.Name;
            Era.Value = c.Era;
            Expertise.Value = c.Expertise;
            Level.Value = c.Level;
            Xp.Value = c.Xp;
            Stats.Value = c.TotalStats(data);
            BoundMonolith.Value = c.BoundMonolith;
            c.Flags.TryGetValue("look", out string look);
            Look.Value = HumanLook.From(look, c.Name).Encode();
            int spent = 0;
            for (int i = 0; i < 6; i++) spent += c.Allocated[i];
            UnspentStats.Value = Rules.StatPoints(c.Level) - spent;
        }

        /// <summary>Stats with gear and Rebirth Sickness applied: what every formula uses.</summary>
        public Stats Effective()
        {
            Stats s = Stats.Value + GearStats.Value;
            float sick = Effects != null ? Effects.Magnitude(EffectIds.Rebirth) : 0f;
            return sick > 0 ? Rules.Scale(s, 1f - sick) : s;
        }

        /// <summary>Server: recompute max health and energy from level and effective stats.</summary>
        [Server]
        public void Recompute(bool fill)
        {
            Stats e = Effective();
            Vitals.SetPools(Rules.MaxHealth(Level.Value, e.CON), Rules.MaxEnergy(Level.Value, e.WIS), fill);
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            Effects.Changed += () => Recompute(false);
            Recompute(true);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (IsOwner) Local = this;
            else MakeNameplate();
            CharacterName.OnChange += (_, __, ___) => Refresh();
            Appearance.OnChange += (_, next, __) => GearVisual.Apply(this, next);
            Look.OnChange += (_, __, ___) => Refresh();
            GearVisual.Apply(this, Appearance.Value);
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
            nameplate.color = new Color(0.95f, 0.92f, 0.8f);
            nameplate.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            go.GetComponent<MeshRenderer>().sharedMaterial = nameplate.font.material;
        }

        /// <summary>Swap the capsule for an animated body picked by the character's name.</summary>
        void EnsurePerson()
        {
            string seed = CharacterName.Value;
            if (string.IsNullOrEmpty(seed)) return;
            HumanLook look = HumanLook.From(Look.Value, seed);
            if (person != null && person.Seed == seed)
            {
                if (person.Human == null || person.Look.Encode() == look.Encode()) return;
                // Same sex: re-dress in place. Another sex: a new skeleton, so a new body.
                if (person.Look.Female == look.Female) { person.Dress(look, GearVisual.Items(Appearance.Value)); return; }
            }
            if (person != null) Destroy(person.gameObject);
            person = PersonBody.Attach(transform, seed, Look.Value);
            if (person == null) return;
            foreach (string n in new[] { "Body", "Facing" })
            {
                Transform t = transform.Find(n);
                if (t != null) t.gameObject.SetActive(false);
            }
            GearVisual.Apply(this, Appearance.Value, force: true);
        }

        void Refresh()
        {
            EnsurePerson();
            gameObject.name = $"{CharacterName.Value}{(IsOwner ? " (you)" : "")}";
            if (nameplate != null) nameplate.text = $"{CharacterName.Value}\n<size=36>level {Level.Value}</size>";
        }

        private void LateUpdate()
        {
            // Sitting and dead read on every client: a squat when sitting, lying down when dead.
            if (body != null && Vitals != null)
            {
                Vector3 targetScale = Vitals.Sitting.Value ? new Vector3(0.7f, 0.55f, 0.7f) : new Vector3(0.7f, 0.9f, 0.7f);
                Quaternion targetRot = Vitals.Dead.Value ? Quaternion.Euler(90, 0, 0) : Quaternion.identity;
                body.localScale = Vector3.Lerp(body.localScale, targetScale, Time.deltaTime * 8f);
                body.localRotation = Quaternion.Slerp(body.localRotation, targetRot, Time.deltaTime * 8f);
                body.localPosition = new Vector3(0, Vitals.Dead.Value ? 0.35f : body.localScale.y, 0);
            }
            if (nameplate == null) return;
            Camera cam = Camera.main;
            if (cam != null) nameplate.transform.rotation = Quaternion.LookRotation(nameplate.transform.position - cam.transform.position);
        }
    }
}
