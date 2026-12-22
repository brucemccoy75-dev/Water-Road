using UnityEngine;

namespace WaterRoad
{
    /// <summary>
    /// Notices when the player is stuck, for the playtest log (GameServer.Playtest.cs): holding a direction
    /// for a couple of seconds while hardly moving. Walking along a wall is not stuck, and neither is pushing
    /// against something in a fight. Nothing shows on screen.
    /// </summary>
    public sealed partial class PlayerMotor
    {
        const float StuckSeconds = 2.5f;   // pushing this long...
        const float StuckShare = 0.2f;     // ...and covering less than this share of the ground it should have

        float pushTime, pushWanted, pushMoved;

        /// <summary>Owner, once a frame after a walking step: how far the keys asked to go and how far we went.</summary>
        void WatchStuck(float wanted, float moved, bool fighting)
        {
            if (wanted <= 0f || fighting) { pushTime = pushWanted = pushMoved = 0f; return; }
            pushTime += Time.deltaTime; pushWanted += wanted; pushMoved += moved;
            if (pushTime < StuckSeconds) return;
            if (pushMoved < pushWanted * StuckShare) actions.CmdStuck(pushTime);
            pushTime = pushWanted = pushMoved = 0f;
        }
    }
}
