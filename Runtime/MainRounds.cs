using System;
using GHPC.Weapons;
using UnityEngine;

namespace Kare.Object195
{
    internal static partial class RoundCatalog
    {
        // Fictional GHPC loadout. Only the stock VFX/SFX lookups and the
        // game's invisible, paired FlammableItem carriers need a donor.
        // CarouselBinding owns the visible, hit-tested 152 mm stowage.
        static AmmoType MainRound(string id,AmmoType effects)
        {
            var a=new AmmoType {
                Caliber=152, UseTracer=true, UseErrorCorrection=true,
                ArmorOptimizations=Array.Empty<AmmoType.ArmorOptimization>(),
                ImpactAudio=effects.ImpactAudio, DetonateEffect=effects.DetonateEffect,
                TerrainImpactEffect=effects.TerrainImpactEffect,
                ImpactEffectDescriptor=effects.ImpactEffectDescriptor,
                ImpactDecalDescriptor=effects.ImpactDecalDescriptor,
                CachedIndex=effects.CachedIndex, VisualModel=effects.VisualModel,
                VisualType=LiveRoundMarshaller.LiveRoundVisualType.Custom
            };
            // GHPC distinguishes the gun bore, full-calibre rounds, and
            // the much narrower dart after its sabot has separated.
            float size=id=="3BM-195"?.022f:.076f;
            radius.SetValue(a,size);
            a.SectionalArea=Mathf.PI*size*size;
            switch(id){
                case "3BM-195":
                    a.Name=id+" APFSDS";
                    a.ShortName=AmmoType.AmmoShortName.Sabot;
                    a.Category=AmmoType.AmmoCategory.Penetrator;
                    a.Mass=8.6f; a.MuzzleVelocity=1980; a.Coeff=.17f;
                    a.ShatterOnRicochet=true; a.Normalize=true;
                    a.CertainRicochetAngle=10;
                    break;
                case "3BK195":
                    a.Name=id+" HEAT";
                    a.ShortName=AmmoType.AmmoShortName.Heat;
                    a.Category=AmmoType.AmmoCategory.ShapedCharge;
                    a.Mass=30; a.MuzzleVelocity=1200; a.Coeff=.305f;
                    a.AlwaysProduceBlast=true; a.TntEquivalentKg=5.4f;
                    a.CertainRicochetAngle=5; a.MicroFragScaling=.8f;
                    a.SpallMultiplier=1.25f;
                    break;
                case "3OF-195":
                    a.Name=id+" HE";
                    a.ShortName=AmmoType.AmmoShortName.He;
                    a.Category=AmmoType.AmmoCategory.Explosive;
                    a.Mass=42; a.MuzzleVelocity=1000; a.Coeff=.32f;
                    // Fixed for all user presets. GHPC's 2S3 battery in
                    // this build actually selects artillery_152mm_HE (20/200).
                    a.TntEquivalentKg=20f*2f/3f;
                    a.DetonateSpallCount=133;
                    a.MicroFragScaling=1f; a.ImpactFuseTime=0;
                    a.RhaPenetration=80f;
                    a.MinSpallRha=20; a.MaxSpallRha=50;
                    a.SpallMultiplier=2;
                    break;
                case "9M-195":
                case Settings.TvRound:
                    a.Name=id==Settings.TvRound?id:id+" ATGM";
                    a.ShortName=AmmoType.AmmoShortName.Missile;
                    a.Category=AmmoType.AmmoCategory.ShapedCharge;
                    a.Mass=22; a.MuzzleVelocity=500; a.Coeff=.3f;
                    a.Guidance=AmmoType.GuidanceType.SACLOS;
                    a.Flight=AmmoType.FlightPattern.Direct;
                    a.Tandem=true; a.NoLeadCompensation=true;
                    a.TntEquivalentKg=6.4f; a.DetonateSpallCount=60;
                    a.CertainRicochetAngle=5; a.SpallMultiplier=2;
                    // Use GHPC's standard missile controller for this mount.
                    a.TurnSpeed=effects.TurnSpeed;
                    a.GuidanceLeadDistance=effects.GuidanceLeadDistance;
                    a.GuidanceLockoutTime=effects.GuidanceLockoutTime;
                    a.GuidanceNoLockoutRange=effects.GuidanceNoLockoutRange;
                    a.ArmingDistance=effects.ArmingDistance;
                    a.NoMuzzleEffects=effects.NoMuzzleEffects;
                    break;
                default:throw new ArgumentOutOfRangeException(nameof(id),id,null);
            }
            a.ShotVisual=FlightModel(id,effects.ShotVisual);
            return a;
        }
    }
}
