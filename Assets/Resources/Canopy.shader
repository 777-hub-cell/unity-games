Shader "Coast/Canopy"
{
 Properties { _Tree("Canopy atlas",2D)="white"{} }
 SubShader
 {
    Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    TEXTURE2D(_Tree); SAMPLER(sampler_Tree);
    struct V {float4 p:POSITION;float2 uv:TEXCOORD0;half4 tint:COLOR;};
    struct F {float4 p:SV_POSITION;float2 uv:TEXCOORD0;half4 tint:COLOR;float3 ws:TEXCOORD1;};
    F TreeVert(V i){
        F o;o.ws=TransformObjectToWorld(i.p.xyz);
        o.p=TransformWorldToHClip(o.ws);o.uv=i.uv;o.tint=i.tint;return o;
    }
    half4 TreeSample(F i){
        half4 value=SAMPLE_TEXTURE2D(_Tree,sampler_Tree,i.uv);
        clip(value.a-.28);
        return value;
    }
    ENDHLSL
    Pass
    {
        Cull Off
        HLSLPROGRAM
        #pragma vertex TreeVert
        #pragma fragment Leaves
        #pragma target 3.0
        half4 Leaves(F i):SV_Target{
            half4 leaf=TreeSample(i);
            half3 color=leaf.rgb*i.tint.rgb*lerp(half3(.52,.59,.65),half3(1.3,1.05,.73),i.uv.y);
            half haze=1-exp2(-.0023*max(0.,distance(_WorldSpaceCameraPos.xyz,i.ws)-22));
            return half4(lerp(color,half3(.54,.56,.63),haze),1);
        }
        ENDHLSL
    }
    Pass
    {
        Name "ShadowCaster"
        Tags { "LightMode"="ShadowCaster" }
        Cull Off ZWrite On ColorMask 0
        HLSLPROGRAM
        #pragma vertex TreeVert
        #pragma fragment TreeShadow
        half4 TreeShadow(F i):SV_Target{return TreeSample(i);}
        #pragma target 3.0
        ENDHLSL
    }
 }
}
