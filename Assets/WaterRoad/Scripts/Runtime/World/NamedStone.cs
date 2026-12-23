using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>The open grave's stone: your own name is already on it.</summary>
    public sealed class NamedStone : MonoBehaviour
    {
        public TextMesh text;
        string shown;

        private void Update()
        {
            if (NetworkBootstrap.IsHeadless) { enabled = false; return; }
            PlayerCharacter me = PlayerCharacter.Local;
            string name = me != null ? me.CharacterName.Value : null;
            if (text == null || string.IsNullOrEmpty(name) || name == shown) return;
            shown = name;
            text.text = name.ToUpperInvariant();
            text.characterSize = 0.05f * Mathf.Min(1f, 9f / name.Length);
        }
    }
}
