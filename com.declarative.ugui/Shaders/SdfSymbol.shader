// SPDX-License-Identifier: MPL-2.0
// Two round-ended segments in a centered square, aspect-correct under responsive layout.
Shader "Declarative uGUI/SDF Symbol"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI texture (white quad)", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [Toggle(DUI_SYMBOL_UV)] _UVGeometry ("Stretch in UV space", Float) = 0
        _SegmentA ("First segment XY XY", Vector) = (-.28,.02,-.08,-.18)
        _SegmentB ("Second segment XY XY", Vector) = (-.08,-.18,.29,.23)
        [HideInInspector] _StencilComp ("Stencil comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil write mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil read mask", Float) = 255
        [HideInInspector] _ColorMask ("Color mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use alpha clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="False" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #pragma multi_compile_local _ DUI_SYMBOL_UV
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct Attributes
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 vertex : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 local : TEXCOORD1;
                #ifdef UNITY_UI_CLIP_RECT
                float4 mask : TEXCOORD2;
                #endif
                UNITY_VERTEX_OUTPUT_STEREO
            };
            float4 _Color,_ClipRect,_SegmentA,_SegmentB;
            float _UIMaskSoftnessX,_UIMaskSoftnessY;

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Varyings,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex=UnityObjectToClipPos(v.vertex);
                o.local=v.vertex.xyz;o.uv=v.uv;o.color=v.color*_Color;
                #ifdef UNITY_UI_CLIP_RECT
                float4 rect=clamp(_ClipRect,-2e10,2e10);
                float2 pixelSize=o.vertex.w/max(abs(mul((float2x2)UNITY_MATRIX_P,_ScreenParams.xy)),1e-5);
                o.mask=float4(v.vertex.xy*2-rect.xy-rect.zw,
                    .25/(.25*float2(_UIMaskSoftnessX,_UIMaskSoftnessY)+abs(pixelSize)));
                #endif
                return o;
            }

            float2 QuadSize(float3 p,float2 uv)
            {
                float2 a=ddx(uv), b=ddy(uv);
                float3 x=ddx(p),y=ddy(p);
                float scale=max(max(abs(a.x),abs(a.y)),max(abs(b.x),abs(b.y)));
                // Relative determinant test without four normalization divides.
                scale=max(scale,1e-12);
                float det=a.x*b.y-a.y*b.x;
                if(abs(det)<scale*scale*1e-7)return 0;
                // Length is sign-independent. Apply the positive reciprocal
                // to the two scalar lengths, not the six vector components.
                float inv=1.0/abs(det);
                return float2(length(x*b.y-y*a.y),length(y*a.x-x*b.x))*inv;
            }

            float SegmentSq(float2 p,float4 segment)
            {
                float2 v=segment.zw-segment.xy,d=p-segment.xy;
                float2 q=d-v*saturate(dot(d,v)/max(dot(v,v),1e-6));
                return dot(q,q);
            }
            float4 frag(Varyings i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                #ifdef DUI_SYMBOL_UV
                float2 p=i.uv-.5;
                #else
                float2 size=QuadSize(i.local,i.uv);
                float shortSide=min(size.x,size.y);
                float2 p=(i.uv-.5)*size/max(shortSide,1e-5);
                #endif
                float d=sqrt(min(SegmentSq(p,_SegmentA),SegmentSq(p,_SegmentB)))-.065;
                float coverage=saturate(.5-d/max(fwidth(d),1e-5));
                float alpha=i.color.a*coverage;
                #ifndef DUI_SYMBOL_UV
                alpha*=shortSide>1e-5?1:0;
                #endif
                float4 c=float4(i.color.rgb*alpha,alpha);
                #ifdef UNITY_UI_CLIP_RECT
                float2 m=saturate((_ClipRect.zw-_ClipRect.xy-abs(i.mask.xy))*i.mask.zw);
                c*=m.x*m.y;
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(c.a-.001);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
