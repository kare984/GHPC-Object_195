using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
namespace Kare.Object195
{
    internal sealed partial class AssetSet
    {
        Texture2D LoadTexture(string key,bool linear,FinishMaps layer=null)
        {
            if(string.IsNullOrEmpty(key))return null;
            if(textures.TryGetValue(key,out var found))return found;
            var path=Path.Combine(directory,"Paint",key);
            Texture2D t=null;
            try {
                if(key.EndsWith(".bc")) {
                    using(var f=new BinaryReader(File.OpenRead(path))){
                        int w=f.ReadInt32(),h=f.ReadInt32(),encoding=f.ReadInt32(),mips=f.ReadInt32();
                        if(w<1||h<1||w>4096||h>4096||mips<1||mips>13||(encoding!=1&&encoding!=5))throw new InvalidDataException(key);
                        byte[] raw=f.ReadBytes(checked((int)f.BaseStream.Length-16));
                        if(layer!=null && w==2048 && h==2048 && mips==12) {
                            if(encoding==1 && raw.Length==2796216) {
                                raw=layer.Normal(raw);
                                encoding=5;
                            }
                            else if(encoding==5 && raw.Length==5592432)
                                layer.Gloss(raw,coat);
                        }
                        t=new Texture2D(w,h,encoding==1?TextureFormat.DXT1:TextureFormat.DXT5,mips,linear);
                        t.ignoreMipmapLimit=true;
                        t.LoadRawTextureData(raw);
                        t.Apply(false,true);
                    }
                }else{
                    t=new Texture2D(2,2,TextureFormat.RGBA32,true,linear);
                    if(!ImageConversion.LoadImage(t,File.ReadAllBytes(path),false))throw new InvalidDataException(key);
                    t.ignoreMipmapLimit=true;
                    t.Apply(false,true);
                }
                t.name="Object-195 "+key;
                t.anisoLevel=8;t.wrapMode=TextureWrapMode.Repeat;t.filterMode=FilterMode.Trilinear;
                textures[key]=t;
                return t;
            }catch{if(t)UnityEngine.Object.Destroy(t);throw;}
        }
        static void Glass(Material mat,string name)
        {
            if(name.StartsWith("glass_GST_",StringComparison.Ordinal))
            {
                bool number=name=="glass_GST_ID";
                mat.color=number?new Color(.99f,.99f,.99f):name.Contains("green")?new Color(.052f,.30f,.15f):
                    name.Contains("yellow")?new Color(.48f,.26f,.036f):new Color(.47f,.042f,.025f);
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap",mat.mainTexture);
                mat.SetColor("_EmissionColor",Color.black);
                mat.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;
            }
            else if(name=="glass_window"||name=="glass_coating")
            {
                // The transparent face stays on the real aperture, exposing the original cells.
                bool large=name=="glass_window";
                mat.SetFloat("_Mode",3);
                mat.SetOverrideTag("RenderType","Transparent");
                mat.SetInt("_SrcBlend",(int)BlendMode.One);
                mat.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite",0);
                mat.DisableKeyword("_ALPHATEST_ON");mat.DisableKeyword("_ALPHABLEND_ON");
                mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.renderQueue=(int)RenderQueue.Transparent;
                mat.color=large?new Color(.042f,.126f,.16f,.29f):new Color(.032f,.082f,.099f,.245f);
                mat.SetFloat("_Metallic",large?.12f:.08f);
            }
            else if(name=="glass_hood")mat.color=new Color(.68f,.74f,.82f);
            else if(name=="glass_projector")mat.color=new Color(.78f,.83f,.79f);
            if(mat.mainTexture)mat.mainTexture.wrapMode=TextureWrapMode.Clamp;
        }
        Material LoadMaterial(Mat m,Material native) {
            if(materials.TryGetValue(m.name,out var old))return old;
            var detail=Painted(m)?Details(m.albedo):null;
            var paint=BodyColor(m);
            var normal=LoadTexture(m.normal,true,detail);
            var metal=LoadTexture(m.metallic,true,detail);
            string name="Object-195 "+m.name;
            var mat=paint&&metal?VehicleFinish.TryCreate(native,name,paint,normal,metal,detail?.ambient):null;
            if(!mat) {
                mat=new Material(Shader.Find("Standard")){name=name,enableInstancing=true};
                if(paint)mat.mainTexture=paint;
                if(detail!=null)mat.SetTexture("_OcclusionMap",detail.ambient);
                if(normal){mat.SetTexture("_BumpMap",normal);mat.EnableKeyword("_NORMALMAP");}
                if(metal){mat.SetTexture("_MetallicGlossMap",metal);mat.EnableKeyword("_METALLICGLOSSMAP");}
                if(m.color!=null&&m.color.Length>=5){
                    var c=m.color;
                    mat.color=new Color(c[0],c[1],c[2],1).gamma;
                    mat.SetFloat("_Metallic",c[3]);
                    mat.SetFloat("_Glossiness",1-c[4]);
                }
                if(m.name.StartsWith("glass_",StringComparison.Ordinal))Glass(mat,m.name);
                if(!string.IsNullOrEmpty(m.emission))
                {
                    var light=LoadTexture(m.emission,false);
                    light.wrapMode=TextureWrapMode.Clamp;
                    mat.SetTexture("_EmissionMap",light);
                }
                if(m.name.StartsWith("track_")){
                    mat.SetFloat("_Mode",1);mat.SetFloat("_Cutoff",.33f);
                    mat.SetOverrideTag("RenderType","TransparentCutout");
                    mat.EnableKeyword("_ALPHATEST_ON");mat.renderQueue=(int)RenderQueue.AlphaTest;
                    mat.SetFloat("_Metallic",.45f);mat.SetFloat("_Glossiness",.31f);
                }
            }
            TrackCoat(m,mat);materials.Add(m.name,mat);return mat;
        }
    }
}
