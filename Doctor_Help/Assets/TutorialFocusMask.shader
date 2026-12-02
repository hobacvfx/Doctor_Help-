Shader "DoctorHelp/UI/Tutorial Focus Mask"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [HideInInspector] _FocusStyle ("Radius / Feather", Vector) = (12,18,0,0)
        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct Input { float4 vertex : POSITION; fixed4 color : COLOR; float4 uv : TEXCOORD0; };
            struct Output { float4 vertex : SV_POSITION; fixed4 color : COLOR; float4 uv : TEXCOORD0; float2 local : TEXCOORD1; };
            float4 _FocusStyle;
            float4 _ClipRect;
            Output vert(Input v)
            {
                Output o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                o.local = v.vertex.xy;
                return o;
            }
            fixed4 frag(Output i) : SV_Target
            {
                fixed4 color = i.color;
                // Only the local patch carries positive half extents. Solid strips
                // and the hold-progress rings bypass distance-field evaluation.
                if (i.uv.z > 0 && i.uv.w > 0)
                {
                    float radius = min(_FocusStyle.x, min(i.uv.z, i.uv.w));
                    float2 q = abs(i.uv.xy) - i.uv.zw + radius;
                    float distance = length(max(q, 0)) + min(max(q.x, q.y), 0) - radius;
                    // Feather extends OUTSIDE the clear hole, never shrinking its
                    // central clear region. The mesh patch ends at full opacity.
                    color.a *= smoothstep(0, max(_FocusStyle.y, 0.0001), distance);
                }
                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(i.local, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
