using UnityEngine;
using WaterRoad.Data;

namespace WaterRoad.World
{
    /// <summary>
    /// Ruth comes after you when you walk off from the Waking Stone with your kit still in your bag (Bruce 12-23: she
    /// runs up to you, she doesn't call from the river). Only on this client: her body runs over, she says it
    /// (the server's dialog, GameServer.Tutorial.cs RuthCaughtUp), and she runs home. Her walk comes from her speed.
    /// </summary>
    public sealed class RuthRuns : MonoBehaviour
    {
        const float Speed = 7.2f, HomeSpeed = 3.4f, StopAt = 1.9f, Stays = 9f, GivesUp = 14f;

        static RuthRuns current;

        Transform ruth;
        Vector3 homePos;
        Quaternion homeRot;
        float started, saidAt = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            PlayerMotor.Leashed -= OnLeashed;
            PlayerMotor.Leashed += OnLeashed;
        }

        static void OnLeashed()
        {
            if (current != null || PlayerCharacter.Local == null || !PlayerView.Current.leashRuth) return;
            Talker t = Talker.Find("greeter_1");
            if (t == null) return;
            current = new GameObject("Ruth Runs").AddComponent<RuthRuns>();
            current.ruth = t.transform;
            current.homePos = t.transform.position;
            current.homeRot = t.transform.rotation;
            current.started = Time.time;
            Debug.Log("[WaterRoad] Ruth runs after you");
        }

        private void Update()
        {
            if (ruth == null) { Destroy(gameObject); return; }
            PlayerCharacter me = PlayerCharacter.Local;
            bool going = saidAt < 0f && me != null && Time.time - started < GivesUp;
            if (going)
            {
                if (!Step(me.transform.position, Speed, StopAt)) return;
                saidAt = Time.time;
                PlayerActions.Local?.CmdItem("ruth", "gear", null);
                return;
            }
            // Beside you while she says it, or until you have dressed or walked off.
            if (saidAt >= 0f && Time.time - saidAt < Stays && me != null && (me.transform.position - ruth.position).sqrMagnitude < 25f)
            {
                Face(me.transform.position - ruth.position);
                return;
            }
            if (!Step(homePos, HomeSpeed, 0.15f)) return;
            Destroy(gameObject);
        }

        /// <summary>A stride toward p over the ground; true once she is there.</summary>
        bool Step(Vector3 p, float speed, float stop)
        {
            Vector3 to = p - ruth.position; to.y = 0f;
            float left = to.magnitude - stop;
            if (left <= 0f) return true;
            Vector3 at = ruth.position + to.normalized * Mathf.Min(left, speed * Time.deltaTime);
            float g = Water.GroundY(at);
            if (!float.IsNegativeInfinity(g)) at.y = g;
            ruth.position = at;
            Face(to);
            return false;
        }

        void Face(Vector3 d)
        {
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f) ruth.rotation = Quaternion.RotateTowards(ruth.rotation, Quaternion.LookRotation(d), 540f * Time.deltaTime);
        }

        private void OnDestroy()
        {
            if (ruth != null) ruth.SetPositionAndRotation(homePos, homeRot);
            if (current == this) current = null;
        }
    }
}
