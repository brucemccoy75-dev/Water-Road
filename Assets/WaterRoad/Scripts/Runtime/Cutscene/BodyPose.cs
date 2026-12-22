using UnityEngine;

namespace WaterRoad.Cutscenes
{
    /// <summary>
    /// How a body is held, in the storyboard's own terms (Tools/storyboard/previs.py POSES): the angles of the back
    /// and head, and which way each limb points as (to its left, forward, up). Blending two poses blends these.
    /// </summary>
    public struct BodyPose
    {
        public float lean, look, twist, turnHead;   // degrees: forward, down, to the left, to the left
        public float lie;                           // 1 = flat on their back
        public Vector3 upperarmL, lowerarmL, upperarmR, lowerarmR, thighL, calfL, thighR, calfR;

        static Vector3 V(float l, float f, float u) => new Vector3(l, f, u);

        public static readonly BodyPose Stand = new BodyPose
        {
            upperarmL = V(.28f, .02f, -1), lowerarmL = V(.16f, .22f, -1), upperarmR = V(-.28f, .02f, -1), lowerarmR = V(-.16f, .22f, -1),
            thighL = V(.08f, 0, -1), calfL = V(.04f, -.02f, -1), thighR = V(-.08f, 0, -1), calfR = V(-.04f, -.02f, -1),
        };
        public static readonly BodyPose Run = new BodyPose
        {
            lean = 16, upperarmL = V(.25f, .75f, -.75f), lowerarmL = V(-.1f, .8f, .55f), upperarmR = V(-.3f, -.8f, -.55f), lowerarmR = V(-.15f, .3f, -.95f),
            thighL = V(.05f, -.45f, -.9f), calfL = V(.02f, -.95f, -.35f), thighR = V(-.05f, .85f, -.6f), calfR = V(-.02f, 0, -1),
        };
        public static readonly BodyPose Crouch = new BodyPose
        {
            lean = 24, look = -20, upperarmL = V(.35f, .55f, -.8f), lowerarmL = V(-.3f, .85f, -.1f), upperarmR = V(-.35f, .5f, -.8f), lowerarmR = V(.2f, .9f, -.35f),
            thighL = V(.3f, .95f, -.12f), calfL = V(.05f, -.35f, -.95f), thighR = V(-.22f, .35f, -.92f), calfR = V(-.05f, -.98f, -.12f),
        };
        public static readonly BodyPose Kneel = new BodyPose
        {
            lean = 14, look = 8, upperarmL = V(.25f, .45f, -.85f), lowerarmL = V(-.2f, .9f, .05f), upperarmR = V(-.25f, .45f, -.85f), lowerarmR = V(.2f, .9f, .05f),
            thighL = V(.12f, .2f, -1), calfL = V(.05f, -1, -.08f), thighR = V(-.12f, .2f, -1), calfR = V(-.05f, -1, -.08f),
        };
        public static readonly BodyPose Fours = new BodyPose
        {
            lean = 68, look = -35, upperarmL = V(.2f, .15f, -1), lowerarmL = V(.05f, .1f, -1), upperarmR = V(-.2f, .25f, -1), lowerarmR = V(-.02f, .2f, -1),
            thighL = V(.15f, .15f, -1), calfL = V(.05f, -1, -.05f), thighR = V(-.15f, .3f, -1), calfR = V(-.05f, -1, -.05f),
        };
        public static readonly BodyPose Dead = new BodyPose
        {
            lie = 1, upperarmL = V(1, .1f, .35f), lowerarmL = V(.6f, .1f, .8f), upperarmR = V(-.8f, .05f, -.6f), lowerarmR = V(-.9f, .1f, -.3f),
            thighL = V(.35f, .1f, -.9f), calfL = V(-.3f, -.1f, -.95f), thighR = V(-.1f, 0, -1), calfR = V(-.15f, 0, -1),
        };

        public static BodyPose Lerp(in BodyPose a, in BodyPose b, float t)
        {
            t = Mathf.Clamp01(t);
            Vector3 D(Vector3 x, Vector3 y) => Vector3.Slerp(x.normalized, y.normalized, t);
            return new BodyPose
            {
                lean = Mathf.Lerp(a.lean, b.lean, t), look = Mathf.Lerp(a.look, b.look, t), twist = Mathf.Lerp(a.twist, b.twist, t),
                turnHead = Mathf.Lerp(a.turnHead, b.turnHead, t), lie = Mathf.Lerp(a.lie, b.lie, t),
                upperarmL = D(a.upperarmL, b.upperarmL), lowerarmL = D(a.lowerarmL, b.lowerarmL),
                upperarmR = D(a.upperarmR, b.upperarmR), lowerarmR = D(a.lowerarmR, b.lowerarmR),
                thighL = D(a.thighL, b.thighL), calfL = D(a.calfL, b.calfL), thighR = D(a.thighR, b.thighR), calfR = D(a.calfR, b.calfR),
            };
        }
    }
}
