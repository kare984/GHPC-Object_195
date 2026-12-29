using System;
using System.IO;
using System.Runtime.InteropServices;
using FMODUnity;
using GHPC.Audio;
using GHPC.Camera;
using GHPC.State;
using GHPC.Vehicle;
using GHPC.World;
using MelonLoader;
using UnityEngine;

namespace Kare.Object195
{
    // Play one close 152 mm report. GHPC still handles distant shots and impacts.
    // Get the real studio bus: going straight to FMOD Core's root bypasses the
    // game's mute and master fader. No unmanaged output device is created here.
    internal sealed class GunReport
    {
        readonly Vehicle owner;
        FMOD.Sound sound;
        FMOD.Channel voice;
        Vector3 origin;
        float due, gain, lastVolume=-1, lastRate=-1;
        bool failed, queued, paused;
        int played;

        internal GunReport(Vehicle unit)
        {
            owner=unit;
            if(Settings.Volume>0 && RuntimeManager.IsInitialized)Load();
        }

        static void Check(FMOD.RESULT result)
        {
            if(result!=FMOD.RESULT.OK)throw new InvalidOperationException(result.ToString());
        }

        void Disable(Exception problem)
        {
            failed=true;
            Release();
            MelonLogger.Warning("[Object-195] retaining native gun sound only: "+problem.Message);
        }

        void Load()
        {
            try
            {
                byte[] samples;
                using(var stream=typeof(GunReport).Assembly.GetManifestResourceStream("main195.bin"))
                {
                    if(stream==null || stream.Length!=288000)throw new InvalidDataException("2A83 PCM");
                    using(var reader=new BinaryReader(stream))samples=reader.ReadBytes((int)stream.Length);
                }
                var format=new FMOD.CREATESOUNDEXINFO{
                    cbsize=Marshal.SizeOf(typeof(FMOD.CREATESOUNDEXINFO)),
                    length=(uint)samples.Length,numchannels=1,defaultfrequency=48000,format=FMOD.SOUND_FORMAT.PCM16
                };
                const FMOD.MODE mode=FMOD.MODE.LOOP_OFF|FMOD.MODE.OPENMEMORY|FMOD.MODE.OPENRAW|
                    FMOD.MODE.CREATESAMPLE|FMOD.MODE._3D|FMOD.MODE._3D_INVERSETAPEREDROLLOFF;
                Check(RuntimeManager.CoreSystem.createSound(samples,mode,ref format,out sound));
                Check(sound.set3DMinMaxDistance(13f,550f));
            }
            catch(Exception e){Disable(e);}
        }

        internal bool Covers(Transform muzzle)
        {
            if(failed || !muzzle || !sound.hasHandle() || !RuntimeManager.IsInitialized ||
                Settings.Volume<=0 || !CameraManager.Instance || !CameraManager.MainCam)return false;
            return (muzzle.position-CameraManager.MainCam.transform.position).sqrMagnitude<=240f*240f;
        }
        internal void Fire(Transform muzzle,bool guided)
        {
            if(failed||!muzzle||Settings.Volume<=0 || !RuntimeManager.IsInitialized)return;
            if(!sound.hasHandle())Load();
            if(!sound.hasHandle())return;
            var camera=CameraManager.Instance?CameraManager.MainCam:null;
            if(!camera)return;
            origin=muzzle.position;
            float distance=Vector3.Distance(camera.transform.position,origin);
            if(distance>240f)return;
            gain=guided?.46f:1f;
            due=Time.time+WorldEnvironmentManager.GetSoundDelay(distance);
            queued=true;
            if(due-Time.time<=Time.deltaTime)Play();
        }

        void Play()
        {
            queued=false;
            try
            {
                Check(RuntimeManager.GetBus("bus:/").getChannelGroup(out var master));
                if(voice.hasHandle())voice.stop();
                Check(RuntimeManager.CoreSystem.playSound(sound,master,true,out voice));
                var pos=origin.ToFMODVector();
                var vel=Vector3.zero.ToFMODVector();
                Check(voice.set3DAttributes(ref pos,ref vel));
                Check(voice.setPriority(32));
                lastVolume=lastRate=-1;
                paused=true;
                Mix();
                played++;
            }
            catch(Exception e){Disable(e);}
        }

        bool filtered;
        void Mix()
        {
            bool hold=TimeController.Paused||Time.timeScale<=0;
            float rate=Mathf.Clamp(Time.timeScale,.125f,1f);
            bool inside=VehicleParameterTracker.IsVehicleInterior(owner);
            // Standalone report. Leave cabin colour to the filter instead of a second -5 dB cut.
            float volume=Settings.Volume*gain*1.1f;
            if(!Mathf.Approximately(volume,lastVolume))
            {
                voice.setVolume(volume);
                lastVolume=volume;
                filtered=!inside;
            }
            if(inside!=filtered)
            {
                voice.setLowPassGain(inside?.58f:1f);
                filtered=inside;
            }
            if(rate!=lastRate){voice.setPitch(rate);lastRate=rate;}
            if(hold!=paused){voice.setPaused(hold);paused=hold;}
        }
        internal void Step()
        {
            if(!queued&&!voice.hasHandle())return;
            if(!RuntimeManager.IsInitialized){queued=false;voice.clearHandle();return;}
            if(queued&&Time.time>=due)Play();
            if(!voice.hasHandle())return;
            if(voice.isPlaying(out var running)!=FMOD.RESULT.OK||!running)voice.clearHandle();
            else Mix();
        }
        internal void Stop()
        {
            queued=false;
            if(voice.hasHandle()&&RuntimeManager.IsInitialized)voice.stop();
            voice.clearHandle();
        }
        internal void Release()
        {
            Stop();
            if(sound.hasHandle()&&RuntimeManager.IsInitialized)sound.release();
            sound.clearHandle();
        }
    }
}
