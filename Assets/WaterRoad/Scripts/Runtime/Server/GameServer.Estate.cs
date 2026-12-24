using System.Linq;
using UnityEngine;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// The odd corners of the Reborn estate (Bruce 12-23): the yew walk's barred gates, the undertaker who answers one
    /// question and goes, and the tombstone with the cyan static on it. What a character has done is kept in their
    /// flags ("estate:...") and sent to their client as PlayerView.estate.
    /// </summary>
    public sealed partial class GameServer
    {
        const string UndertakerId = "undertaker";

        void FillViewEstate(Session s, PlayerView v)
        {
            foreach (string what in new[] { EstateState.Walk, EstateState.Undertaker, EstateState.Static })
                if (Flag(s, "estate:" + what) != null) v.estate.Add(what);
        }

        bool UseEstate(Session s, IInteractable target)
        {
            if (target is EstateGate g)
            {
                if (Flag(s, "estate:" + EstateState.Walk) != null) return true;
                if (g.id != "yard")
                {
                    Tell(s, "An iron leaf across the end of a walk of black yews. There is a bar on it, and the bar is on the other side.", ChatKind.Story);
                    return true;
                }
                // Lifted from the yard, both gates give; from the walk's own side there is nothing to reach.
                if (EstateLayout.Map(s.Player.transform.position).y > g.transform.position.z - EstateLayout.OriginZ + 0.4f) return true;
                SetFlag(s, "estate:" + EstateState.Walk, "1");
                Tell(s, "You lift the bar. The gate does not swing: it goes down into the ground, without a sound, and at the far end of the yews the other one does the same. You won't need the maze again.", ChatKind.Story);
                Toast(s, "The yew walk is open to you");
                Log($"{s.Name} opens the yew walk");
                SendState(s); Save(s, "yew walk");
                return true;
            }
            if (target is StaticStone)
            {
                if (Flag(s, "estate:" + EstateState.Static) != null)
                {
                    Tell(s, "The static runs up your arm to the elbow and lets go. The house is still there. You look twice.", ChatKind.Story);
                    return true;
                }
                SetFlag(s, "estate:" + EstateState.Static, "1");
                const string seen = "You touched a tombstone and saw the bank before the estate was on it. Nobody built that house. It was put there, all at once, by something that draws in cyan light.";
                AddWrong(s, "estate_static", "The stone that isn't finished", "the Reborn graveyard", seen, quiet: true);   // kept now, told after the scene
                Log($"{s.Name} touches the static stone");
                SendState(s); Save(s, "static stone");
                // The memory in the stone (Cutscene/EstateScene.cs, approved by Bruce 12-23); in words if it can't be shown.
                PlayScene(s, Cutscenes.EstateScene.Id, 30f, played =>
                {
                    Tell(s, played
                    ? "The stone is only a stone. The house looks as if it has stood there for three hundred years."
                    : "The stone is not cold. It is not anything. For as long as your hand is on it there is no house, no hedge, no fence: only wet grass and the river, and then lines of cyan light standing up out of the ground, one after another, and the lines fill in. The fence. The maze. The house, from the ground up. Then the stone is a stone, and all of it has always been here.", ChatKind.Story);
                    Tell(s, "Noted in your Discovery Log: " + seen, ChatKind.Slip);
                });
                return true;
            }
            return false;
        }

        bool EstateTalk(Session s, Talker t)
        {
            if (t.id != UndertakerId) return false;
            if (Flag(s, "estate:" + EstateState.Undertaker) != null) return true;
            Dialog(s, t, "A tall black robe, a scythe, and nothing at all under the hood. He does not look up from the open grave. He has been waiting for you to say something, and he is in no hurry.",
                ("undertaker:why", "Why a graveyard, when no one dies?"), ("bye", "Say nothing."));
            return true;
        }

        bool EstateChoice(Session s, Talker t, string option)
        {
            if (t.id != UndertakerId) return false;
            if (option != "undertaker:why" || Flag(s, "estate:" + EstateState.Undertaker) != null) return true;
            Dialog(s, t, "The hood turns, slowly, until it is facing you.\n\n\"Graves are not just for the dead...\"\n\nHe shoulders the scythe and walks away between the stones.", ("bye", "Watch him go."));
            SetFlag(s, "estate:" + EstateState.Undertaker, "1");
            Log($"{s.Name} asks the undertaker");
            SendState(s); Save(s, "undertaker");
            return true;
        }

        /// <summary>Dev: /estate [gate | maze | out | yard | court | graves | glass | pond | orchard | walk | huts | forget], or map x y.</summary>
        bool EstateCommand(Session s, string cmd, string[] p)
        {
            if (!devMode || cmd != "estate") return false;
            string a = p.Length > 1 ? p[1] : "gate";
            if (a == "forget")
            {
                foreach (string what in new[] { EstateState.Walk, EstateState.Undertaker, EstateState.Static }) SetFlag(s, "estate:" + what, null);
                SendState(s); Tell(s, "The estate has never met you."); return true;
            }
            Vector2 m = a switch
            {
                "maze" => EstateLayout.MazeIn, "sundial" => EstateLayout.Sundial + new Vector2(4f, 0f), "out" => EstateLayout.MazeOut - new Vector2(0f, 6f), "yard" => new Vector2(88f, 106f),
                "court" => new Vector2(132f, 84f), "graves" => new Vector2(70f, 30f), "glass" => new Vector2(105f, 12f), "pond" => new Vector2(65f, 58f),
                "orchard" => new Vector2(166f, 128f), "walk" => new Vector2(132f, 126f), "front" => new Vector2(132f, 163f), "huts" => new Vector2(24f, 42f),
                _ => new Vector2(170f, 214f),
            };
            if (p.Length > 2 && float.TryParse(p[1], out float x) && float.TryParse(p[2], out float y)) m = new Vector2(x, y);
            Vector2 w = EstateLayout.World(m);
            Vector3 at = new Vector3(w.x, 0f, w.y);
            at.y = (Terrain.activeTerrain != null ? Terrain.activeTerrain.SampleHeight(at) : 12f) + 0.3f;
            Teleport(s, at, 180f);
            return true;
        }
    }
}
