using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>A toy in one of the two nurseries, a floor apart. It stands where this character last put it, in both: what
    /// you move in one has been moved in the other (PlayerView.estate "toy:name:spot").</summary>
    public sealed class HouseToy : MonoBehaviour, IInteractable
    {
        public string toy;            // ball, horse, doll
        public bool upstairs;         // the top floor's copy
        public Vector3[] spots;       // where it can stand
        int at = -1;

        public string InteractId => "house:toy_" + toy + (upstairs ? "_up" : "");
        public string Prompt => "E  Move the " + (toy == "horse" ? "rocking horse" : toy == "doll" ? "doll's chair" : "ball");
        public Vector3 Position => transform.position;
        public float Range => 2.6f;
        public bool Available => true;

        private void OnEnable() => Interactables.Add(this);
        private void OnDisable() => Interactables.Remove(this);

        private void Update()
        {
            if (NetworkBootstrap.IsHeadless || spots == null || spots.Length == 0) return;
            int want = 0;
            for (int i = 1; i < spots.Length; i++) if (EstateState.Has($"toy:{toy}:{i}")) want = i;
            if (want == at) return;
            bool first = at < 0;
            at = want;
            transform.position = spots[want];
            transform.rotation = Quaternion.Euler(0f, want * 77f + 25f, 0f);
            if (!first) rock = 1f;
        }

        // It is still moving a little when you let go.
        float rock;
        private void LateUpdate()
        {
            if (rock <= 0f) return;
            rock = Mathf.Max(0f, rock - Time.deltaTime * 0.5f);
            Vector3 e = transform.eulerAngles;
            transform.rotation = Quaternion.Euler(Mathf.Sin(rock * 26f) * rock * (toy == "horse" ? 9f : 3f), e.y, 0f);
        }
    }
}
