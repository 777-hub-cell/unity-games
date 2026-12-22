Shader "Coast/Coastline"
{
 Properties
 {
    _Tarmac("Asphalt",2D)="gray"{}
    _Rock("Rock",2D)="gray"{}
    _Grass("Grass",2D)="gray"{}
    _Stucco("Walls",2D)="white"{}
    _Tiles("Tiles",2D)="white"{}
    _Sunset("Sunset",2D)="gray"{}
 }
 SubShader
 {
    Tags { "RenderPipeline"="UniversalPipeline" }
    Pass
    {
        Cull Off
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
        TEXTURE2D(_Stucco); SAMPLER(sampler_Stucco);
        TEXTURE2D(_Tiles); SAMPLER(sampler_Tiles);
        TEXTURE2D(_Tarmac); SAMPLER(sampler_Tarmac);
        TEXTURE2D(_Rock); SAMPLER(sampler_Rock);
        TEXTURE2D(_Grass); SAMPLER(sampler_Grass);
        TEXTURE2D(_Sunset); SAMPLER(sampler_Sunset);
        struct V {float4 pos:POSITION; float3 uv:TEXCOORD0;half4 col:COLOR;};
        struct F {float4 pos:SV_POSITION; float3 dir:TEXCOORD0; float3 uv:TEXCOORD1;half4 col:COLOR;};
        F Vert(V v){
            F o;
            float3 world=TransformObjectToWorld(v.pos.xyz);
            o.dir=world-_WorldSpaceCameraPos.xyz;
            o.pos=TransformWorldToHClip(world);
            o.uv=v.uv; o.col=v.col;
            return o;
        }
        half4 Frag(F i):SV_Target{
            float3 d=normalize(i.dir);
            half3 c=i.col.rgb*i.col.rgb;
            float kind=i.uv.z;
            float2 uv=i.uv.xy;
            if(kind>4.5&&kind<5.5){
                float2 pano=float2(.5+atan2(d.x,d.z)*.159155,.5+asin(clamp(d.y,-1.,1.))*.31831);
                return half4(SAMPLE_TEXTURE2D_LOD(_Sunset,sampler_Sunset,pano,0).rgb,1);
            }
            if(kind>6.5){
                c*=SAMPLE_TEXTURE2D(_Tiles,sampler_Tiles,uv).rgb*1.6;
            }else if(kind>5.5){
                c*=SAMPLE_TEXTURE2D(_Stucco,sampler_Stucco,uv).rgb*1.22;
            }else if(kind>3.5){
                // Two independent moving wave bands perturb the reflection of the sky.
                float2 water=(_WorldSpaceCameraPos.xz+i.dir.xz)*float2(.037,.12);
                float2 waves=float2(SAMPLE_TEXTURE2D(_Rock,sampler_Rock,water+_Time.y*float2(.016,.035)).r,
                    SAMPLE_TEXTURE2D(_Rock,sampler_Rock,water.yx*1.62-_Time.y*float2(.042,.012)).g);
                float3 n=normalize(float3((waves.x-.25)*.23,1,(waves.y-.25)*.29));
                float3 refl=reflect(d,n);
                float2 sky=float2(.5+atan2(refl.x,refl.z)*.159155,.5+asin(saturate(refl.y))*.31831);
                half3 horizon=SAMPLE_TEXTURE2D_LOD(_Sunset,sampler_Sunset,sky,2).rgb;
                c=lerp(half3(.012,.136,.164),horizon,.19+.63*pow(1-saturate(-dot(n,d)),4));
                c+=half3(1,.69,.34)*pow(saturate(dot(refl,normalize(float3(.59,.17,.81)))),127)*2.4;
            }else if(kind>2.5){
                c*=SAMPLE_TEXTURE2D(_Rock,sampler_Rock,uv).rgb*2.8;
            }else if(kind>1.5){
                c*=SAMPLE_TEXTURE2D(_Grass,sampler_Grass,uv).rgb*3;
            }else if(kind>.5){
                half3 a=SAMPLE_TEXTURE2D(_Tarmac,sampler_Tarmac,uv*.25).rgb;
                half3 b=SAMPLE_TEXTURE2D(_Tarmac,sampler_Tarmac,uv*.064).rgb;
                half wear=smoothstep(0,.45,abs(abs(uv.x)-3.2));
                half spec=pow(saturate(dot(d,normalize(float3(.58,-.12,.81)))),37);
                c=c*(.52*a+.27*b+.012)*(.81+.19*wear);
                c+=half3(.98,.61,.4)*spec*(.037+.45*b)*saturate(1+d.y);
            }
            float dist=length(i.dir);
            half shade=roadShadow(_WorldSpaceCameraPos+i.dir);
            c*=lerp(half3(.36,.46,.61),half3(1.11,1.00,.85),shade);
            half glow=pow(saturate(dot(d,normalize(float3(.58,.15,.81)))),14);
            c+=glow*half3(.068,.034,.016)*saturate(dist/100.0);
            half haze=1-exp2(-.0023*max(0.,dist-22));
            return half4(lerp(c,half3(.55,.56,.64),haze),1);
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
