Shader "DoctorHelp/DeskContactShadow"
{
    Properties
    {
        _Color ("Shadow", Color) = (0,0,0,0.85)
        _Softness ("Edge softness", Range(0.01,0.5)) = 0.22
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Softness;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes i)
            {
                Varyings o; o.positionCS=TransformObjectToHClip(i.positionOS.xyz); o.uv=i.uv; return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                // A low, slightly skewed footprint on the desk, with a narrow penumbra.
                // No texture, lights, runtime mesh generation or extra sprite memory.
                float2 p=i.uv*2-1;
                p.x+=p.y*.16;
                float2 q=p*p; q*=q;
                float edge=sqrt(sqrt(q.x+q.y));
                return half4(_Color.rgb,_Color.a*(1-smoothstep(1-_Softness,1,edge)));
            }
            ENDHLSL
        }
    }
}
