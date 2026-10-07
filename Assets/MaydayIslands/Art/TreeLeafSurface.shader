Shader "Mayday/Tree and Leaf Surfaces"
{
    Properties
    {
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull",Float)=0
        _BarkMap("Bark: height / ridges / weather / roughness",2D)="gray" {}
        _LeafMap("Leaf: pigment / height / roughness / transmission",2D)="gray" {}
        _PainterBarkColor("Painter bark base color",2D)="gray" {}
        _PainterLeafColor("Painter leaf base color",2D)="gray" {}
        _PainterMapWeight("Painter contribution",Range(0,1))=0
        _BarkScale("Bark tiling per metre",Float)=.65
        _BarkRelief("Bark relief metres",Range(0,.03))=.006
        _LeafRelief("Leaf vein relief metres",Range(0,.002))=.0006
        _BarkSmoothness("Bark smoothness",Range(0,1))=.08
        _LeafSmoothness("Leaf smoothness",Range(0,1))=.20
        _Transmission("Leaf transmission",Range(0,1))=.35
    }
    SubShader
    {
        Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"}
        Cull [_Cull]
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Cull,_BarkScale,_BarkRelief,_LeafRelief,_BarkSmoothness,_LeafSmoothness,_Transmission,_PainterMapWeight;
        CBUFFER_END
        TEXTURE2D(_BarkMap);SAMPLER(sampler_BarkMap);
        TEXTURE2D(_LeafMap);SAMPLER(sampler_LeafMap);
        TEXTURE2D(_PainterBarkColor);SAMPLER(sampler_PainterBarkColor);
        TEXTURE2D(_PainterLeafColor);SAMPLER(sampler_PainterLeafColor);
        ENDHLSL
        Pass
        {
            Name "Forward" Tags {"LightMode"="UniversalForward"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #define _SPECULAR_SETUP 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Attributes {float4 position:POSITION;float3 normal:NORMAL;half4 color:COLOR;float2 uv:TEXCOORD0;};
            struct Varyings {float4 position:SV_POSITION;float3 world:TEXCOORD0;float3 local:TEXCOORD1;half3 normal:TEXCOORD2;float2 uv:TEXCOORD3;half fog:TEXCOORD4;half3 vertexLight:TEXCOORD5;half4 color:COLOR;};
            Varyings Vert(Attributes v)
            {
                Varyings o;VertexPositionInputs p=GetVertexPositionInputs(v.position.xyz);
                o.position=p.positionCS;o.world=p.positionWS;o.local=v.position.xyz;
                o.normal=TransformObjectToWorldNormal(v.normal);o.uv=v.uv;o.color=v.color;
                o.fog=ComputeFogFactor(p.positionCS.z);o.vertexLight=VertexLighting(p.positionWS,o.normal);return o;
            }
            half4 Frag(Varyings i,FRONT_FACE_TYPE frontFace:FRONT_FACE_SEMANTIC):SV_Target
            {
                half side=IS_FRONT_VFACE(frontFace,1,-1);half3 n=normalize(i.normal)*side;
                half leaf=step(0,i.uv.x)*step(i.color.r*1.12,i.color.g)*step(i.color.b*1.35,i.color.g);
                float fade=1-smoothstep(35,160,distance(_WorldSpaceCameraPos,i.world));
                // Leaf coordinates follow each blade; wood is seamlessly projected without UV seams.
                half4 detail;float height;half3 albedo;half smoothness;half occlusion=1;
                if(leaf>.5)
                {
                    detail=SAMPLE_TEXTURE2D(_LeafMap,sampler_LeafMap,i.uv);
                    half pigment=saturate((i.color.g-.15)*5.2);
                    albedo=lerp(half3(.024,.065,.016),half3(.085,.17,.033),pigment);
                    albedo*=1+(detail.r-.5)*.9;
                    // The waxy top and paler underside respond differently to daylight.
                    albedo=lerp(albedo,albedo*half3(1.1,1.08,1.17),side<0?.38:0);
                    albedo*=lerp(.96,1.035,saturate(i.uv.y));
                    half3 painterColor=SAMPLE_TEXTURE2D(_PainterLeafColor,sampler_PainterLeafColor,i.uv).rgb;
                    albedo*=lerp(half3(1,1,1),clamp(painterColor/max(dot(painterColor,half3(.21,.72,.07)),.03),.8,1.2),_PainterMapWeight*.25);
                    height=(detail.g-.4)*_LeafRelief*fade;
                    smoothness=saturate(_LeafSmoothness+(1-detail.b-.3)*.35-(side<0?.055:0));
                }
                else
                {
                    float3 blend=pow(abs(TransformWorldToObjectDir(n)),4);blend/=max(dot(blend,1),.001);
                    float3 p=i.local*_BarkScale;
                    detail=SAMPLE_TEXTURE2D(_BarkMap,sampler_BarkMap,p.zy)*blend.x
                        +SAMPLE_TEXTURE2D(_BarkMap,sampler_BarkMap,p.xz)*blend.y
                        +SAMPLE_TEXTURE2D(_BarkMap,sampler_BarkMap,p.xy)*blend.z;
                    half pigment=saturate(i.color.r*2.4);
                    albedo=lerp(half3(.062,.042,.026),half3(.15,.112,.073),pigment);
                    albedo*=lerp(.82,1.08,detail.g)*(1+(detail.r-.45)*.28);
                    half weather=smoothstep(.55,.78,detail.b);
                    albedo=lerp(albedo,half3(.14,.145,.105),weather*.24);
                    half3 painterColor=SAMPLE_TEXTURE2D(_PainterBarkColor,sampler_PainterBarkColor,p.zy).rgb*blend.x
                        +SAMPLE_TEXTURE2D(_PainterBarkColor,sampler_PainterBarkColor,p.xz).rgb*blend.y
                        +SAMPLE_TEXTURE2D(_PainterBarkColor,sampler_PainterBarkColor,p.xy).rgb*blend.z;
                    albedo*=lerp(half3(1,1,1),clamp(painterColor/max(dot(painterColor,half3(.21,.72,.07)),.03),.8,1.2),_PainterMapWeight*.3);
                    height=(detail.r-.4)*_BarkRelief*fade;
                    smoothness=saturate(_BarkSmoothness+(1-detail.a-.2)*.18);
                    occlusion=lerp(.82,1,detail.g);
                }
                half painterRoughness=leaf>.5?detail.b:detail.a;
                smoothness=lerp(smoothness,saturate(1-painterRoughness),_PainterMapWeight*.85);
                // Dry bark and thin waxy leaves keep broad highlights even with unusually smooth source maps.
                smoothness=min(smoothness,leaf>.5?.30:.12);
                // Derivative bump supports both curved bark projection and thin leaf blades.
                float3 dx=ddx(i.world),dy=ddy(i.world),r1=cross(dy,n),r2=cross(n,dx);float det=dot(dx,r1);
                float3 gradient=sign(det)*(ddx(height)*r1+ddy(height)*r2)/max(abs(det),.00001);
                gradient/=max(1,length(gradient)*2);n=normalize(n-gradient);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord=ComputeScreenPos(TransformWorldToHClip(i.world));
                #else
                    float4 shadowCoord=TransformWorldToShadowCoord(i.world);
                #endif
                Light sun=GetMainLight(shadowCoord);half3 view=GetWorldSpaceNormalizeViewDir(i.world);
                half phase=pow(saturate(dot(-view,sun.direction)),2);
                half through=saturate(dot(-n,sun.direction))*(.6+.4*phase)*saturate(detail.a);
                SurfaceData surface=(SurfaceData)0;
                surface.albedo=albedo;surface.smoothness=smoothness;surface.occlusion=occlusion;surface.alpha=1;surface.normalTS=half3(0,0,1);
                surface.specular=lerp(half3(.022,.022,.022),half3(.035,.035,.035),leaf);
                surface.emission=half3(0,0,0);
                InputData data=(InputData)0;
                data.positionWS=i.world;data.positionCS=i.position;data.normalWS=n;data.viewDirectionWS=view;
                data.shadowCoord=shadowCoord;data.bakedGI=SampleSH(n);data.vertexLighting=i.vertexLight;data.shadowMask=half4(1,1,1,1);
                data.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.position);
                half4 color=UniversalFragmentPBR(data,surface);
                // Backlighting is a bounded diffuse response, rather than a self-lit emissive surface.
                half3 transmitted=albedo*half3(.9,1,.65)*min(sun.color,half3(1.5,1.5,1.5));
                color.rgb+=transmitted*leaf*through*saturate(_Transmission)*.28
                    *sun.shadowAttenuation*sun.distanceAttenuation*occlusion;
                return half4(MixFog(color.rgb,i.fog),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags {"LightMode"="ShadowCaster"}
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;float3 _LightPosition;
            float4 ShadowVert(float4 p:POSITION,float3 normal:NORMAL):SV_POSITION
            {
                float3 world=TransformObjectToWorld(p.xyz);float3 n=TransformObjectToWorldNormal(normal);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 direction=normalize(_LightPosition-world);
                #else
                    float3 direction=_LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world,n,direction)));
            }
            half4 ShadowFrag():SV_Target{return 0;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags {"LightMode"="DepthNormals"}
            ZWrite On
            HLSLPROGRAM
            #pragma vertex NormalVert
            #pragma fragment NormalFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            struct NormalOutput {float4 position:SV_POSITION;half3 normal:TEXCOORD0;};
            NormalOutput NormalVert(float4 p:POSITION,float3 n:NORMAL)
            {NormalOutput o;o.position=TransformObjectToHClip(p.xyz);o.normal=TransformObjectToWorldNormal(n);return o;}
            half4 NormalFrag(NormalOutput i,FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                half3 n=normalize(i.normal)*IS_FRONT_VFACE(face,1,-1);
                #if defined(_GBUFFER_NORMALS_OCT)
                    return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5)),0);
                #else
                    return half4(n,0);
                #endif
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags {"LightMode"="DepthOnly"}
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            float4 DepthVert(float4 p:POSITION):SV_POSITION{return TransformObjectToHClip(p.xyz);}
            half4 DepthFrag():SV_Target{return 0;}
            ENDHLSL
        }
    }
}
