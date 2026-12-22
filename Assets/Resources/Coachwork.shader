Shader "Coast/Coachwork"
{
 Properties
 {
    _Coat("Environment", 2D)="white"{}
    _Paint("Paint",Color)=(1,.02,.01,1)
    _Brake("Brake",Float)=0
    _Write("Depth",Float)=1
 }
 SubShader
 {
    Tags { "RenderPipeline"="UniversalPipeline" }
    Pass
    {
        Cull Off
        ZWrite [_Write]
        Blend SrcAlpha OneMinusSrcAlpha
        HLSLPROGRAM
        #pragma vertex Vert
        #pragma fragment Frag
        #pragma target 3.5
        #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        half roadShadow(float3 p){
            float3 toSun=float3(.58,.36,.81);
            float4 shadowCoord=TransformWorldToShadowCoord(p+toSun*.075);
            half shade=MainLightRealtimeShadow(shadowCoord);
            return lerp(shade,1.0,smoothstep(49.,69.,distance(p,_WorldSpaceCameraPos)));
        }
        TEXTURE2D(_Coat); SAMPLER(sampler_Coat);
        CBUFFER_START(UnityPerMaterial)
            half4 _Paint;
            half _Brake;
            float _Write;
        CBUFFER_END
        struct V {float4 pos:POSITION; float3 n:NORMAL; half4 col:COLOR; float2 spec:TEXCOORD0;};
        struct F {float4 pos:SV_POSITION; float3 ws:TEXCOORD0; half3 n:TEXCOORD1; half4 col:COLOR; half2 spec:TEXCOORD2;};
        F Vert(V v){
            F o;
            o.ws=TransformObjectToWorld(v.pos.xyz);
            o.pos=TransformWorldToHClip(o.ws);
            o.n=TransformObjectToWorldNormal(v.n);
            o.col=v.col;
            o.spec=v.spec;
            return o;
        }
        half4 Frag(F i):SV_Target
        {
            half3 v=normalize(_WorldSpaceCameraPos.xyz-i.ws);
            half3 n=normalize(i.n);
            n=dot(v,n)<0 ? -n : n;
            half3 r=reflect(-v,n);
            float2 uv=float2(.5+atan2(r.x,r.z)*.159155,.5+asin(clamp(r.y,-1.,1.))*.31831);
            half3 env=SAMPLE_TEXTURE2D_LOD(_Coat,sampler_Coat,uv,i.spec.y).rgb;
            half3 sun=normalize(half3(.58,.28,.81));
            half shade=roadShadow(i.ws);
            half ndl=saturate(dot(n,sun))*shade;
            half rim=pow(1-saturate(dot(v,n)),4);
            half3 baseCol=i.col.rgb*i.col.rgb;
            half opacity=1;
            half shine=i.spec.x;
            if(shine>1.9){baseCol=_Paint.rgb; shine=.23;}
            if(shine<-.9){baseCol=half3(.012,.029,.043); opacity=.39+.58*rim; shine=.49;}
            half3 bounce=lerp(half3(.14,.115,.105),half3(.54,.64,.83),saturate(.5+.55*n.y));
            half3 c=baseCol*(bounce+ndl*half3(1.18,.76,.45));
            half3 glint=pow(saturate(dot(r,sun)),230)*half3(3.1,2.1,1.3);
            c+=(env*(.55+1.42*env)*(.6+.4*shade)+glint*shade)*(shine+rim*min(shine*3,.64));
            if(i.spec.x<-1.9){opacity=1;c=half3(.36+.64*_Brake,.004+.032*_Brake,.006)+env*.15;}
            if(i.spec.x>2.9)c=half3(.84,.95,1);
            c*=i.col.a*(.78+.22*saturate(i.ws.y*2));
            return half4(c,opacity);
        }
        ENDHLSL
    }
    Pass
    {
        Name "ShadowCaster"
        Tags { "LightMode"="ShadowCaster" }
        Cull Off ColorMask 0 ZWrite On
        HLSLPROGRAM
        #pragma vertex ShadowVert
        #pragma fragment ShadowFrag
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        float4 ShadowVert(float4 p:POSITION):SV_POSITION{
            return TransformObjectToHClip(p.xyz);
        }
        half4 ShadowFrag():SV_Target{return 0;}
        ENDHLSL
    }
 }
}
