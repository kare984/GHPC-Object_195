using System;
using System.IO;
using UnityEngine;

namespace Kare.Object195
{
    // Read exported Blender samples into per-unit meshes. Never deform the
    // cached rest shape used by other instances of the same vehicle.
    internal sealed class ModelFlex
    {
        readonly MeshFilter filter;
        readonly Mesh rest, live;
        readonly float[] keys;
        readonly Vector3[][] delta;
        readonly Vector3[] original, current;
        readonly int n;
        float last=float.NaN;
        internal ModelFlex(MeshFilter target, string part)
        {
            filter=target;
            rest=filter.sharedMesh;
            original=rest.vertices;
            current=new Vector3[original.Length];
            using(var reader=new BinaryReader(File.OpenRead(Path.Combine(Settings.Folder,"Motion",part+".poses"))))
            {
                n=reader.ReadInt32();
                int frames=reader.ReadInt32();
                if(n<1 || (n!=current.Length && n*2!=current.Length) || frames<2 || frames>181) throw new InvalidDataException(part);
                keys=new float[frames];
                delta=new Vector3[frames][];
                for(int k=0;k<frames;k++)
                {
                    keys[k]=reader.ReadSingle();
                    var shape=delta[k]=new Vector3[n];
                    for(int i=0;i<n;i++)shape[i]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                }
            }
            live=UnityEngine.Object.Instantiate(rest);
            live.MarkDynamic();
            filter.sharedMesh=live;
        }
        internal void Step(float angle)
        {
            if(Mathf.Abs(last-angle)<.04f)return;
            last=angle;
            int hi=1;
            while(hi<keys.Length-1 && keys[hi]<angle) ++hi;
            float weight=Mathf.InverseLerp(keys[hi-1],keys[hi],angle);
            Vector3[] a=delta[hi-1], b=delta[hi];
            for(int i=0;i<n;i++)
            {
                current[i]=original[i]+Vector3.LerpUnclamped(a[i],b[i],weight);
                if(current.Length>n)current[i+n]=current[i];
            }
            live.vertices=current;
            live.RecalculateNormals();
            live.RecalculateBounds();
        }
        internal void Release()
        {
            if(filter && filter.sharedMesh==live)filter.sharedMesh=rest;
            if(live)UnityEngine.Object.Destroy(live);
        }
    }
}
