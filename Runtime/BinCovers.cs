using System;
using UnityEngine;
using GHPC;

namespace Kare.Object195
{
    // Each rack can burn once. Reuse asset meshes. Hinge pose is shared
    // with the armor follower so a thrown-open door stops covering the bin.
    internal sealed class BinCovers
    {
        readonly ExteriorRig art;
        readonly MainMagazine magazine;
        readonly DualBelt belts;
        float rearTime=-1, feedTime=-1;
        internal bool RearLost => rearTime>=0;
        internal bool FeedLost => feedTime>=0;
        const float Duration=.54f;
        static readonly string[] rear={"spent_bustle","spent_rear_l","spent_rear_r"};
        static readonly string[] feed={"spent_feed","spent_hatch"};

        internal BinCovers(ExteriorRig rig, MainMagazine main, DualBelt secondary)
        {
            art=rig;
            magazine=main;
            belts=secondary;
            Display(rear,false);
            Display(feed,false);
        }
        void Display(string[] set,bool visible)
        {
            foreach(string name in set)art.Mesh(name).gameObject.SetActive(visible);
        }
        // A short overshoot and a damped rebound. Use elapsed game time so
        // a frame hitch never leaves a panel stuck, even at low frame rates.
        static float Open(float elapsed,float duration)
        {
            float t=Mathf.Clamp01(elapsed/duration);
            if(t>=1f)return 1;
            float release=1f-Mathf.Pow(1f-t,9);
            return release+.23f*Mathf.Sin(4f*Mathf.PI*t)*Mathf.Pow(1f-t,2);
        }

        internal void Step(GameHitBinding hits)
        {
            if(rearTime==0&&feedTime==0)return;
            if(rearTime<0&&magazine&&magazine.BustleLost>0){
                rearTime=Mathf.Max(Time.time,.0001f);
                art.Mesh("rear195_pack").gameObject.SetActive(false);
                art.Mesh("rear195_seal").gameObject.SetActive(false);
                Display(rear,true);
                BinVent.Begin(art,false);
            }
            if(feedTime<0&&belts&&belts.CookedOff){
                feedTime=Mathf.Max(Time.time,.0001f);
                art.Mesh("belt195_liner").gameObject.SetActive(false);
                hits.LoseBeltLiner();
                Display(feed,true);
                BinVent.Begin(art,true);
            }
            if(rearTime>0){
                float t=Time.time-rearTime;
                art["rear195_l"].Pitch(109*Open(t,Duration));
                art["rear195_r"].Pitch(92*Open(t,Duration*.76f));
                if(t>=Duration)rearTime=0;
            }
            if(feedTime>0){
                float t=Time.time-feedTime;
                art["belt195"].Pose(Quaternion.AngleAxis(83*Open(t,Duration),Vector3.forward));
                if(t>=Duration)feedTime=0;
            }
        }
    }
}
