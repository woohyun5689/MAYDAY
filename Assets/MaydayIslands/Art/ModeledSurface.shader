Shader "Mayday/Modeled Surfaces"
{
    Properties
    {
        [MainTexture] _BaseMap("Authored base texture",2D)="white" {}
        [MainColor] _BaseColor("Authored base color",Color)=(1,1,1,1)
        [IntRange] _SurfaceKind("Surface kind: paint, metal, wood, fabric, rubber, stone, skin, relics",Range(0,7))=0
        _SurfacePatterns("Wood / Cloth / Metal / Stone",2D)="gray" {}
        _PainterColorMap("Painter base color",2D)="gray" {}
        _PainterSurfaceMap("Painter metallic / roughness / height",2D)="gray" {}
        _PainterNormalMap("Painter normal",2D)="bump" {}
        _PainterMapWeight("Painter contribution",Range(0,1))=0
        _Metallic("Metallic",Range(0,1))=0
        _Smoothness("Smoothness",Range(0,1))=.3
        _DetailScale("Detail scale",Float)=1
        _DetailStrength("Surface color detail",Range(0,1))=.32
        _Relief("Shallow surface relief",Range(0,1))=.35
        _Weathering("Exposure and wear",Range(0,1))=.18
        [Toggle] _UseVertexColor("Use authored vertex colors",Float)=0
        [HDR] _EmissionColor("Emission",Color)=(0,0,0,0)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull",Float)=2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Cull [_Cull]
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _EmissionColor;
            float _SurfaceKind, _Metallic, _Smoothness, _DetailScale;
            float _DetailStrength, _Relief, _Weathering, _UseVertexColor, _Cull, _PainterMapWeight;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_SurfacePatterns); SAMPLER(sampler_SurfacePatterns);

        TEXTURE2D(_PainterColorMap); SAMPLER(sampler_PainterColorMap);
        TEXTURE2D(_PainterSurfaceMap); SAMPLER(sampler_PainterSurfaceMap);
        TEXTURE2D(_PainterNormalMap); SAMPLER(sampler_PainterNormalMap);

        struct Attributes
        {
            float4 positionOS:POSITION;
            float3 normalOS:NORMAL;
            float2 uv:TEXCOORD0;
            half4 color:COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS:SV_POSITION;
            float3 positionWS:TEXCOORD0;
            float3 positionOS:TEXCOORD1;
            half3 normalWS:TEXCOORD2;
            half3 normalOS:TEXCOORD3;
            float2 uv:TEXCOORD4;
            half fog:TEXCOORD5;
            half4 color:COLOR;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        Varyings ModelVert(Attributes input)
        {
            Varyings output=(Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            VertexPositionInputs position=GetVertexPositionInputs(input.positionOS.xyz);
            output.positionCS=position.positionCS;
            output.positionWS=position.positionWS;
            output.positionOS=input.positionOS.xyz;
            output.normalWS=TransformObjectToWorldNormal(input.normalOS);
            output.normalOS=input.normalOS;
            output.uv=input.uv;
            output.color=input.color;
            output.fog=ComputeFogFactor(position.positionCS.z);
            return output;
        }
        float SurfaceHash(float3 p)
        {
            p=frac(p*.1031);p+=dot(p,p.yzx+33.33);
            return frac((p.x+p.y)*p.z);
        }
        float SurfaceNoise(float3 p)
        {
            float3 cell=floor(p),f=frac(p);f=f*f*(3-2*f);
            return lerp(lerp(lerp(SurfaceHash(cell),SurfaceHash(cell+float3(1,0,0)),f.x),
                lerp(SurfaceHash(cell+float3(0,1,0)),SurfaceHash(cell+float3(1,1,0)),f.x),f.y),
                lerp(lerp(SurfaceHash(cell+float3(0,0,1)),SurfaceHash(cell+float3(1,0,1)),f.x),
                lerp(SurfaceHash(cell+float3(0,1,1)),SurfaceHash(cell+1),f.x),f.y),f.z);
        }
        struct SurfaceSample
        {
            half3 painterColor;
            half painterRoughness;
            half painterMetallic;
            float relief;
            float broad;
            float fine;
            float wood;
            float cloth;
            float metal;
            float stone;
            float paint;
            float soft;
            float skin;
            float fade;
        };
        SurfaceSample ReadSurface(Varyings input)
        {
            SurfaceSample s=(SurfaceSample)0;
            float kind=round(clamp(_SurfaceKind,0,7));
            s.paint=1-step(.5,abs(kind));
            s.metal=1-step(.5,abs(kind-1));
            s.wood=1-step(.5,abs(kind-2));
            s.cloth=1-step(.5,abs(kind-3));
            s.soft=1-step(.5,abs(kind-4));
            s.stone=1-step(.5,abs(kind-5));
            s.skin=1-step(.5,abs(kind-6));
            if(kind>6.5)
            {
                half3 pigment=lerp(half3(1,1,1),input.color.rgb,saturate(_UseVertexColor))*_BaseColor.rgb;
                float warm=saturate((pigment.r-pigment.b)*5)*smoothstep(1.05,1.4,pigment.r/max(pigment.g,.001));
                float chroma=max(pigment.r,max(pigment.g,pigment.b))-min(pigment.r,min(pigment.g,pigment.b));
                s.wood=warm;
                // Dark neutral fragments can be metal, but gray coastal stones remain predominantly dielectric.
                s.metal=(1-warm)*(1-smoothstep(.018,.075,chroma))*(1-smoothstep(.055,.18,dot(pigment,half3(.21,.72,.07))))*.12;
                s.stone=1-s.wood-s.metal;
            }
            float3 weights=pow(abs(normalize(input.normalOS)),4);
            weights/=max(dot(weights,float3(1,1,1)),.0001);
            float scale=max(_DetailScale,.01);
            float3 p=input.positionOS*scale;
            half4 packed=SAMPLE_TEXTURE2D(_SurfacePatterns,sampler_SurfacePatterns,p.zy)*weights.x
                +SAMPLE_TEXTURE2D(_SurfacePatterns,sampler_SurfacePatterns,p.xz)*weights.y
                +SAMPLE_TEXTURE2D(_SurfacePatterns,sampler_SurfacePatterns,p.xy)*weights.z;
            // Clothing and skin follow authored UVs through skeletal animation.
            half4 uvDetail=SAMPLE_TEXTURE2D(_SurfacePatterns,sampler_SurfacePatterns,input.uv*scale);
            s.relief=packed.r*s.wood+uvDetail.g*s.cloth+packed.b*(s.metal+s.paint)
                +packed.a*(s.stone+s.soft)+uvDetail.a*s.skin;
            s.painterColor=half3(1,1,1);s.painterRoughness=1-_Smoothness;s.painterMetallic=_Metallic;
            if(_PainterMapWeight>.001)
            {
                half4 painter;
                if(s.cloth+s.skin>.5)
                {
                    painter=SAMPLE_TEXTURE2D(_PainterSurfaceMap,sampler_PainterSurfaceMap,input.uv*scale);
                    s.painterColor=SAMPLE_TEXTURE2D(_PainterColorMap,sampler_PainterColorMap,input.uv*scale).rgb;
                }
                else
                {
                    painter=SAMPLE_TEXTURE2D(_PainterSurfaceMap,sampler_PainterSurfaceMap,p.zy)*weights.x
                        +SAMPLE_TEXTURE2D(_PainterSurfaceMap,sampler_PainterSurfaceMap,p.xz)*weights.y
                        +SAMPLE_TEXTURE2D(_PainterSurfaceMap,sampler_PainterSurfaceMap,p.xy)*weights.z;
                    s.painterColor=SAMPLE_TEXTURE2D(_PainterColorMap,sampler_PainterColorMap,p.zy).rgb*weights.x
                        +SAMPLE_TEXTURE2D(_PainterColorMap,sampler_PainterColorMap,p.xz).rgb*weights.y
                        +SAMPLE_TEXTURE2D(_PainterColorMap,sampler_PainterColorMap,p.xy).rgb*weights.z;
                }
                s.relief=lerp(s.relief,painter.b,_PainterMapWeight);
                s.painterRoughness=painter.g;s.painterMetallic=painter.r;
            }
            s.broad=lerp(SurfaceNoise(p*.42),uvDetail.b,saturate(s.cloth+s.skin));
            s.fine=lerp(packed.a,uvDetail.a,saturate(s.cloth+s.skin));
            s.fade=1-smoothstep(45,180,distance(_WorldSpaceCameraPos,input.positionWS));
            return s;
        }
        half3 SurfaceNormal(Varyings input,half3 normal,SurfaceSample s)
        {
            float heightScale=s.wood*.005+s.cloth*.0008+s.metal*.0012+s.paint*.0007
                +s.soft*.0014+s.stone*.01+s.skin*.00025;
            float height=(s.relief-.5)*heightScale*_Relief*s.fade;
            float3 dx=ddx(input.positionWS),dy=ddy(input.positionWS);
            float3 r1=cross(dy,normal),r2=cross(normal,dx);
            float determinant=dot(dx,r1);
            half3 bumped=normalize(normal-sign(determinant)*(ddx(height)*r1+ddy(height)*r2)/max(abs(determinant),.00001));
            if(_PainterMapWeight>.001)
            {
                float scale=max(_DetailScale,.01);half3 nativeNormal;
                if(s.cloth+s.skin>.5)
                {
                    half3 tangentNormal=UnpackNormal(SAMPLE_TEXTURE2D(_PainterNormalMap,sampler_PainterNormalMap,input.uv*scale));
                    float2 du=ddx(input.uv),dv=ddy(input.uv);
                    float3 tangent=r1*du.x+r2*dv.x,bitangent=r1*du.y+r2*dv.y;
                    float inverseLength=rsqrt(max(max(dot(tangent,tangent),dot(bitangent,bitangent)),.00001));
                    nativeNormal=normalize(tangent*tangentNormal.x*inverseLength+bitangent*tangentNormal.y*inverseLength+normal*tangentNormal.z);
                }
                else
                {
                    float3 p=input.positionOS*scale,n=normalize(input.normalOS);
                    float3 weights=pow(abs(n),4);weights/=max(dot(weights,float3(1,1,1)),.0001);
                    half3 a=UnpackNormal(SAMPLE_TEXTURE2D(_PainterNormalMap,sampler_PainterNormalMap,p.zy));
                    half3 b=UnpackNormal(SAMPLE_TEXTURE2D(_PainterNormalMap,sampler_PainterNormalMap,p.xz));
                    half3 c=UnpackNormal(SAMPLE_TEXTURE2D(_PainterNormalMap,sampler_PainterNormalMap,p.xy));
                    a=half3(a.z*n.x,a.y*sign(n.x)+n.y,a.x*sign(n.x)+n.z);
                    b=half3(b.x*sign(n.y)+n.x,b.z*n.y,b.y*sign(n.y)+n.z);
                    c=half3(c.x*sign(n.z)+n.x,c.y*sign(n.z)+n.y,c.z*n.z);
                    nativeNormal=normalize(TransformObjectToWorldNormal(a*weights.x+b*weights.y+c*weights.z));
                    nativeNormal*=dot(nativeNormal,normal)<0?-1:1;
                }
                bumped=normalize(lerp(bumped,nativeNormal,_PainterMapWeight*.6*s.fade));
            }
            return bumped;
        }
        ENDHLSL

        Pass
        {
            Name "Forward" Tags { "LightMode"="UniversalForward" }
            ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ModelVert
            #pragma fragment ModelFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            half4 ModelFrag(Varyings input,FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 geometricNormal=normalize(input.normalWS)*IS_FRONT_VFACE(face,1,-1);
                SurfaceSample surfaceSample=ReadSurface(input);
                half3 normal=SurfaceNormal(input,geometricNormal,surfaceSample);
                half3 baseColor=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,TRANSFORM_TEX(input.uv,_BaseMap)).rgb*_BaseColor.rgb;
                baseColor*=lerp(half3(1,1,1),input.color.rgb,saturate(_UseVertexColor));
                float colorAmplitude=surfaceSample.wood*.18+surfaceSample.cloth*.08+surfaceSample.metal*.07+surfaceSample.paint*.04
                    +surfaceSample.soft*.07+surfaceSample.stone*.16+surfaceSample.skin*.018;
                baseColor*=1+(surfaceSample.relief-.5)*colorAmplitude*_DetailStrength*surfaceSample.fade;
                baseColor*=1+(surfaceSample.broad-.5)*_Weathering*(.09+surfaceSample.wood*.09+surfaceSample.stone*.05);
                float exposure=_Weathering*surfaceSample.fade;
                // Fine mineral deposits, faded grain and mild oxidation retain the authored palette.
                baseColor=lerp(baseColor,baseColor*half3(.9,.93,.96),surfaceSample.wood*exposure*.22);
                float patina=smoothstep(.62,.84,surfaceSample.broad*.68+surfaceSample.relief*.32)*exposure;
                baseColor=lerp(baseColor,baseColor*half3(.91,.85,.77),patina*(surfaceSample.metal+surfaceSample.paint*.45)*.48);
                float pores=(1-smoothstep(.22,.45,surfaceSample.fine))*exposure*(surfaceSample.stone*.12+surfaceSample.soft*.035);
                baseColor*=1-pores;
                half painterLuma=max(dot(surfaceSample.painterColor,half3(.21,.72,.07)),.03);
                baseColor*=lerp(half3(1,1,1),clamp(surfaceSample.painterColor/painterLuma,.75,1.25),_PainterMapWeight*.3);
                SurfaceData surface=(SurfaceData)0;
                surface.albedo=max(baseColor,half3(0,0,0));
                surface.metallic=saturate(_Metallic)*(1-patina*.35);
                if(_SurfaceKind>6.5)surface.metallic=surfaceSample.metal*.55;
                float roughVariation=surfaceSample.wood*.13+surfaceSample.cloth*.08+surfaceSample.metal*.12+surfaceSample.paint*.06
                    +surfaceSample.soft*.09+surfaceSample.stone*.09+surfaceSample.skin*.025;
                surface.smoothness=saturate(_Smoothness+(surfaceSample.relief-.5)*roughVariation*surfaceSample.fade
                    -_Weathering*(surfaceSample.metal*.08+surfaceSample.paint*.05+surfaceSample.wood*.035));
                surface.smoothness=lerp(surface.smoothness,1-surfaceSample.painterRoughness,_PainterMapWeight*.85);
                surface.metallic=lerp(surface.metallic,surfaceSample.painterMetallic,_PainterMapWeight);
                // Painter details do not make porous wood, fabric or mineral surfaces behave like polished glass.
                if(surfaceSample.wood>.5)surface.smoothness=min(surface.smoothness,.22);
                if(surfaceSample.cloth>.5)surface.smoothness=min(surface.smoothness,.20);
                if(surfaceSample.stone>.5)surface.smoothness=min(surface.smoothness,.28);
                surface.occlusion=1-pores*.2;
                surface.normalTS=half3(0,0,1);
                surface.emission=_EmissionColor.rgb;
                surface.alpha=1;
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord=ComputeScreenPos(TransformWorldToHClip(input.positionWS));
                #else
                    float4 shadowCoord=TransformWorldToShadowCoord(input.positionWS);
                #endif
                InputData data=(InputData)0;
                data.positionWS=input.positionWS;data.positionCS=input.positionCS;
                data.normalWS=normal;data.viewDirectionWS=GetWorldSpaceNormalizeViewDir(input.positionWS);
                data.shadowCoord=shadowCoord;data.bakedGI=SampleSH(normal);
                data.vertexLighting=VertexLighting(input.positionWS,geometricNormal);
                data.shadowMask=half4(1,1,1,1);
                data.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(input.positionCS);
                half4 lit=UniversalFragmentPBR(data,surface);
                return half4(MixFog(lit.rgb,input.fog),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;float3 _LightPosition;
            struct ShadowOutput {float4 positionCS:SV_POSITION;UNITY_VERTEX_OUTPUT_STEREO};
            ShadowOutput ShadowVert(Attributes input)
            {
                ShadowOutput output=(ShadowOutput)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 world=TransformObjectToWorld(input.positionOS.xyz);
                float3 normal=TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 direction=normalize(_LightPosition-world);
                #else
                    float3 direction=_LightDirection;
                #endif
                output.positionCS=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world,normal,direction)));
                return output;
            }
            half4 ShadowFrag():SV_Target{return 0;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" }
            ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ModelVert
            #pragma fragment NormalFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 NormalFrag(Varyings input,FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 normal=normalize(input.normalWS)*IS_FRONT_VFACE(face,1,-1);
                normal=SurfaceNormal(input,normal,ReadSurface(input));
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct=PackNormalOctQuadEncode(normal);
                    return half4(PackFloat2To888(saturate(oct*.5+.5)),0);
                #else
                    return half4(normal,0);
                #endif
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" }
            ZWrite On ZTest LEqual ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ModelVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            half4 DepthFrag():SV_Target{return 0;}
            ENDHLSL
        }
    }
    Fallback Off
}
