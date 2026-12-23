using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using WaterRoad.Combat;

namespace WaterRoad.World
{
    /// <summary>
    /// How the Reborn house feels from inside, client only: the sky and sun go away and a vignette
    /// squeezes the edges. The three floors above ground are warm and dry with a thin plum haze; under
    /// the house it is cold, close and wet, and water drips round you from the ceiling. Everywhere there
    /// is a low draught, and now and then a long creak of wood or iron somewhere you can't see. Going
    /// from one floor to another is a short fade up from black. Runs after Atmosphere (which sets the
    /// outdoor light every frame) and wins while you are inside. It also lifts the shade in the estate's
    /// grounds, where the hedges and the graveyard pines would otherwise be black at noon.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public sealed class DungeonMood : MonoBehaviour
    {
        // Dark, but never black: the walls must read at ten metres without a torch, and the torches,
        // the player's own lantern and the fog do the rest. These are gamma colours and Unity turns
        // them into the ambient probe in linear light, so a "dark" 0.07 is 0.006 on screen: the first
        // cut (ambient 0.07, fog 0.048) drew a black screen with a few orange dots in the built client.
        static readonly Color WetFog = new Color(0.05f, 0.065f, 0.063f), HouseFog = new Color(0.085f, 0.06f, 0.075f);
        internal static Color Fog { get; private set; } = HouseFog;
        static readonly Color AmbSky = new Color(0.36f, 0.40f, 0.42f), AmbEq = new Color(0.27f, 0.30f, 0.30f), AmbGround = new Color(0.14f, 0.15f, 0.14f);
        const float WetDensity = 0.022f, HouseDensity = 0.009f;
        internal static float FogDensity { get; private set; } = HouseDensity;
        static readonly Color WetFilter = new Color(0.86f, 0.95f, 0.92f), HouseFilter = new Color(1f, 0.95f, 0.92f);
        static readonly Color GroundsAdd = new Color(0.2f, 0.185f, 0.19f), MazeAdd = new Color(0.4f, 0.38f, 0.37f);
        static readonly Color AmbientAdd = new Color(0.27f, 0.27f, 0.255f);   // working light: people get things done down here (Bruce 12-13)
        static readonly Color HouseAdd = new Color(0.42f, 0.4f, 0.39f);        // the three floors above ground: people live here
        static readonly int AmbientAddId = Shader.PropertyToID("_WRAmbientAdd");
        // Bitter tea's night sight (the Reborn's first gift): a dim, faintly red light on everything, anywhere.
        static readonly Color NightAdd = new Color(0.34f, 0.25f, 0.23f);
        float night, grounds, maze, wet, dark;
        int lastFloor = -2;
        Vector3 lastAt;
        ColorAdjustments grade;

        /// <summary>0 outside, 1 below (smoothed).</summary>
        public static float Below { get; private set; }

        Volume volume;
        Light sun;
        GameObject outdoorLife;
        ParticleSystem drips;
        AudioSource draught, near, far;
        CarriedLight lantern;

        AudioClip[] dripClips, creakClips;
        float nextDrip, nextCreak;
        CameraClearFlags outdoorClear;
        bool wasBelow;

        private void Start()
        {
            if (NetworkBootstrap.IsHeadless) { enabled = false; return; }
            volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 50f;
            volume.weight = 0f;
            volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var vig = volume.profile.Add<Vignette>(true);
            vig.intensity.Override(0.32f);
            vig.smoothness.Override(0.5f);
            vig.color.Override(new Color(0.02f, 0.03f, 0.03f));
            var col = volume.profile.Add<ColorAdjustments>(true);
            col.saturation.Override(-22f);
            col.postExposure.Override(0.35f);
            col.colorFilter.Override(HouseFilter);
            grade = col;
            foreach (Light l in FindObjectsByType<Light>())
                if (l.type == LightType.Directional) { sun = l; break; }
            var life = FindAnyObjectByType<GroundLife>();
            if (life != null) outdoorLife = life.gameObject;
            drips = MakeDrips();
            // A lantern's worth of warm light round the player while below, so the floor at your feet
            // and the enemy in front of you are never lost in the dark. A carried-light pool (12-17), not a
            // point light: a point light 2 m over the player lit the top of their head white and the floor
            // hardly at all. A torch or orb in the Light slot adds its own pool on top.
            var lg = new GameObject("Dungeon Lantern");
            lg.transform.SetParent(transform, false);
            lantern = lg.AddComponent<CarriedLight>();
            lantern.color = new Color(1f, 0.8f, 0.6f); lantern.reach = 9f; lantern.flicker = false;
            lantern.brightness = 0f; lantern.enabled = false;

            dripClips = new[] { Drip(1500f, 0.18f), Drip(1150f, 0.22f), Drip(1900f, 0.14f), Drip(900f, 0.25f) };
            creakClips = new[] { Creak(110f, 1.6f, 0.35f), Creak(70f, 2.2f, 0.5f), Creak(160f, 1.1f, 0.2f) };
            draught = Source("Draught", 0f, Draught(), true, 0f);
            near = Source("Drips", 1f, null, false, 0.5f);
            far = Source("Creaks", 1f, null, false, 0.45f);
            far.minDistance = 6f; far.maxDistance = 40f;
        }

        private void OnDisable() { Shader.SetGlobalVector(AmbientAddId, Vector4.zero); Hud.Blackout = 0f; }

        AudioSource Source(string name, float spatial, AudioClip clip, bool loop, float volume)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.spatialBlend = spatial; s.clip = clip; s.loop = loop; s.volume = volume; s.dopplerLevel = 0f;
            s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 1.5f; s.maxDistance = 18f;
            if (loop && clip != null) s.Play();
            return s;
        }

        private void LateUpdate()
        {
            Vector3 p = PlayerCharacter.Local != null ? PlayerCharacter.Local.transform.position
                      : Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            bool below = DungeonLayout.Inside(p);
            // Through a door between floors (or the front door): a moment of black, then the room comes up.
            DungeonLayout.Floor floor = DungeonLayout.FloorAt(p);
            int index = floor?.index ?? -1;
            if (lastFloor != -2 && (index != lastFloor || below && (p - lastAt).sqrMagnitude > 12f * 12f))
            {
                dark = 1f;
                if (below) { Below = 1f; wet = index == DungeonLayout.Under ? 1f : 0f; }
            }
            lastFloor = PlayerCharacter.Local != null ? index : -2;
            lastAt = p;
            dark = Mathf.MoveTowards(dark, 0f, Time.deltaTime / 0.9f);
            Hud.Blackout = Mathf.Clamp01(dark * 1.6f);
            wet = Mathf.MoveTowards(wet, index == DungeonLayout.Under ? 1f : 0f, Time.deltaTime);
            Fog = Color.Lerp(HouseFog, WetFog, wet);
            FogDensity = Mathf.Lerp(HouseDensity, WetDensity, wet);
            grade.colorFilter.value = Color.Lerp(HouseFilter, WetFilter, wet);
            grade.postExposure.value = Mathf.Lerp(0.55f, 0.35f, wet);
            grade.saturation.value = Mathf.Lerp(-6f, -22f, wet);
            grounds = Mathf.MoveTowards(grounds, EstateLayout.Inside(p) ? 1f : 0f, Time.deltaTime * 0.6f);
            maze = Mathf.MoveTowards(maze, EstateLayout.InMaze(p) ? 1f : 0f, Time.deltaTime * 0.6f);
            Below = Mathf.MoveTowards(Below, below ? 1f : 0f, Time.deltaTime * (below ? 1.5f : 3f));
            if (below != wasBelow)
            {
                wasBelow = below;
                if (outdoorLife != null) outdoorLife.SetActive(!below);
                Camera cam = Camera.main;
                if (cam != null)
                {
                    if (below) { outdoorClear = cam.clearFlags; cam.clearFlags = CameraClearFlags.SolidColor; }
                    else cam.clearFlags = outdoorClear;
                }
            }
            var em = drips.emission; em.enabled = below && wet > 0.5f;
            float k = Below;
            volume.weight = k;
            // Ambient the Stylized shader adds straight on (linear light): it does not depend on how the
            // player turns RenderSettings' trilight colours into a probe, which in the built client left
            // the dungeon black whatever colours were set.
            var fx = PlayerCharacter.Local != null ? PlayerCharacter.Local.GetComponent<StatusEffects>() : null;
            night = Mathf.MoveTowards(night, fx != null && fx.Has(EffectIds.NightSight) ? 1f : 0f, Time.deltaTime * 0.7f);
            Shader.SetGlobalVector(AmbientAddId, (Vector4)(Color.Lerp(HouseAdd, AmbientAdd, wet) * k + NightAdd * night + Color.Lerp(GroundsAdd, MazeAdd, maze) * (grounds * (1f - k))));
            if (k <= 0f && lantern != null) lantern.enabled = false;
            draught.volume = 0.22f * k;
            if (k <= 0f) return;

            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, Fog, k);
            RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, FogDensity, k);
            RenderSettings.ambientSkyColor = Color.Lerp(RenderSettings.ambientSkyColor, AmbSky, k);
            RenderSettings.ambientEquatorColor = Color.Lerp(RenderSettings.ambientEquatorColor, AmbEq, k);
            RenderSettings.ambientGroundColor = Color.Lerp(RenderSettings.ambientGroundColor, AmbGround, k);
            if (sun != null) sun.intensity *= 1f - k;
            if (Camera.main != null) Camera.main.backgroundColor = RenderSettings.fogColor;
            // The forest's own grading weights (ForestMood) do not belong down here.
            foreach (Volume v in FindObjectsByType<Volume>())
                if (v != volume && !v.isGlobal) v.weight *= 1f - k;

            drips.transform.position = p + Vector3.up * 4.6f;
            lantern.enabled = true;
            lantern.brightness = 1.1f * k;
            lantern.transform.position = p + Vector3.up * 1.7f;
            float t = Time.time;
            if (below && wet > 0.5f && t >= nextDrip)
            {
                nextDrip = t + Random.Range(3f, 9f);   // Bruce 12-14: drips were far too frequent (every 0.4-2.2 s)
                near.transform.position = p + new Vector3(Random.Range(-6f, 6f), 1f, Random.Range(-6f, 6f));
                near.pitch = Random.Range(0.85f, 1.2f);
                near.PlayOneShot(dripClips[Random.Range(0, dripClips.Length)], Random.Range(0.25f, 0.6f));
            }
            if (below && t >= nextCreak)
            {
                nextCreak = t + Random.Range(9f, 26f);
                Vector2 r = Random.insideUnitCircle.normalized * Random.Range(10f, 24f);
                far.transform.position = p + new Vector3(r.x, 2f, r.y);
                far.pitch = Random.Range(0.8f, 1.15f);
                far.PlayOneShot(creakClips[Random.Range(0, creakClips.Length)], Random.Range(0.4f, 0.8f));
            }
        }

        ParticleSystem MakeDrips()
        {
            var go = new GameObject("Ceiling Drips");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.startLifetime = 0.9f; main.startSpeed = 0f; main.startSize = 0.02f;
            main.gravityModifier = 1.2f; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 60;
            main.startColor = new Color(0.75f, 0.85f, 0.9f, 0.4f);
            var em = ps.emission; em.rateOverTime = 2f; em.enabled = false;   // was 7 a second
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(16f, 0.1f, 16f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.04f; r.lengthScale = 1.2f;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader != null)
            {
                var m = new Material(shader);
                m.SetColor("_BaseColor", new Color(0.75f, 0.85f, 0.9f, 0.4f));
                r.sharedMaterial = m;
            }
            ps.Play();
            return ps;
        }

        // ---- Sounds, made at start-up (no audio files) ----

        const int Rate = 44100;

        static AudioClip Drip(float hz, float seconds)
        {
            int n = (int)(Rate * seconds);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float f = hz * (1f + 0.6f * Mathf.Exp(-t * 40f));       // the plink falls in pitch
                d[i] = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 22f) * 0.8f;
            }
            var c = AudioClip.Create("drip", n, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        static AudioClip Creak(float hz, float seconds, float bend)
        {
            int n = (int)(Rate * seconds);
            var d = new float[n];
            var rng = new System.Random((int)(hz * 7));
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, u = t / seconds;
                float f = hz * (1f + bend * Mathf.Sin(u * Mathf.PI)) * (1f + 0.04f * Mathf.Sin(t * 37f));
                phase += f / Rate;
                float saw = 2f * (phase - Mathf.Floor(phase)) - 1f;
                float grain = (float)rng.NextDouble() < 0.02f ? 1f : 0.35f;   // stick-slip: wood grabbing
                float env = Mathf.Sin(u * Mathf.PI) * Mathf.Sin(u * Mathf.PI);
                d[i] = saw * grain * env * 0.35f + ((float)rng.NextDouble() - 0.5f) * 0.04f * env;
            }
            var c = AudioClip.Create("creak", n, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        /// <summary>A low draught: brown noise, slowly breathing, 6 s and looped.</summary>
        static AudioClip Draught()
        {
            int n = Rate * 6;
            var d = new float[n];
            var rng = new System.Random(5);
            float b = 0f;
            for (int i = 0; i < n; i++)
            {
                b = Mathf.Clamp(b + ((float)rng.NextDouble() - 0.5f) * 0.02f, -1f, 1f) * 0.998f;
                float t = i / (float)Rate;
                d[i] = b * (0.6f + 0.4f * Mathf.Sin(t * Mathf.PI * 2f / 6f));
            }
            // Fade the seam.
            for (int i = 0; i < 2000; i++) { float k = i / 2000f; d[i] *= k; d[n - 1 - i] *= k; }
            var c = AudioClip.Create("draught", n, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }
    }

    /// <summary>A torch or candle light that will not hold still.</summary>
    public sealed class TorchFlicker : MonoBehaviour
    {
        Light l;
        float baseI, seed;

        private void Start()
        {
            if (NetworkBootstrap.IsHeadless) { enabled = false; return; }
            l = GetComponent<Light>();
            baseI = l != null ? l.intensity : 1f;
            seed = Random.value * 100f;
        }

        private void Update()
        {
            if (l == null) return;
            float t = Time.time * 7f + seed;
            l.intensity = baseI * (0.82f + 0.18f * Mathf.PerlinNoise(t, seed) + 0.06f * Mathf.Sin(t * 3.1f));
        }
    }
}
