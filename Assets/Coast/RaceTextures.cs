using System;
using System.Collections.Generic;
using UnityEngine;

namespace Coast
{
    public static class RaceTextures
    {
        static readonly Dictionary<string,Texture2D> Cache=new Dictionary<string,Texture2D>(StringComparer.Ordinal);

        // Import the authored images as TextAssets so cloud editor TextureImporter
        // metadata cannot change which type is registered at each Resources path.
        // Decode once per texture; mipmaps keep road detail stable at a distance.
        public static Texture2D Get(string name)
        {
            if(Cache.TryGetValue(name,out var cached) && cached!=null)return cached;
            var source=Resources.Load<TextAsset>(name);
            if(source==null)throw new InvalidOperationException("Missing race texture: "+name);
            var texture=new Texture2D(2,2,TextureFormat.RGBA32,true,false){
                name=name,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=2
            };
            if(!ImageConversion.LoadImage(texture,source.bytes,true)){
                if(Application.isPlaying)UnityEngine.Object.Destroy(texture);
                else UnityEngine.Object.DestroyImmediate(texture);
                throw new InvalidOperationException("Invalid image for race texture: "+name);
            }
            Cache[name]=texture;
            return texture;
        }
    }
}
