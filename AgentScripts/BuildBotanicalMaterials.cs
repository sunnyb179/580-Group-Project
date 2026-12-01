using System;
using System.IO;
using UnityEngine;
using UnityEditor;

/// <summary>Subtle, physically scaled leaf/petal surface detail; no painted lighting or silhouettes.</summary>
public static class BuildBotanicalMaterials
{
    const string Root="Assets/MoonlitBloom/Art/Textures/BotanicalV3";
    const int Tile=1024,Width=Tile*2,Height=Tile;
    public static string Build()
    {
        Directory.CreateDirectory(Root);
        var surface=new Color32[Width*Height];var normal=new Color32[surface.Length];var masks=new Color32[surface.Length];var heights=new float[surface.Length];
        const float e=1f/(Tile-17);
        for(int y=0;y<Height;y++)for(int x=0;x<Width;x++){
            bool leaf=x<Tile;float u=Mathf.Clamp01(((x%Tile)-8f)/(Tile-17)),v=Mathf.Clamp01((y-8f)/(Height-17));
            float relief=Relief(u,v,leaf,out float pigment,out float thickness);
            float grain=(Mathf.PerlinNoise(u*150+19,v*130+71)-.5f)*.007f;
            // Centimetre-scale pigment follows soft petal fibres / leaf tissue islands.
            // This survives ordinary viewing distance; micro veins stay deliberately quiet.
            float tissue=Mathf.PerlinNoise(u*5.7f+12,v*7.3f+3)*2-1;
            float fan=(u-.5f)/Mathf.Pow(.18f+.82f*v,.62f);
            float fibres=Mathf.Sin(fan*43+Mathf.Sin(v*7)*.20f)*.65f+Mathf.Sin(fan*83+v*1.4f)*.35f;
            float broad=leaf?tissue:(fibres*.72f+tissue*.28f)*Mathf.SmoothStep(.15f,.80f,v);
            float root=leaf?0:1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.02f,.45f,v));
            float value=Mathf.Clamp01(.952f+pigment+grain+broad*(leaf?.065f:.045f)-root*.022f);
            // A small, bounded variation breaks perfectly uniform plastic highlights.
            // Follow the physical relief gently; no painted lighting or dark vein outlines.
            float reliefVariation=Mathf.Clamp01(relief/(leaf?.00065f:.00015f))*2-1;
            float grainVariation=Mathf.PerlinNoise(u*38+43,v*29+13)*2-1;
            float smoothness=(leaf?.43f:.35f)+Mathf.Clamp(reliefVariation*.3f+grainVariation*.15f+broad*.55f,-1,1)*.05f;
            int i=y*Width+x;
            surface[i]=(Color32)new Color(value,value*(1-root*.006f),value*(1-root*.025f),smoothness);
            heights[i]=relief;
            masks[i]=(Color32)new Color(thickness,Mathf.Clamp01(.985f-Mathf.Abs(pigment)*.18f),0,1);
        }
        for(int y=0;y<Height;y++)for(int x=0;x<Width;x++){
            bool leaf=x<Tile;int tileStart=leaf?0:Tile;
            float dx=heights[y*Width+Mathf.Min(tileStart+Tile-1,x+1)]-heights[y*Width+Mathf.Max(tileStart,x-1)];
            float dy=heights[Mathf.Min(Height-1,y+1)*Width+x]-heights[Mathf.Max(0,y-1)*Width+x];
            Vector3 n=new Vector3(-dx/(2*e*(leaf?.18f:.25f)),-dy/(2*e*(leaf?.43f:.33f)),1).normalized;
            normal[y*Width+x]=(Color32)new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f,1);
        }
        Save("botanical-surface",surface,true);Save("botanical-normal",normal,true);Save("botanical-mask",masks,true);
        AssetDatabase.Refresh();
        foreach(string name in new[]{"botanical-surface","botanical-normal","botanical-mask"}){
            string path=Root+"/"+name+".png";var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=name.Contains("normal")?TextureImporterType.NormalMap:TextureImporterType.Default;
            // Surface RGB is a numerical multiplier on authored linear vertex colour,
            // not albedo colour: .964 must reach the shader as .964, not sRGB-decoded .920.
            importer.sRGBTexture=false;importer.alphaSource=TextureImporterAlphaSource.FromInput;importer.alphaIsTransparency=false;
            importer.maxTextureSize=2048;importer.mipmapEnabled=true;importer.anisoLevel=4;importer.wrapMode=TextureWrapMode.Clamp;
            importer.textureCompression=TextureImporterCompression.CompressedHQ;importer.SaveAndReimport();
        }
        Shader shader=Shader.Find("Moonlit Bloom/Botanical");
        string materialPath="Assets/MoonlitBloom/Materials/Silken Botanical Flowers.mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);if(!material){material=new Material(shader);AssetDatabase.CreateAsset(material,materialPath);}material.shader=shader;
        material.SetTexture("_SurfaceMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/botanical-surface.png"));
        material.SetTexture("_NormalMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/botanical-normal.png"));
        material.SetTexture("_MaskMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/botanical-mask.png"));
        material.SetFloat("_DetailStrength",1);material.SetFloat("_NormalStrength",.45f);material.SetFloat("_Translucency",.16f);
        material.enableInstancing=true;EditorUtility.SetDirty(material);AssetDatabase.SaveAssets();
        return "2048x1024 leaf/petal atlas: surface+smoothness, tangent normal, thickness+microAO; persistent shared material assigned.";
    }
    static float Relief(float u,float v,bool leaf,out float pigment,out float thickness)
    {
        u=Mathf.Clamp01(u);v=Mathf.Clamp01(v);float center=G((u-.5f)/.018f),veins=0;
        if(leaf){
            for(int side=-1;side<=1;side+=2)for(int k=0;k<9;k++){
                float veinOrigin=.10f+k*.095f;float along=(u-.5f)*side;
                float line=veinOrigin+along*.58f+along*along*.32f;
                float mask=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.055f,along))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,.49f,along)));
                veins+=G((v-line)/.0055f)*mask;
            }
            pigment=center*.023f+veins*.010f;
            thickness=Mathf.Clamp01(.48f+center*.42f+veins*.10f);
            return center*.00065f+veins*.00017f;
        }
        for(int side=-1;side<=1;side+=2)for(int k=1;k<=7;k++){
            float line=.5f+side*(k*.060f)*Mathf.Pow(.08f+.92f*v,.72f);
            veins+=G((u-line)/.0055f);
        }
        float root=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.05f,.36f,v));
        pigment=-center*.010f+veins*.008f-root*.018f;
        thickness=Mathf.Clamp01(.25f+root*.52f+center*.10f);
        return center*.00015f+veins*.000115f;
    }
    static float G(float value)=>Mathf.Exp(-value*value);
    static void Save(string name,Color32[] pixels,bool linear)
    {
        var texture=new Texture2D(Width,Height,TextureFormat.RGBA32,false,linear);texture.SetPixels32(pixels);texture.Apply();
        File.WriteAllBytes(Root+"/"+name+".png",texture.EncodeToPNG());UnityEngine.Object.DestroyImmediate(texture);
    }
}
