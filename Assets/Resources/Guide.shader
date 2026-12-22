Shader "Coast/Guide"
{
 SubShader
 {
    Tags { "Queue"="Transparent-20" "RenderPipeline"="UniversalPipeline" }
    Pass
    {
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        HLSLPROGRAM
        #pragma vertex Vert
        #pragma fragment Frag
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        struct F {float4 pos:SV_POSITION;half4 col:COLOR;};
        F Vert(float4 p:POSITION,half4 tint:COLOR){
            F o;o.pos=TransformObjectToHClip(p.xyz);o.col=half4(tint.rgb*tint.rgb,tint.a);return o;
        }
        half4 Frag(F i):SV_Target{return i.col;}
        ENDHLSL
    }
 }
}
