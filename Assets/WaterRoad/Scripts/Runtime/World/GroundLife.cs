using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace WaterRoad.World
{
    /// <summary>
    /// The living ground, client side: keeps the ground material bound to the terrain's paint maps,
    /// drives the wind (a slowly wandering direction and strength, shared by grass and gusts), lets
    /// grass step aside around the local player, scrolls the cloud shadows downwind, and applies the
    /// Grass setting (Off / Low / Medium / High, saved on this PC). Runs in the editor too, so the
    /// scene view shows the same ground.
    /// </summary>
    [ExecuteAlways]
    public sealed class GroundLife : MonoBehaviour
    {
        [SerializeField] private Terrain terrain;
        [SerializeField] private Light sun;

        public const string GrassKey = "WR.Grass";
        static readonly float[] Densities = { 0f, 0.4f, 0.7f, 1f };
        static readonly float[] Distances = { 0f, 45f, 60f, 75f };

        static readonly int WindId = Shader.PropertyToID("_WR_Wind");
        static readonly int PusherId = Shader.PropertyToID("_WR_Pusher");
        static readonly int FadeId = Shader.PropertyToID("_WR_GrassFade");

        static GroundLife current;
        UniversalAdditionalLightData sunData;
        Vector2 cookieOffset;

        /// <summary>0 = off, 1 = low, 2 = medium, 3 = high (default).</summary>
        public static int GrassLevel => Mathf.Clamp(PlayerPrefs.GetInt(GrassKey, 3), 0, 3);

        public static void SetGrassLevel(int level)
        {
            PlayerPrefs.SetInt(GrassKey, Mathf.Clamp(level, 0, 3));
            PlayerPrefs.Save();
            if (current != null) current.ApplyGrass();
        }

        private void OnEnable()
        {
            current = this;
            if (terrain == null) terrain = FindAnyObjectByType<Terrain>();
            Bind();
            ApplyGrass();
            if (sun != null) sunData = sun.GetComponent<UniversalAdditionalLightData>();
        }

        private void OnDisable()
        {
            if (current == this) current = null;
            Shader.SetGlobalVector(PusherId, Vector4.zero);
        }

        /// <summary>Points the ground material at this terrain's paint maps (they live inside the terrain data).</summary>
        void Bind()
        {
            if (terrain == null || terrain.terrainData == null) return;
            Material m = terrain.materialTemplate;
            if (m == null || !m.HasProperty("_Ctrl0")) return;
            TerrainData td = terrain.terrainData;
            if (td.alphamapTextureCount > 0) m.SetTexture("_Ctrl0", td.GetAlphamapTexture(0));
            if (td.alphamapTextureCount > 1) m.SetTexture("_Ctrl1", td.GetAlphamapTexture(1));
        }

        void ApplyGrass()
        {
            if (terrain == null) return;
            int level = Application.isPlaying ? GrassLevel : 3;
            terrain.detailObjectDensity = Densities[level];
            terrain.detailObjectDistance = Distances[level];
            Shader.SetGlobalFloat(FadeId, Distances[level]);
        }

        private void Update()
        {
            if (Application.isPlaying && NetworkBootstrap.IsHeadless) { enabled = false; return; }
            float t = Application.isPlaying ? Time.time : (float)(System.DateTime.Now.TimeOfDay.TotalSeconds % 3600.0);

            // Wind from the south-west, wandering about 25 degrees and breathing between calm and breezy.
            float ang = (215f + (Mathf.PerlinNoise(t * 0.004f, 1.7f) - 0.5f) * 50f) * Mathf.Deg2Rad;
            var dir = new Vector2(-Mathf.Sin(ang), -Mathf.Cos(ang));   // blowing toward the north-east
            float strength = Mathf.Lerp(0.7f, 1.3f, Mathf.PerlinNoise(t * 0.02f, 5.3f));
            Shader.SetGlobalVector(WindId, new Vector4(dir.x, dir.y, strength, 1f));

            // Grass steps aside around the local player.
            if (Application.isPlaying && PlayerCharacter.Local != null)
            {
                Vector3 p = PlayerCharacter.Local.transform.position;
                Shader.SetGlobalVector(PusherId, new Vector4(p.x, p.y, p.z, 1.1f));
            }
            else Shader.SetGlobalVector(PusherId, Vector4.zero);

            // Cloud shadows drift downwind, about 5 m/s.
            if (sunData != null && Application.isPlaying)
            {
                cookieOffset += dir * (5f * strength * Time.deltaTime);
                cookieOffset = new Vector2(Mathf.Repeat(cookieOffset.x, 420f), Mathf.Repeat(cookieOffset.y, 420f));   // the cookie tiles every 420 m
                sunData.lightCookieOffset = cookieOffset;
            }
        }
    }
}
