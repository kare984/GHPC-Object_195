using System;
using System.Collections.Generic;
using System.IO;
using GHPC;
using GHPC.Weapons;
using HarmonyLib;
using UnityEngine;

namespace Kare.Object195
{
    internal sealed partial class GameHitBinding
    {
        // Object195_0.2.7_轮盘动作检查: the initial index and the terminal
        // reposition in the Blender clip are supplied by GHPC's live carousel.
        // The intervening stroke follows the feed clock, including pauses.
        static readonly AccessTools.FieldRef<AmmoFeed,float> FeedTime =
            AccessTools.FieldRefAccess<AmmoFeed,float>("_clipFeedTime");
        static readonly Vector3 Forward = Quaternion.AngleAxis(-6f,Vector3.right)*Vector3.forward;
        static readonly Vector3 Up = Quaternion.AngleAxis(-6f,Vector3.right)*Vector3.up;
        static float Ease(float frame,float start,float finish) =>
            Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(start,finish,frame));
        float stroke;
        internal float LoadingPitch(float native)
        {
            stroke=0;
            if(!bound || failed || !magazine || !drive || magazine.CarouselLost ||
                AarController.InAar || !owner || owner.Neutralized)return native;
            var feed=magazine.Gun.Feed;
            int slot=drive.CurrentSlotIndex;
            if(!feed || !feed.Reloading || feed.Damaged || drive.IsRotatingNow ||
                slot<0 || slot>=MagazinePlan.ReadyCapacity || !seats[slot].round.target ||
                !seats[slot].charge.target)return native;
            // LiveDuration of the wait changes with distance to the next round.
            // Anchor the motion to the fixed sequence after that wait.
            float remaining=feed.TotalReloadTime-FeedTime(feed);
            stroke=Mathf.Clamp(300f-44f*remaining,0f,300f);
            return Mathf.Lerp(native,6f,Ease(stroke,26,56)-Ease(stroke,274,300));
        }

        sealed class MovingPart
        {
            readonly Transform art,hit;
            readonly Vector3 position,scale;
            readonly Quaternion rotation;
            readonly MeshRenderer renderer;
            readonly Channel ammunition;
            readonly Vector3 centre;
            internal MovingPart(MeshFilter display,Collider collider)
            {
                art=display.transform;hit=collider.transform;
                position=art.localPosition;
                scale=art.localScale;
                rotation=art.localRotation;
                if(art.parent==null || !hit.parent)
                    throw new InvalidDataException(display.name+" transfer parents");
            }
            internal MovingPart(MeshRenderer display,Channel channel,Vector3 centre)
                :this(display.GetComponent<MeshFilter>(),channel.hit)
            {
                renderer=display;
                ammunition=channel;
                this.centre=centre;
            }
            internal void Rest()
            {
                art.localPosition=hit.localPosition=position;
                art.localRotation=hit.localRotation=rotation;
                art.localScale=hit.localScale=scale;
                if(ammunition!=null)
                {
                    ammunition.hit.enabled=ammunition.target!=null;
                    if(!AarController.InAar)renderer.forceRenderingOff=ammunition.target==null;
                }
            }
            void Locate(Transform frame,Vector3 point,Quaternion pose,Vector3 size,Vector3 offset)
            {
                var local=Quaternion.Inverse(art.parent.rotation)*frame.rotation*pose;
                var p=art.parent.InverseTransformPoint(frame.TransformPoint(point))-local*offset;
                art.localRotation=hit.localRotation=local;
                art.localPosition=hit.localPosition=p;
                art.localScale=hit.localScale=size;
            }
            internal void Carrier(Transform frame,Vector3 pivot,Vector3 dest,Quaternion pose)
            {
                Locate(frame,dest+pose*(position-pivot),pose*rotation,scale,Vector3.zero);
            }
            internal void Round(Transform frame,Vector3 dest,Quaternion pose,bool bag,float push,float slide)
            {
                // Clip the visible part at the same breech plane as the Blender
                // inspection copy. Never leave a full-size hit behind the tray.
                float len=bag?.5935f:.6402f;
                float shift=.016f+.804f*push;
                float visible=Mathf.Clamp(.801f-shift-slide,0,len);
                bool present=visible>.002f&&ammunition.target!=null;
                renderer.forceRenderingOff=!present;
                ammunition.hit.enabled=present;
                if(!present)return;
                var size=scale;
                size.y*=visible/len;
                var p=dest+pose*new Vector3(0,shift+.5f*visible,bag?-.092f:.092f);
                Locate(frame,p,pose,size,Vector3.Scale(size,centre));
            }
        }

        static readonly string[] TransportParts={
            "autoloader_tray_xray","autoloader_cradle_xray","autoloader_plates_xray",
            "autoloader_bays_xray","autoloader_outer_xray","ammo_rack_turret_xray"
        };
        readonly MovingPart[] carrier=new MovingPart[6];
        readonly MovingPart[] bodies=new MovingPart[MagazinePlan.ReadyCapacity];
        readonly MovingPart[] charges=new MovingPart[MagazinePlan.ReadyCapacity];
        Transform turretFrame;
        Vector3 pickup,present;
        int slotOnLift=-1;
        void SetUpLift()
        {
            turretFrame=view.Frame("bone_turret");
            pickup=view.Rig["bone_autoloader_tray"].pivot;
            present=view.Rig["bone_gun"].pivot-1.651f*Forward+.092f*Up;
            for(int i=0;i<carrier.Length;i++)
                if(carrier[i]==null)throw new InvalidDataException("Missing transfer geometry "+TransportParts[i]);
            for(int i=0;i<bodies.Length;i++){
                var s=seats[i];
                bodies[i]=new MovingPart(s.body,s.round,s.roundCenter);
                charges[i]=new MovingPart(s.bag,s.charge,s.chargeCenter);
            }
        }
        void Stow()
        {
            if(slotOnLift<0)return;
            foreach(var p in carrier)p.Rest();
            bodies[slotOnLift].Rest();
            charges[slotOnLift].Rest();
            slotOnLift=-1;
        }
        static float Span(float t,float lo,float hi,float a,float b) =>
            Mathf.Lerp(a,b,Mathf.InverseLerp(lo,hi,t));
        void StepLift()
        {
            int slot=drive?drive.CurrentSlotIndex:-1;
            if(slot!=slotOnLift || stroke<=56 || reviewing || !magazine || magazine.CarouselLost)
                Stow();
            if(stroke<=56 || reviewing || !magazine || magazine.CarouselLost || slot<0 ||
                slot>=bodies.Length || drive.IsRotatingNow || !magazine.Gun.Feed.Reloading ||
                !seats[slot].round.target || !seats[slot].charge.target){Stow();return;}
            float t=Ease(stroke,56,115)-Ease(stroke,224,279);
            float z=t<.7f?Span(t,.45f,.7f,pickup.z,-.913f):
                t<.9f?Span(t,.7f,.9f,-.913f,-1.103f):Span(t,.9f,1,-1.103f,present.z);
            float y=t<.47f?Span(t,0,.47f,pickup.y,1.452f):
                t<.74f?Span(t,.47f,.74f,1.452f,1.750f):
                t<.92f?Span(t,.74f,.92f,1.750f,2.050f):Span(t,.92f,1,2.050f,present.y);
            float tilt=t<.7f?Span(t,.44f,.7f,0,39):
                t<.93f?Span(t,.7f,.93f,39,79):Span(t,.93f,1,79,84);
            float drop=.184f*(Ease(stroke,161,183)-Ease(stroke,217,235));
            float slide=.020f*(Ease(stroke,119,124)-Ease(stroke,216,223));
            var dest=new Vector3(Mathf.Lerp(pickup.x,present.x,t),y,z)-Up*drop+Forward*slide;
            var rotation=Quaternion.AngleAxis(tilt,Vector3.right);
            if(slotOnLift!=slot){
                // The mesh for the other 23 repeating cups has one opening.
                // Reindex that opening only after native rotation has stopped.
                for(int i=3;i<6;i++)carrier[i].Carrier(turretFrame,pickup,pickup,Quaternion.identity);
                slotOnLift=slot;
            }
            for(int i=0;i<3;i++)carrier[i].Carrier(turretFrame,pickup,dest,rotation);
            bodies[slot].Round(turretFrame,dest,rotation,false,Ease(stroke,126,156),slide);
            charges[slot].Round(turretFrame,dest,rotation,true,Ease(stroke,188,214),slide);
        }
    }
}
