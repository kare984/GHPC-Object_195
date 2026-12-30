using System;
using System.Collections.Generic;
using System.Reflection;
using GHPC;
using GHPC.Weaponry;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using NativeShot = GHPC.Weapons.ShotInfo;
using ShotTree = GHPC.DataStructures.Tree<GHPC.Weapons.ShotInfo>;

namespace Kare.Object195
{
    [DefaultExecutionOrder(1000)]
    internal sealed class DrozdReplay : MonoBehaviour
    {
        const BindingFlags InstanceFields=BindingFlags.Instance|BindingFlags.NonPublic;
        static readonly FieldInfo active=typeof(AarController).GetField("_activeShotInfoTree",InstanceFields);
        static readonly FieldInfo filtered=typeof(AarController).GetField("_filteredShotIndices",InstanceFields);
        static readonly FieldInfo records=typeof(AarController).GetField("_shotInfoRecords",InstanceFields);
        AarController controller;
        NativeShot selected;
        DrozdTrace trace;
        GameObject root,diagram;
        DrozdSequence animationFx;
        bool closed,overhaulResolved;
        bool openedRange;
        readonly HashSet<int> rangeShots=new HashSet<int>();
        readonly List<UnityEngine.UI.Toggle> changedFilters=new List<UnityEngine.UI.Toggle>();
        ShotCamera cameraBridge;
        Playback previous;
        enum Playback { Idle, Fly, Strike, Result, Hidden }

        internal static void Install(HarmonyLib.Harmony patcher)
        {
            // ExitAAR restores physics but may leave InAar true until scene unload.
            try
            {
                patcher.Patch(AccessTools.Method(typeof(AarController),"ExitAAR"),
                    postfix:new HarmonyMethod(typeof(DrozdReplay),nameof(Exit)));
            }
            catch(Exception e){MelonLogger.Warning("[Object-195] Drozd AAR exit hook "+e.Message);}
            try
            {
                patcher.Patch(AccessTools.Method(typeof(AarController),"DisplayAarShotImpl"),
                    prefix:new HarmonyMethod(typeof(DrozdReplay),nameof(FirstShot)));
            }
            catch(Exception e){MelonLogger.Warning("[Object-195] Drozd AAR first shot "+e.Message);}
        }

        internal static DrozdReplay Ensure()
        {
            var aar=AarController.Instance;
            if(!aar)return null;
            return aar.TryGetComponent<DrozdReplay>(out var existing)?existing:aar.gameObject.AddComponent<DrozdReplay>();
        }

        void OnEnable()
        {
            controller=GetComponent<AarController>();
            if(controller)controller.AarStarted+=Enter;
        }

        void Enter(){closed=false;}

        internal void MarkDemonstration(int shotId)=>rangeShots.Add(shotId);

        // The range observer is not the shooter or the protected vehicle.
        // Reveal the latest real demonstration using native filters, without
        // crediting a hit to the observer or changing any ordinary mission.
        static void FirstShot(ref int __0)
        {
            // Loading a different shot first briefly restores the wrong vehicles
            // and can restart their physics. Choose before the native pose pass.
            if(!AarController.InAar || !Settings.Effects)return;
            var aar=AarController.Instance;
            if(!aar || !aar.TryGetComponent<DrozdReplay>(out var view) || view.closed)return;
            try
            {
                int index=view.RevealRange();
                if(index>=0)__0=index;
            }
            catch(Exception e){MelonLogger.Warning("[Object-195] Drozd range selection "+e.Message);}
        }

        int RevealRange()
        {
            if(openedRange || rangeShots.Count==0 || AarController.FinalizingAar)return -1;
            openedRange=true;
            if(!(records?.GetValue(controller) is List<ShotInfoRecord> saved) ||
                !(filtered?.GetValue(controller) is List<int> indices))return -1;
            int id=saved.FindLastIndex(r=>!r.IsChildShot && rangeShots.Contains(r.Id));
            if(id<0)return -1;
            var match=saved[id];
            void Reveal(UnityEngine.UI.Toggle option,bool excludes)
            {
                if(!excludes || !option || !option.isOn)return;
                changedFilters.Add(option);
                option.SetIsOnWithoutNotify(false);
            }
            Reveal(controller.PlayerOnlyToggle,!match.IsPlayerInvolved);
            Reveal(controller.SmallCaliberToggle,match.IsSmallCaliber);
            Reveal(controller.MediumCaliberToggle,match.IsMediumCaliber);
            Reveal(controller.LargeCaliberToggle,match.IsLargeCaliber);
            Reveal(controller.FireSupportToggle,match.IsFireSupport);
            if(changedFilters.Count>0)controller.RefreshCurrentAarShots(false);
            return indices.IndexOf(id);
        }

        void RestoreFilters()
        {
            if(changedFilters.Count==0)return;
            foreach(var filter in changedFilters)
                if(filter)filter.SetIsOnWithoutNotify(true);
            changedFilters.Clear();
            if(controller && controller.PlayerOnlyToggle && controller.SmallCaliberToggle &&
               controller.MediumCaliberToggle && controller.LargeCaliberToggle &&
               controller.HitsToggle && controller.FireSupportToggle)
                controller.RefreshCurrentAarShots(false);
        }

        static void Exit()
        {
            var aar=AarController.Instance;
            if(!aar || !aar.TryGetComponent<DrozdReplay>(out var view))return;
            view.closed=true;
            view.Clear();
            view.RestoreFilters();
        }

        void OnDisable()
        {
            if(controller)controller.AarStarted-=Enter;
            Clear();
            RestoreFilters();
        }

        void Clear()
        {
            DrozdSequence.Release(root);
            root=diagram=null;
            animationFx=null;
            selected=null;
            trace=null;
            previous=Playback.Idle;
        }

        static int Layer()
        {
            if(!AarController.ShowXray)return 0;
            var info=ConstantsAndInfoManager.Instance;
            return info?info.AarLayer:15;
        }

        static void SetLayer(Transform parent,int layer)
        {
            parent.gameObject.layer=layer;
            for(int i=0;i<parent.childCount;i++)SetLayer(parent.GetChild(i),layer);
        }

        void LateUpdate()
        {
            if(!AarController.InAar || closed || !Settings.Effects || !controller)
            {
                if(selected!=null)Clear();
                RestoreFilters();
                return;
            }
            try
            {
                // Fallback for controllers which do not enter through the native
                // DisplayAarShotImpl. Normally the first selection is already done.
                int focus=RevealRange();
                if(focus>=0)AarController.DisplayAarShot(focus);
                // Native filters can report zero results without clearing the old tree.
                var empty=filtered?.GetValue(controller) is List<int> indices && indices.Count==0;
                var current=empty?null:(active?.GetValue(controller) as ShotTree)?.root?.Data;
                bool changed=!ReferenceEquals(current,selected);
                if(changed)
                {
                    Clear();
                    selected=current;
                    trace=DrozdTrace.Read(current);
                    if(trace!=null)CreateView();
                }
                if(!root)return;
                if(root.layer!=Layer())SetLayer(root.transform,Layer());
                float clock=0;
                Playback next=Playback.Idle;
                if(cameraBridge!=null)
                {
                    try {next=cameraBridge.Read(selected,out clock);}
                    catch(Exception e)
                    {
                        cameraBridge=null;
                        MelonLogger.Warning("[Object-195] Drozd using native AAR only: "+e.Message);
                    }
                }
                Advance(next,clock,changed);
            }
            catch(Exception e)
            {
                var bad=selected;
                Clear();
                selected=bad; // Skip the bad record, not all subsequent selections.
                MelonLogger.Warning("[Object-195] Drozd replay view "+e.Message);
            }
        }

        void CreateView()
        {
            if(!overhaulResolved)
            {
                overhaulResolved=true;
                try{cameraBridge=ShotCamera.Resolve();}
                catch(Exception e){MelonLogger.Warning("[Object-195] Drozd optional shot camera "+e.Message);}
            }
            root=new GameObject("Drozd-2 AAR "+trace.ShotId);
            root.transform.SetParent(transform,false);
            root.layer=Layer();
            diagram=new GameObject("Drozd-2 intercept paths");
            diagram.transform.SetParent(root.transform,false);
            diagram.layer=root.layer;
            diagram.SetActive(false);
            var fx=new DrozdEffects(diagram.transform);
            var point=trace.Contact;
            var side=Vector3.Cross(trace.Incoming,Vector3.up).normalized;
            if(side.sqrMagnitude<.1f)side=Vector3.right;
            var up=Vector3.Cross(side,trace.Incoming).normalized;
            if(trace.TubeIndex>=0)
            {
                fx.Streak("Drozd-2 launcher path",trace.Origin,trace.Breakup,.047f,new Color(1f,.86f,.24f));
                for(int i=-1;i<=1;i++)
                    fx.Streak("Drozd-2 fragment path",trace.Breakup,point+side*(i*.35f),i==0?.032f:.016f,new Color(1,.63f,.16f));
            }
            for(int i=0;i<10;i++)
            {
                float a=i*2.39996f;
                var d=(side*Mathf.Cos(a)+up*Mathf.Sin(a)+trace.Incoming*.38f).normalized;
                fx.Streak("Drozd-2 breakup",point+d*.08f,point+d*(.5f+(i%4)*.27f),.023f,new Color(1,.46f,.12f));
            }
        }

        void Advance(Playback next,float clock,bool changed)
        {
            if(next!=previous && next!=Playback.Result)
            {
                if(animationFx)DrozdSequence.Release(animationFx.gameObject);
                animationFx=null;
            }
            if(next==Playback.Idle && changed)
                animationFx=DrozdSequence.Play(trace,root.transform);
            if(next==Playback.Strike)
            {
                if(!animationFx)animationFx=DrozdSequence.Play(trace,root.transform,true);
                animationFx.Advance(clock);
            }
            if(next==Playback.Result && previous!=Playback.Result)
            {
                if(!animationFx)animationFx=DrozdSequence.Play(trace,root.transform,true);
                animationFx.StrikeComplete();
            }
            bool show=next==Playback.Idle && (!animationFx || animationFx.Stage==3);
            if(diagram.activeSelf!=show)diagram.SetActive(show);
            previous=next;
        }

        // Read only the camera's existing AAR clock. No hotkeys, controls,
        // gameplay objects, or hard reference to an optional mod.
        sealed class ShotCamera
        {
            const BindingFlags Fields=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
            readonly FieldInfo phase,time,playing,record,archive;
            readonly object idle,fly,strike;

            ShotCamera(FieldInfo phase,FieldInfo time,FieldInfo playing,FieldInfo record,FieldInfo archive)
            {
                this.phase=phase;
                this.time=time;
                this.playing=playing;
                this.record=record;
                this.archive=archive;
                idle=Enum.Parse(phase.FieldType,"None");
                fly=Enum.Parse(phase.FieldType,"Fly");
                strike=Enum.Parse(phase.FieldType,"Strike");
            }

            internal static ShotCamera Resolve()
            {
                foreach(var a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if(a.GetName().Name!="GHPCCombatOverhaul")continue;
                    return Bind(a.GetType("B.BT"),"aIY","ail","aIz","aJl","aJN") ??
                           Bind(a.GetType("B.Bv"),"aIr","aiF","aIT",null,null);
                }
                return null;
            }

            static ShotCamera Bind(Type type,string phaseName,string clockName,string playingName,string recordName,string archiveName)
            {
                var phase=type?.GetField(phaseName,Fields);
                var time=type?.GetField(clockName,Fields);
                var playing=type?.GetField(playingName,Fields);
                var record=recordName==null?null:type?.GetField(recordName,Fields);
                var archive=archiveName==null?null:type?.GetField(archiveName,Fields);
                if(phase==null || !phase.FieldType.IsEnum || time?.FieldType!=typeof(float) ||
                    playing?.FieldType!=typeof(bool) || (recordName!=null && record?.FieldType!=typeof(NativeShot)) ||
                    (archiveName!=null && archive?.FieldType!=typeof(bool)) ||
                    !Enum.IsDefined(phase.FieldType,"Strike") || !Enum.IsDefined(phase.FieldType,"Fly") ||
                    !Enum.IsDefined(phase.FieldType,"None"))return null;
                return new ShotCamera(phase,time,playing,record,archive);
            }

            internal Playback Read(NativeShot shot,out float clock)
            {
                clock=0;
                if(!(bool)playing.GetValue(null))return Playback.Idle;
                var current=phase.GetValue(null);
                if(idle.Equals(current))return Playback.Idle;
                // A separate archive may leave a stale native selection cached.
                // Suppress our overlay until the native camera is back.
                if(archive!=null && (bool)archive.GetValue(null))return Playback.Hidden;
                if(record!=null && !ReferenceEquals(record.GetValue(null),shot))return Playback.Hidden;
                if(fly.Equals(current))return Playback.Fly;
                if(!strike.Equals(current))return Playback.Result;
                clock=(float)time.GetValue(null);
                return Playback.Strike;
            }
        }
    }
}
