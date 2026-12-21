Shader "Coast/Contact"
{
 SubShader
 {
    Tags { "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" }
    Pass
    {
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        HLSLPROGRAM
        #pragma vertex Vert
        #pragma fragment Frag
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        struct F {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
        F Vert(float4 p:POSITION){
            F o;o.pos=TransformObjectToHClip(p.xyz);o.uv=p.xz;return o;
        }
        half4 Frag(F i):SV_Target{
            float2 q=abs(i.uv)-float2(.73,1.76);
            float ao=1-smoothstep(.0,.77,length(max(q,0)));
            float2 shade=abs(i.uv+float2(.66,.83))-float2(.85,1.9);
            float drop=1-smoothstep(0.,.43,length(max(shade,0)));
            return half4(.004,.005,.013,max(ao*.96,drop*.48));
        }
        ENDHLSL
    }
 }
}
