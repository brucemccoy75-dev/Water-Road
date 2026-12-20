using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>Quick look at Greg's rock from the editor (12-19): opens the World scene and renders a few
    /// views, by day and by night, to Builds/Logs/greg-shots. Editor renders run brighter than the player.
    /// Batch: Unity -batchmode -quit -executeMethod WaterRoad.EditorTools.GregShots.Run</summary>
    public static class GregShots
    {
        const string ShotDir = "Builds/Logs/greg-shots";

        [MenuItem("Water Road/Dev/Greg Shots")]
        public static void Run()
        {
            EditorSceneManager.OpenScene(WorldBuilder.ScenePath);
            var camGo = new GameObject("Greg Shot Camera", typeof(Camera));
            var cam = camGo.GetComponent<Camera>();
            var main = Camera.main;
            if (main != null) { cam.CopyFrom(main); }
            cam.farClipPlane = 1400f;
            cam.fieldOfView = 55f;
            Light sun = null;
            foreach (var l in Object.FindObjectsByType<Light>()) if (l.type == LightType.Directional) { sun = l; break; }

            Vector3 rock = new Vector3(Wilds.Rock.x, Wilds.RockTop, Wilds.Rock.y);
            float a = 200f * Mathf.Deg2Rad;
            Vector3 lagoon = new Vector3(Wilds.Rock.x + Mathf.Cos(a) * 82f, WorldLayout.WaterLevel + 1.7f, Wilds.Rock.y + Mathf.Sin(a) * 82f);
            Vector3 bridgeMid = new Vector3((Wilds.BridgeHill.x + Wilds.BridgeRock.x) * 0.5f, Wilds.RockTop + 3.5f, (Wilds.BridgeHill.y + Wilds.BridgeRock.y) * 0.5f);
            var views = new (string name, Vector3 pos, Vector3 look)[]
            {
                ("lagoon", lagoon, rock + new Vector3(-25f, -32f, 0f)),
                ("lagoon_wide", lagoon + new Vector3(-30f, 6f, -25f), rock + new Vector3(-15f, -25f, 0f)),
                ("bridge", bridgeMid, rock + new Vector3(0f, 2f, 0f)),
                ("hill", new Vector3(Wilds.HillTop.x + 4f, Wilds.RockTop + 14f, Wilds.HillTop.y - 30f), rock + new Vector3(0f, -12f, 0f)),
                ("top", rock + new Vector3(-30f, 4f, -18f), rock + new Vector3(10f, 2f, 8f)),
                ("south", rock + new Vector3(10f, -30f, -110f), rock + new Vector3(0f, -22f, 0f)),
                ("stair", new Vector3(Wilds.Rock.x - 75f, WorldLayout.WaterLevel + 4f, Wilds.Rock.y + 45f), rock + new Vector3(-40f, -45f, 20f)),
            };
            float day = sun != null ? sun.intensity : 1f;
            Color amb = RenderSettings.ambientLight, ambSky = RenderSettings.ambientSkyColor;
            foreach (bool night in new[] { false, true })
            {
                if (sun != null)
                {
                    sun.intensity = night ? 0.12f : day;
                    if (night) sun.color = new Color(0.55f, 0.65f, 0.9f);
                }
                if (night) { RenderSettings.ambientLight = amb * 0.15f; RenderSettings.ambientSkyColor = ambSky * 0.15f; RenderSettings.ambientEquatorColor *= 0.15f; RenderSettings.ambientGroundColor *= 0.15f; }
                foreach (var v in views)
                {
                    cam.transform.SetPositionAndRotation(v.pos, Quaternion.LookRotation(v.look - v.pos));
                    Snap(cam, $"{v.name}{(night ? "_night" : "")}.png", 1600, 900);
                }
            }
            Object.DestroyImmediate(camGo);
            Debug.Log("[WaterRoad] greg shots written to " + Path.GetFullPath(ShotDir));
        }

        public static void Probe()
        {
            EditorSceneManager.OpenScene(WorldBuilder.ScenePath);
            var terrain = Terrain.activeTerrain;
            var sb = new System.Text.StringBuilder("[WaterRoad] lagoon probe\n");
            for (float deg = 110f; deg <= 260f; deg += 15f)
            {
                float a = deg * Mathf.Deg2Rad, r0 = Wilds.RockRadius(a);
                sb.Append($"{deg:0}: ");
                foreach (float e in new[] { 2f, 5f, 10f, 15f, 20f, 26f })
                {
                    float x = Wilds.Rock.x + Mathf.Cos(a) * (r0 + e), z = Wilds.Rock.y + Mathf.Sin(a) * (r0 + e);
                    sb.Append($"e{e:0}={terrain.SampleHeight(new Vector3(x, 0, z)):0.0}/{WorldBuilder.Height(x, z):0.0}/w{Wilds.LagoonWeight(x, z):0.00}  ");
                }
                sb.Append('\n');
            }
            Debug.Log(sb.ToString());
        }

        static void Snap(Camera cam, string file, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            Directory.CreateDirectory(ShotDir);
            File.WriteAllBytes(Path.Combine(ShotDir, file), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
        }
    }
}
