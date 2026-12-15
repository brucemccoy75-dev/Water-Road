using System.Collections.Generic;
using FishNet.Object;
using UnityEngine;
using UnityEngine.UIElements;
using WaterRoad.Combat;
using WaterRoad.Data;

namespace WaterRoad
{
    /// <summary>
    /// Floating combat text. The server sends each hit and heal with who did it (Vitals.RpcHealthPop),
    /// and the numbers are coloured for this player: yellow for damage you deal, red for damage you
    /// take, green for healing, white for your group's or anyone else's damage on an enemy you are
    /// fighting. Numbers burst out from the body in a fan and drift slowly. The Interface window (O)
    /// sets their size and speed and which kinds show; the settings are kept between sessions.
    /// Loot (Bruce 12-15): items and coin you get float up over your head as white words, one after another.
    /// </summary>
    public sealed partial class Hud
    {
        enum FloatKind { Mine, Taken, Heal, Others, Loot, Xp }
        static readonly string[] FloatKindNames = { "My damage (yellow)", "Damage to me (red)", "Healing (green)", "Group and others on my enemy (white)", "Loot and coin (white words)", "Experience (gold words)" };
        static readonly string[] FloatKindKeys = { "Mine", "Taken", "Heal", "Others", "Loot", "Xp" };
        static readonly Color[] FloatColors =
        {
            new Color32(0xFF, 0xD8, 0x3A, 255),   // yellow
            new Color32(0xFF, 0x46, 0x3A, 255),   // red
            new Color32(0x6E, 0xE8, 0x5C, 255),   // green
            new Color32(0xF6, 0xF2, 0xEA, 255),   // white
            new Color32(0xFF, 0xFF, 0xFF, 255),   // white (loot words)
            new Color32(0xF5, 0xA6, 0x23, 255),   // gold (experience): deeper than the yellow of my damage, so the two never read alike
        };
        const float FloatBaseLife = 2.2f;   // seconds on screen at speed 100%
        const float FloatBaseFont = 38f;    // px at size 100% (was 22 px)

        static float floatSize = 1f, floatSpeed = 1f;
        static readonly bool[] floatShow = { true, true, true, true, true, true };

        sealed class FloatText
        {
            public Label label; public Vector3 world; public Vector2 dir;
            public float born, life, reach, lift;
            public bool words;   // loot and experience: rise straight up at a steady speed, so a queue keeps its spacing
        }
        readonly List<FloatText> floats = new List<FloatText>();
        // Enemies this player is fighting: hit by them, or hitting them, in the last 15 seconds.
        readonly Dictionary<Vitals, float> fightingUntil = new Dictionary<Vitals, float>();
        int floatSide = 1;
        readonly int[] floatCounts = new int[6];
        // Loot words wait their turn, so a kill's coin and drops rise one after another instead of piling up.
        readonly Queue<(string text, FloatKind kind)> lootQueue = new Queue<(string, FloatKind)>();
        float lootNextAt;
        const float LootFont = 0.72f;      // words are longer than numbers, so a little smaller
        const float LootLife = 1.35f;      // and stay longer (x the base life)
        const float LootReach = 190f;      // px risen over that life, at size 100%
        const float LootLine = 1.3f;       // the gap between words, in line heights
        bool floatsHooked;

        static void LoadFloatPrefs()
        {
            floatSize = PlayerPrefs.GetFloat(Pref + "FloatSize", 1f);
            floatSpeed = PlayerPrefs.GetFloat(Pref + "FloatSpeed", 1f);
            for (int i = 0; i < floatShow.Length; i++) floatShow[i] = PlayerPrefs.GetInt(Pref + "Float" + FloatKindKeys[i], 1) != 0;
        }

        static void SaveFloatPrefs()
        {
            PlayerPrefs.SetFloat(Pref + "FloatSize", floatSize);
            PlayerPrefs.SetFloat(Pref + "FloatSpeed", floatSpeed);
            for (int i = 0; i < floatShow.Length; i++) PlayerPrefs.SetInt(Pref + "Float" + FloatKindKeys[i], floatShow[i] ? 1 : 0);
        }

        static void ResetFloatPrefs()
        {
            floatSize = floatSpeed = 1f;
            for (int i = 0; i < floatShow.Length; i++) floatShow[i] = true;
        }

        void HookFloats()
        {
            if (floatsHooked) return;
            floatsHooked = true;
            Vitals.ClientHealthPop += OnHealthPop;
            PlayerActions.LootPop += OnLootPop;
        }

        void UnhookFloats()
        {
            if (!floatsHooked) return;
            floatsHooked = false;
            Vitals.ClientHealthPop -= OnHealthPop;
            PlayerActions.LootPop -= OnLootPop;
        }

        void OnLootPop(string text, bool xp)
        {
            FloatKind kind = xp ? FloatKind.Xp : FloatKind.Loot;
            if (this == null || string.IsNullOrEmpty(text) || !floatShow[(int)kind]) return;
            if (lootQueue.Count < 12) lootQueue.Enqueue((text, kind));
        }

        /// <summary>Lets the next waiting loot word rise over the player's head.</summary>
        void ReleaseLoot()
        {
            if (lootQueue.Count == 0 || Time.unscaledTime < lootNextAt || root == null || root.panel == null) return;
            PlayerCharacter me = PlayerCharacter.Local;
            if (me == null) return;
            var (text, kind) = lootQueue.Dequeue();
            // Set before spawning: SpawnWords runs UpdateFloats, which comes back here (it used to empty the
            // whole queue in one frame, every word on the same spot). The next word waits until this one has
            // risen a line and a bit, whatever the size and speed settings.
            float sizeLerp = Mathf.Lerp(1f, floatSize, 0.6f);
            float risePerSec = LootReach * sizeLerp / (FloatBaseLife * LootLife / Mathf.Max(0.2f, floatSpeed));
            lootNextAt = Time.unscaledTime + LootLine * FloatBaseFont * LootFont * floatSize / risePerSec;
            SpawnWords(me.transform.position + Vector3.up * 2.2f, text, kind, 0f);
        }

        bool InMyParty(NetworkObject who)
        {
            if (who == null) return false;
            var pc = who.GetComponent<PlayerCharacter>();
            List<string> party = PlayerView.Current.party;
            return pc != null && party != null && pc.CharacterName.Value != null && party.Contains(pc.CharacterName.Value);
        }

        void OnHealthPop(Vitals v, int change, NetworkObject source)
        {
            if (this == null || v == null || change == 0 || root == null || root.panel == null) return;
            PlayerCharacter me = PlayerCharacter.Local;
            if (me == null) return;
            float now = Time.unscaledTime;
            bool onMe = v == me.Vitals;
            bool byMe = source != null && source == me.NetworkObject;

            FloatKind kind;
            if (change > 0) kind = FloatKind.Heal;
            else if (onMe)
            {
                kind = FloatKind.Taken;
                var foe = source != null ? source.GetComponent<Vitals>() : null;
                if (foe != null) fightingUntil[foe] = now + 15f;
            }
            else if (byMe)
            {
                kind = FloatKind.Mine;
                fightingUntil[v] = now + 15f;
            }
            else
            {
                bool myEnemy = (Hud.TargetObject != null && Hud.TargetObject == v.NetworkObject)
                    || (fightingUntil.TryGetValue(v, out float until) && until > now);
                // Damage on people (me aside) and fights that aren't mine stay quiet.
                if (v.GetComponent<PlayerCharacter>() != null || !(myEnemy || InMyParty(source))) return;
                kind = FloatKind.Others;
            }
            if (fightingUntil.Count > 64)
            {
                var stale = new List<Vitals>();
                foreach (var kv in fightingUntil) if (kv.Key == null || kv.Value < now) stale.Add(kv.Key);
                foreach (Vitals s in stale) fightingUntil.Remove(s);
            }
            if (!floatShow[(int)kind]) return;   // (the sample button shows every kind, so the colours can be seen)

            // Where: above the nameplate, and not through walls (the plate's own line of sight).
            Vector3 at = v.transform.position + Vector3.up * 2.2f;
            if (!onMe)
            {
                bool found = false;
                foreach (var kv in plates)
                {
                    if (kv.Key == null || kv.Value.vitals != v) continue;
                    if (!kv.Value.seen) return;
                    at = kv.Key.transform.position + Vector3.up * 0.3f;
                    found = true; break;
                }
                if (!found) return;
                Camera cam = Camera.main;
                if (cam == null || Vector3.Distance(cam.transform.position, at) > 45f) return;
            }
            // Numbers on me fan out at least 32 degrees off straight up: that column is the loot and experience words'.
            SpawnFloat(at, change, kind, onMe ? -floatSide * Random.Range(32f, 62f) : float.NaN);
        }

        void SpawnFloat(Vector3 world, int change, FloatKind kind, float angleDeg = float.NaN)
        {
            int n = Mathf.Abs(change);
            SpawnWords(world, change > 0 ? "+" + n : n.ToString(), kind, angleDeg);
        }

        void SpawnWords(Vector3 world, string text, FloatKind kind, float angleDeg = float.NaN)
        {
            if (floats.Count > 48) { floats[0].label.RemoveFromHierarchy(); floats.RemoveAt(0); }
            bool loot = kind == FloatKind.Loot || kind == FloatKind.Xp;
            floatCounts[(int)kind]++;
            Label l = L(root, "float", text);
            l.style.color = FloatColors[(int)kind];
            // Words are longer than numbers, so a little smaller; they rise straight up, slower, and stay longer.
            l.style.fontSize = Mathf.Round(FloatBaseFont * (kind == FloatKind.Mine ? 1.12f : loot ? LootFont : 1f) * floatSize);
            if (loot) { l.style.whiteSpace = WhiteSpace.NoWrap; l.style.unityTextOutlineWidth = 1.6f; }
            // Radiating out: alternate left and right of straight up, so a burst fans out instead of stacking.
            floatSide = -floatSide;
            float ang = (float.IsNaN(angleDeg) ? floatSide * Random.Range(14f, 58f) : angleDeg) * Mathf.Deg2Rad;
            floats.Add(new FloatText
            {
                label = l,
                world = world,
                dir = new Vector2(Mathf.Sin(ang), -Mathf.Cos(ang)),   // panel y runs down
                born = Time.unscaledTime,
                life = FloatBaseLife * (loot ? LootLife : 1f) / Mathf.Max(0.2f, floatSpeed),
                reach = (loot ? LootReach : Random.Range(85f, 120f)) * Mathf.Lerp(1f, floatSize, 0.6f),
                words = loot,
                // Born a little above the anchor, clear of the nameplate's name and level lines.
                lift = 26f * Mathf.Lerp(1f, floatSize, 0.6f),
            });
            UpdateFloats();
        }

        void UpdateFloats()
        {
            ReleaseLoot();
            Camera cam = Camera.main;
            for (int i = floats.Count - 1; i >= 0; i--)
            {
                FloatText f = floats[i];
                float age = Time.unscaledTime - f.born;
                if (age > f.life || cam == null || root.panel == null) { f.label.RemoveFromHierarchy(); floats.RemoveAt(i); continue; }
                if (cam.WorldToViewportPoint(f.world).z <= 0) { f.label.style.display = DisplayStyle.None; continue; }
                f.label.style.display = DisplayStyle.Flex;
                float t = age / f.life;
                // Numbers: a quick burst out, then a slow drift. Words: a steady rise (an eased one let each word
                // catch up with the one before it, and they all ended stacked at the top).
                float ease = f.words ? t : 1f - (1f - t) * (1f - t) * (1f - t);
                Vector2 pp = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, f.world, cam) + f.dir * f.reach * ease + new Vector2(0f, -f.lift);   // panel y runs down
                f.label.style.left = pp.x; f.label.style.top = pp.y;
                f.label.style.opacity = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                float pop = Mathf.Clamp01(age / 0.18f);
                f.label.style.scale = new Scale(Vector3.one * Mathf.Lerp(f.words ? 1.2f : 1.5f, 1f, pop));
            }
        }

        /// <summary>Bot: how many numbers of each kind have shown, and the settings.</summary>
        partial void BotFloats()
        {
            Debug.Log($"[WaterRoad] bot: floats mine {floatCounts[0]} taken {floatCounts[1]} heal {floatCounts[2]} others {floatCounts[3]} loot {floatCounts[4]} xp {floatCounts[5]} on screen {floats.Count} size {floatSize:F2} speed {floatSpeed:F2}");
        }

        /// <summary>Bot: one number of each kind over the player, as the options' sample button does.</summary>
        partial void BotFloatSample()
        {
            if (PlayerCharacter.Local == null || root == null || root.panel == null) return;
            Vector3 at = PlayerCharacter.Local.transform.position + Vector3.up * 2.2f;
            int[] amounts = { -24, -11, 9, -7 };
            float[] angles = { -62f, -34f, 34f, 62f };   // spread out, so each colour can be read, and clear of the words going straight up
            for (int i = 0; i < amounts.Length; i++) SpawnFloat(at, amounts[i], (FloatKind)i, angles[i]);
            lootNextAt = Mathf.Max(lootNextAt, Time.unscaledTime + 0.5f);   // the numbers fan out first, then the words rise
            lootQueue.Enqueue(("+42 XP", FloatKind.Xp));
            lootQueue.Enqueue(("12 silver", FloatKind.Loot));
            lootQueue.Enqueue(("Cloth shirt", FloatKind.Loot));
            lootQueue.Enqueue(("Rabbit pelt x2", FloatKind.Loot));
        }

        /// <summary>The Interface window's section for floating combat text. Returns true when something changed.</summary>
        bool DrawFloatOptions()
        {
            UL.Space(8);
            UL.Label("<b><color=#FFD27A>Floating combat text</color></b>");
            float s = floatSize, p = floatSpeed;
            floatSize = Slider("Number size", floatSize, 0.6f, 2f, $"{floatSize * 100:F0}%");
            floatSpeed = Slider("Number speed", floatSpeed, 0.4f, 2f, $"{floatSpeed * 100:F0}%");
            bool changed = s != floatSize || p != floatSpeed, toggled = false;
            for (int i = 0; i < floatShow.Length; i++)
            {
                Color old = GUI.contentColor;
                // Each line in its own colour; the red one lifted towards pink so it reads on the dark window.
                GUI.contentColor = i == (int)FloatKind.Taken ? Color.Lerp(FloatColors[i], Color.white, 0.45f) : FloatColors[i];
                bool b = UL.Toggle(floatShow[i], " " + FloatKindNames[i]);
                GUI.contentColor = old;
                if (b != floatShow[i]) { floatShow[i] = b; toggled = true; }
            }
            if (UL.Button("Show sample numbers") && PlayerCharacter.Local != null && root != null && root.panel != null)
            {
                BotFloatSample();
            }
            if (toggled) SaveLayout();
            return changed;
        }
    }
}
