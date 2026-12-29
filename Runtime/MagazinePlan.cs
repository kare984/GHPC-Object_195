using System;
using System.Collections.Generic;
using System.Linq;
using GHPC.Weaponry;
using GHPC.Weapons;
namespace Kare.Object195
{
    internal sealed class MagazinePlan
    {
        internal const int Capacity=38, ReadyCapacity=24;
        internal static readonly int[] Sizes={24,3,3,2,6};
        internal static readonly string[] Racks={"CAROUSEL AMMO RACK","WET RACK","HULL REAR SPARES","HULL FRONT SPARES","SPARE AMMO RACK"};
        internal readonly string[] Types;
        internal readonly int[] Counts;
        internal readonly int[][] Layout;

        internal int Total => Counts.Sum();
        internal MagazinePlan(AmmoClipCodexScriptable[] clips,int[] original)
        {
            Types=clips.Select(c=>c.ClipType.Name).ToArray();
            if(Types.Length==0 || Types.Length!=original.Length || original.Sum()<=0)
                throw new InvalidOperationException("Missing game loadout");
            Counts=new int[Types.Length];
            int scale=original.Sum();
            for(int i=0;i<Capacity;i++)
            {
                int pick=Enumerable.Range(0,Types.Length).OrderByDescending(t=>original[t]*Capacity-Counts[t]*scale).First();
                Counts[pick]++;
            }
            int cap=Math.Min(ReadyCapacity,Total);
            var ready=Counts.Select(n=>n>0?1:0).ToArray();
            while(ready.Sum()<cap){
                int pick=Enumerable.Range(0,Types.Length).Where(i=>ready[i]<Counts[i])
                    .OrderByDescending(i=>Counts[i]*cap-ready[i]*Total).First();
                ready[pick]++;
            }
            var reserve=Counts.Select((n,i)=>n-ready[i]).ToArray();
            Layout=new int[Sizes.Length][];
            Layout[0]=Weave(ready).ToArray();
            var remaining=new Queue<int>(Weave(reserve));
            for(int r=1;r<Sizes.Length;r++)
                Layout[r]=Enumerable.Range(0,Math.Min(Sizes[r],remaining.Count)).Select(i=>remaining.Dequeue()).ToArray();
            if(remaining.Count!=0)throw new InvalidOperationException("Object-195 reserve overflow");
        }
        static IEnumerable<int> Weave(int[] counts)
        {
            while(counts.Any(n=>n>0))for(int i=0;i<counts.Length;i++)if(counts[i]>0){counts[i]--;yield return i;}
        }
    }
}
