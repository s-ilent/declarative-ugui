// SPDX-License-Identifier: MPL-2.0
// Adapted from supplied SilentUISDF.shader, SilentUISDF 1.shader and UISDF.shader.
// Rounded box and diagonal curve math: Inigo Quilez, as credited in the supplied
// sources. Revised geometry, curve normalization, antialiasing and composition.
Shader "Declarative uGUI/SDF Panel"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI texture (white quad)", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _MorphRadii ("Radius endpoint", Vector) = (0,0,0,0)
        [HideInInspector] _MorphWidths ("Min1 Max1 Min2 Max2", Vector) = (0,0,0,0)
        [HideInInspector] _MorphTint ("Morph recipe tint", Color) = (1,1,1,1)
        [HideInInspector] _MorphRawWeights ("Canvas preserves gamma-space payload", Float) = 0
        _Radii ("TL TR BR BL", Vector) = (0,0,0,0)
        [HideInInspector] _FeatherEdges ("Left Right Bottom Top", Vector) = (0,0,0,0)
        [Enum(Circular,0,Parabolic,1,Cubic,2)] _CornerType ("Curve", Float) = 0
        _Softness ("Additional edge softness", Float) = 0
        _Fill ("Fill", Color) = (1,1,1,1)
        _StopCount ("Gradient stops", Float) = 0
        _Stop0 ("Stop 0", Color) = (1,1,1,1)
        _Stop1 ("Stop 1", Color) = (1,1,1,1)
        _Stop2 ("Stop 2", Color) = (1,1,1,1)
        _Stop3 ("Stop 3", Color) = (1,1,1,1)
        _Stops ("Positions", Vector) = (0,1,1,1)
        _GradientDir ("Direction", Vector) = (0,-1,0,0)
        _HSVShift ("HSV shift", Vector) = (0,0,0,0)
        _HSVDir ("HSV direction", Vector) = (0,-1,0,0)
        _Border1Color ("Inset border 1", Color) = (0,0,0,0)
        _Border2Color ("Inset border 2", Color) = (0,0,0,0)
        _BorderWidths ("Widths", Vector) = (0,0,0,0)
        _Shadow1Color ("Inset shadow 1", Color) = (0,0,0,0)
        _Shadow1 ("X Y Blur", Vector) = (0,0,0,0)
        _Shadow2Color ("Inset shadow 2", Color) = (0,0,0,0)
        _Shadow2 ("X Y Blur", Vector) = (0,0,0,0)
        _HighlightColor ("Bevel", Color) = (0,0,0,0)
        _Highlight ("X Y Blur", Vector) = (0,0,0,0)
        _RadialColor ("Radial overlay", Color) = (0,0,0,0)
        _Radial ("Center XY, radii XY", Vector) = (.5,.5,.5,.5)
        _RadialSoftness ("Radial softness", Range(0,1)) = .5
        _ColorAffectInner ("Tint decorations", Range(0,1)) = 0
        _OuterColor ("Exterior shadow", Color) = (0,0,0,0)
        _Outer ("X Y Blur", Vector) = (0,0,0,0)
        [HideInInspector] _ShadowOnly ("Expanded shadow quad", Float) = 0
        [HideInInspector] _ShadowPadding ("Padding", Float) = 0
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
            // The importer selects one mutually exclusive cost tier. The default
            // remains the complete shader for hand-authored materials. Keep all
            // tiers available to build-time imported subassets and stencil copies.
            #pragma multi_compile_local _ DUI_SDF_FLAT DUI_SDF_ROUNDED DUI_SDF_CIRCULAR DUI_SDF_MORPH DUI_SDF_MORPH_CIRCULAR DUI_SDF_SHADOW DUI_SDF_SHADOW_CIRCULAR DUI_SDF_SURFACE_CIRCULAR DUI_SDF_FEATHER
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #if defined(DUI_SDF_MORPH_CIRCULAR)
            #define DUI_SDF_MORPH
            #define DUI_SDF_CIRCULAR
            #endif
            #if defined(DUI_SDF_SHADOW_CIRCULAR)
            #define DUI_SDF_SHADOW
            #endif
            #if defined(DUI_SDF_SHADOW_CIRCULAR) || defined(DUI_SDF_SURFACE_CIRCULAR) || defined(DUI_SDF_FEATHER)
            #define DUI_SDF_CIRCULAR
            #endif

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
            float4 _Color,_ClipRect,_Radii,_Fill,_Stops,_Stop0,_Stop1,_Stop2,_Stop3;
            float4 _GradientDir,_HSVDir,_HSVShift,_BorderWidths;
            float4 _MorphRadii,_MorphWidths,_MorphTint,_FeatherEdges;
            float _MorphRawWeights;
            float4 _Border1Color,_Border2Color,_Shadow1Color,_Shadow2Color,_HighlightColor;
            float4 _Shadow1,_Shadow2,_Highlight,_Radial,_RadialColor,_Outer,_OuterColor;
            float _CornerType,_Softness,_StopCount,_RadialSoftness,_ColorAffectInner;
            float _ShadowOnly,_ShadowPadding,_UIMaskSoftnessX,_UIMaskSoftnessY;

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Varyings,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex=UnityObjectToClipPos(v.vertex);
                o.local=v.vertex.xyz;o.uv=v.uv;o.color=v.color*_Color;
                #if defined(DUI_SDF_MORPH) && !defined(UNITY_COLORSPACE_GAMMA)
                // Default linear-space Canvases convert mesh RGB to linear.
                // Restore the data channels once per vertex, not per fragment.
                // A Canvas preserving gamma-space vertices opts out explicitly.
                UNITY_BRANCH if(_MorphRawWeights<.5)
                    o.color.rgb=float3(LinearToGammaSpaceExact(o.color.r),
                        LinearToGammaSpaceExact(o.color.g),LinearToGammaSpaceExact(o.color.b));
                #endif
                #ifdef UNITY_UI_CLIP_RECT
                float4 rect=clamp(_ClipRect,-2e10,2e10);
                float2 pixelSize=o.vertex.w/max(abs(mul((float2x2)UNITY_MATRIX_P,_ScreenParams.xy)),1e-5);
                o.mask=float4(v.vertex.xy*2-rect.xy-rect.zw,
                    .25/(.25*float2(_UIMaskSoftnessX,_UIMaskSoftnessY)+abs(pixelSize)));
                #endif
                return o;
            }

            // Sprite-less Image UV0 spans its current quad. Invert its projected
            // UV Jacobian against UI mesh positions: no per-size material/behaviour.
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
            // Select the coefficients once for the same two diagonal curves.
            // Horner evaluation and conditional selects avoid eight branch diamonds.
            float Curve(float t,float3 coeff) { return mad(t*t,mad(coeff.x,t,coeff.y),coeff.z); }
            float Slope(float t,float3 coeff) { return t*mad(3*coeff.x,t,2*coeff.y); }

            // Diagonal coordinates scale by sqrt(2)/r. Convert the bounded
            // nearest-point distance back with r/sqrt(2), not sqrt(2)*r.
            float Distance(float2 p,float2 b,float4 radii)
            {
                float r=p.y>=0?(p.x<0?radii.x:radii.y):(p.x>=0?radii.z:radii.w);
                r=clamp(r,0,min(b.x,b.y));
                float2 q=abs(p)-b+r;
                float circle=length(max(q,0))+min(max(q.x,q.y),0)-r;
                #if defined(DUI_SDF_ROUNDED) || defined(DUI_SDF_CIRCULAR)
                return circle;
                #else
                UNITY_BRANCH if(_CornerType<.5||r<1e-5||max(q.x,q.y)<=0)return circle;
                float2 z=float2(abs(q.x-q.y),q.x+q.y-r)/r;
                float3 coeff=_CornerType<1.5?float3(0,-.5,.5):float3(1.0/3,-1,2.0/3);
                // Binary fractions are exact: track the bracket midpoint and
                // halve the displacement rather than updating both endpoints.
                float t=.5;
                float stepSize=.25;
                [unroll] for(int k=0;k<8;k++)
                {
                    float f=(z.x-t)+(z.y-Curve(t,coeff))*Slope(t,coeff);
                    t+=f>0?stepSize:-stepSize;
                    stepSize*=.5;
                }
                float lo=t-stepSize*2,hi=t+stepSize*2;
                float2 a=float2(lo,Curve(lo,coeff)),v=float2(hi,Curve(hi,coeff))-a,d=z-a;
                // Compare squared distances in layout units and take only
                // the winning square root. Keep geometry and AA in FP32.
                float2 delta=(d-v*saturate(dot(d,v)/max(dot(v,v),1e-10)))*(r*.70710678);
                // The adjacent edges end at q=(r,0) and q=(0,r).
                float2 sideX=float2(q.x-r,max(q.y,0)),sideY=float2(max(q.x,0),q.y-r);
                float nearestSq=min(dot(delta,delta),min(dot(sideX,sideX),dot(sideY,sideY)));
                bool outside=max(q.x,q.y)>r || (min(q.x,q.y)>0 && z.y>=Curve(saturate(z.x),coeff));
                return sqrt(nearestSq)*(outside?1:-1);
                #endif
            }
            float Coverage(float d,float aa){return saturate(.5-d/max(aa,1e-5));}
            float4 Premul(float4 c){return float4(c.rgb*c.a,c.a);}
            float4 Over(float4 under,float4 over){return over+under*(1-over.a);}
            float4 Layer(float4 under,float4 color,float coverage,float3 tint)
            {
                color.rgb*=tint;color.a*=saturate(coverage);return Over(under,Premul(color));
            }
            float GradientT(float2 p,float2 b,float2 dir)
            {return saturate(.5+.5*dot(p,dir)/max(dot(b,abs(dir)),1e-5));}
            float4 Stops(float t)
            {
                float4 a=lerp(Premul(_Stop0),Premul(_Stop1),saturate((t-_Stops.x)/max(_Stops.y-_Stops.x,1e-5)));
                if(_StopCount>2.5)a=lerp(a,Premul(_Stop2),saturate((t-_Stops.y)/max(_Stops.z-_Stops.y,1e-5)));
                if(_StopCount>3.5)a=lerp(a,Premul(_Stop3),saturate((t-_Stops.z)/max(_Stops.w-_Stops.z,1e-5)));
                return a;
            }
            // HSV conversion adapted from supplied shader sources.
            float3 RGBToHSV(float3 c)
            {
                float4 K=float4(0,-1.0/3,2.0/3,-1);
                float4 p=lerp(float4(c.bg,K.wz),float4(c.gb,K.xy),step(c.b,c.g));
                float4 q=lerp(float4(p.xyw,c.r),float4(c.r,p.yzx),step(p.x,c.r));
                float d=q.x-min(q.w,q.y),e=1e-10;
                return float3(abs(q.z+(q.w-q.y)/(6*d+e)),d/(q.x+e),q.x);
            }
            float3 HSVToRGB(float3 c)
            {
                float3 p=abs(frac(c.xxx+float3(1,2.0/3,1.0/3))*6-3);
                return c.z*lerp(1,saturate(p-1),c.y);
            }
            float4 Inset(float4 under,float4 color,float4 settings,float2 p,float2 b,float4 radii,float aa,float3 tint)
            {
                UNITY_BRANCH if(color.a>0)
                {
                    float d=Distance(p-settings.xy,b,radii);
                    float blur=max(settings.z,aa*.5);
                    under=Layer(under,color,smoothstep(-blur,blur,d),tint);
                }
                return under;
            }
            float4 Exterior(float2 p,float2 b,float4 radii,float aa,float shape)
            {
                float sd=Distance(p-_Outer.xy,b,radii);
                float blur=max(_Outer.z,aa*.5);
                return Premul(float4(_OuterColor.rgb,_OuterColor.a*(1-smoothstep(-blur,blur,sd))*(1-shape)));
            }
            // Closest-point displacement from the rounded rectangle,
            // normalized by independent edge distances. Flat interior,
            // smooth exterior, elliptic falloff at the rounded corners.
            float FeatherCoverage(float2 p,float2 b,float4 radii,float d,float aa)
            {
                float r=p.y>=0?(p.x<0?radii.x:radii.y):(p.x>=0?radii.z:radii.w);
                r=clamp(r,0,min(b.x,b.y));
                float2 q=max(abs(p)-b+r,0);
                float2 normal=q/max(length(q),1e-5);
                float2 edges=float2(p.x<0?_FeatherEdges.x:_FeatherEdges.y,
                                    p.y<0?_FeatherEdges.z:_FeatherEdges.w);
                float2 safeEdges=lerp(max(aa*.5,1e-5),edges,step(1e-5,edges));
                float t=max(d,0)*length(normal/max(safeEdges,1e-5));
                return 1-smoothstep(0,1,t);
            }
            float4 frag(Varyings i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                #if defined(DUI_SDF_FLAT)
                // The Image quad is the rectangle. Rasterization supplies its
                // straight edges; no distance, derivatives or extra opacity ramp.
                float4 c=Premul(_Fill)*float4(i.color.rgb,1)*i.color.a;
                #else
                float2 size=QuadSize(i.local,i.uv),b=max(size*.5-_ShadowPadding,0);
                float2 p=(i.uv-.5)*size;
                #if defined(DUI_SDF_FEATHER)
                // Undo asymmetric expansion; 2-unit guard matches the baker.
                float2 lo=_FeatherEdges.xz+2,hi=_FeatherEdges.yw+2;
                b=max((size-lo-hi)*.5,0);
                p+=.5*(hi-lo);
                #endif
                float4 radii=_Radii;
                float2 widths=_BorderWidths.xy;
                #ifdef DUI_SDF_MORPH
                // The existing native animation backend writes three normalized
                // weights, not colour. CanvasGroup alpha is independent.
                float3 weights=saturate(i.color.rgb);
                radii=lerp(radii,_MorphRadii,weights.r);
                widths=float2(lerp(_MorphWidths.x,_MorphWidths.y,weights.g),
                              lerp(_MorphWidths.z,_MorphWidths.w,weights.b));
                i.color=float4(_MorphTint.rgb,_MorphTint.a*i.color.a);
                #endif
                float d=Distance(p,b,radii);
                float aa=max(fwidth(d),max(_Softness,1e-5)),shape=Coverage(d,aa);
                #if defined(DUI_SDF_FEATHER)
                float fill=FeatherCoverage(p,b,radii,d,aa);
                float4 c=Premul(_Fill)*float4(i.color.rgb,1)*fill;
                // Independent, crisp inset border bands; do not clip the
                // feather fill to the core shape.
                UNITY_BRANCH if((widths.x>0&&_Border1Color.a>0)||(widths.y>0&&_Border2Color.a>0))
                {
                    float a=widths.x>0?saturate(.5+(d+widths.x)/aa):0;
                    float z=widths.y>0?saturate(.5+(d+widths.x+widths.y)/aa):a;
                    float4 bands=Premul(_Border1Color)*a+Premul(_Border2Color)*max(0,z-a);
                    c=Over(c,bands*shape);
                }
                #elif defined(DUI_SDF_ROUNDED)
                float4 c=Premul(_Fill)*float4(i.color.rgb,1)*shape;
                #else
                #if defined(DUI_SDF_SHADOW)
                // Expanded shadow children never evaluate the surface stack.
                float4 c=Exterior(p,b,radii,aa,shape);
                #else
                float4 c=0;
                #if !defined(DUI_SDF_SURFACE_CIRCULAR)
                UNITY_BRANCH if(_ShadowOnly>.5)
                {
                    c=Exterior(p,b,radii,aa,shape);
                }
                else
                #endif
                {
                    c=Premul(_Fill);
                    UNITY_BRANCH if(_StopCount>1.5)c=Stops(GradientT(p,b,_GradientDir.xy));
                    c.rgb*=i.color.rgb;
                    #if !defined(DUI_SDF_SURFACE_CIRCULAR)
                    UNITY_BRANCH if(any(abs(_HSVShift.xyz)>1e-6))
                    {
                        float3 hsv=RGBToHSV(c.rgb/max(c.a,1e-5));
                        hsv+=_HSVShift.xyz*GradientT(p,b,_HSVDir.xy);
                        c.rgb=HSVToRGB(float3(frac(hsv.x),saturate(hsv.y),saturate(hsv.z)))*c.a;
                    }
                    float3 tint=lerp(1,i.color.rgb,_ColorAffectInner);
                    UNITY_BRANCH if(_RadialColor.a>0)
                    {
                        float radius=length((i.uv-_Radial.xy)/max(_Radial.zw,1e-5));
                        c=Layer(c,_RadialColor,1-smoothstep(min(_RadialSoftness,.999),1,radius),tint);
                    }
                    c=Inset(c,_Shadow2Color,_Shadow2,p,b,radii,aa,tint);
                    c=Inset(c,_HighlightColor,_Highlight,p,b,radii,aa,tint);
                    c=Inset(c,_Shadow1Color,_Shadow1,p,b,radii,aa,tint);
                    #else
                    // Common circular controls: gradient and inset borders only.
                    float3 tint=lerp(1,i.color.rgb,_ColorAffectInner);
                    #endif
                    UNITY_BRANCH if((widths.x>0&&_Border1Color.a>0)||(widths.y>0&&_Border2Color.a>0))
                    {
                        float a=widths.x>0?saturate(.5+(d+widths.x)/aa):0;
                        float z=widths.y>0?saturate(.5+(d+widths.x+widths.y)/aa):a;
                        float4 bands=Premul(float4(_Border1Color.rgb*tint,_Border1Color.a))*a+
                            Premul(float4(_Border2Color.rgb*tint,_Border2Color.a))*max(0,z-a);
                        c=Over(c,bands);
                    }
                    c*=shape;
                }
                #endif // shadow-only vs surface
                #endif // decorated tiers
                // Premultiplied output: the vertex/CanvasGroup alpha affects all layers once.
                c*=i.color.a*(min(b.x,b.y)>1e-5?1:0);
                #endif // geometry tiers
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
