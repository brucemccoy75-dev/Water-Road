using UnityEngine;

namespace WaterRoad
{
    /// <summary>
    /// A live preview of a body for the login screens (character creation and the character list): a
    /// modular human standing on a lit stage far below the valley, idling and turning slowly, seen by its own
    /// camera into a RenderTexture that the IMGUI screens draw. The camera only runs while a screen asks for
    /// it (Set each frame); otherwise it sleeps.
    /// </summary>
    public sealed class HumanPreview : MonoBehaviour
    {
        static readonly Vector3 Stage = new Vector3(-4000f, -800f, -4000f);
        static HumanPreview instance;

        Camera cam;
        RenderTexture rt;
        Transform turn;
        PersonBody body;
        string shown, shownGear;
        float lastAsked;

        public static HumanPreview Get()
        {
            if (instance != null) return instance;
            if (NetworkBootstrap.IsHeadless || !HumanBodies.Available) return null;
            instance = new GameObject("Human Preview").AddComponent<HumanPreview>();
            return instance;
        }

        void Awake()
        {
            transform.position = Stage;
            turn = new GameObject("Turn").transform;
            turn.SetParent(transform, false);
            rt = new RenderTexture(520, 600, 24) { name = "Human Preview", antiAliasing = 4 };
            var cgo = new GameObject("Preview Camera");
            cgo.transform.SetParent(transform, false);
            cgo.transform.localPosition = new Vector3(0, 0.98f, 3.6f);
            cgo.transform.localRotation = Quaternion.Euler(4f, 180f, 0f);
            cam = cgo.AddComponent<Camera>();
            cam.targetTexture = rt;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.1f, 0.08f, 1f);
            cam.fieldOfView = 34f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 12f;
            cam.enabled = false;
            // Its own light: a warm key from the front left and a cool rim from behind.
            Light Lamp(Vector3 at, Color c, float intensity)
            {
                var l = new GameObject("Preview Light").AddComponent<Light>();
                l.transform.SetParent(transform, false);
                l.transform.localPosition = at;
                l.type = LightType.Point;
                l.range = 9f;
                l.color = c;
                l.intensity = intensity;
                l.shadows = LightShadows.None;
                return l;
            }
            Lamp(new Vector3(-1.6f, 2.4f, 2.4f), new Color(1f, 0.92f, 0.8f), 3.2f);
            Lamp(new Vector3(1.8f, 1.6f, -1.8f), new Color(0.7f, 0.8f, 1f), 2.2f);
            Lamp(new Vector3(0.6f, 0.4f, 2.6f), new Color(1f, 0.85f, 0.7f), 0.9f);
        }

        /// <summary>Show this look (dressed in `appearance`, or base clothes) and keep the camera running.</summary>
        public Texture Set(HumanLook look, string seed, string appearance = null)
        {
            lastAsked = Time.unscaledTime;
            string key = look.Encode() + "/" + seed;
            if (body == null || shown == null || HumanLook.From(shown.Substring(0, 5), seed).Female != look.Female)
            {
                if (body != null) Destroy(body.gameObject);
                body = PersonBody.Attach(turn, seed, look.Encode());
                shownGear = null;
                if (body != null && body.Anim != null)
                {
                    body.Anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    body.Anim.SetBool("Grounded", true);
                }
                if (body != null) body.enabled = false;   // no owner moving: the stage drives it
            }
            if (body != null && (key != shown || appearance != shownGear))
            {
                body.Dress(look, GearVisual.Items(appearance));
                shownGear = appearance;
            }
            shown = key;
            cam.enabled = true;
            return rt;
        }

        void Update()
        {
            if (cam.enabled && Time.unscaledTime - lastAsked > 0.4f) cam.enabled = false;
            if (!cam.enabled) return;
            // A slow swing either side of three-quarters front.
            turn.localRotation = Quaternion.Euler(0, Mathf.Sin(Time.unscaledTime * 0.45f) * 38f + 14f, 0);
            if (body != null && body.Anim != null)
            {
                body.Anim.SetFloat("Speed", 0f);
                body.Anim.SetBool("Grounded", true);
            }
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            if (rt != null) rt.Release();
        }
    }
}
