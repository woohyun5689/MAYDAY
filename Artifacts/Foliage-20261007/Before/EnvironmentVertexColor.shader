Shader "Mayday/Environment Vertex Color"
{
    Properties
    {
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull",Float)=2
        _SurfaceDetail("Surface variation",Range(0,1))=.24
        _NormalStrength("Surface grain",Range(0,1))=.22
        _Smoothness("Dry smoothness",Range(0,1))=.19
        _Wetness("Shore wetness",Range(0,1))=.65
        _WaterLevel("Water level",Float)=.09
        _Foliage("Foliage transmission",Range(0,1))=0
        _SurfacePatterns("Sand / Rock / Grass / Bark",2D)="gray" {}
        _PatternScale("Pattern scale",Float)=.22
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Cull [_Cull]
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Cull, _SurfaceDetail, _NormalStrength, _Smoothness, _Wetness, _WaterLevel, _Foliage;
        float _PatternScale;
        CBUFFER_END
        TEXTURE2D(_SurfacePatterns);SAMPLER(sampler_SurfacePatterns);
        float GrainHash(float3 p) { p=frac(p*.1031);p+=dot(p,p.yzx+33.33);return frac((p.x+p.y)*p.z); }
        float Grain(float3 p)
        {
            float3 a=floor(p),f=frac(p);f=f*f*(3-2*f);
            return lerp(lerp(lerp(GrainHash(a),GrainHash(a+float3(1,0,0)),f.x),
                lerp(GrainHash(a+float3(0,1,0)),GrainHash(a+float3(1,1,0)),f.x),f.y),
                lerp(lerp(GrainHash(a+float3(0,0,1)),GrainHash(a+float3(1,0,1)),f.x),
                lerp(GrainHash(a+float3(0,1,1)),GrainHash(a+1),f.x),f.y),f.z);
        }
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode"="UniversalForward" }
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
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; half4 color:COLOR; float4 surface:TEXCOORD1; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1; half4 color:COLOR; half fog:TEXCOORD2; float3 local:TEXCOORD3; half3 vertexLight:TEXCOORD4; float4 surface:TEXCOORD5; };
            Varyings Vert(Attributes v)
            {
                Varyings o;VertexPositionInputs p=GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS=p.positionCS;o.positionWS=p.positionWS;o.normalWS=TransformObjectToWorldNormal(v.normalOS);
                o.color=v.color;o.fog=ComputeFogFactor(p.positionCS.z);o.local=v.positionOS.xyz;o.surface=v.surface;
                o.vertexLight=VertexLighting(p.positionWS,o.normalWS);return o;
            }
            half4 Frag(Varyings i,FRONT_FACE_TYPE frontFace:FRONT_FACE_SEMANTIC):SV_Target
            {
                half3 n=normalize(i.normalWS)*IS_FRONT_VFACE(frontFace,1,-1);
                half green=smoothstep(1.02,1.18,i.color.g/max(i.color.r,.001))*smoothstep(1.1,1.5,i.color.g/max(i.color.b,.001));
                half leaf=green*_Foliage;
                float distanceFade=1-smoothstep(70,260,distance(_WorldSpaceCameraPos,i.positionWS));
                float broad=Grain(i.local*.045),fine=Grain(i.local*5.5);
                float grain=(fine-.5)*distanceFade;
                float3 blend=pow(abs(TransformWorldToObjectDir(n)),4);blend/=max(dot(blend,1),.001);
                float3 uv=i.local*_PatternScale;
                half4 patterns=SAMPLE_TEXTURE2D(_SurfacePatterns,sampler_SurfacePatterns,uv.yz)*blend.x
                    +SAMPLE_TEXTURE2D(_SurfacePatterns,sampler_SurfacePatterns,uv.xz)*blend.y
                    +SAMPLE_TEXTURE2D(_SurfacePatterns,sampler_SurfacePatterns,uv.xy)*blend.z;
                half sand=smoothstep(.07,.2,i.color.r-i.color.b)*smoothstep(.3,.65,i.color.r)*(1-green);
                half4 weights=half4(sand,(1-sand)*(1-green),green,0);
                weights=lerp(weights,half4(0,0,green,1-green),_Foliage);
                float authoredWeight=dot(i.surface.xyz,float3(1,1,1));
                if(authoredWeight>.01&&_Foliage<.5)
                {
                    weights=half4(saturate(i.surface.xyz/authoredWeight),0);
                    // Weathering exposes rock on steep faces without changing the authored coastline.
                    half exposed=(1-smoothstep(.4,.78,n.y))*smoothstep(1.2,5,i.positionWS.y);
                    half eroded=(weights.z*.65+weights.x*.45)*exposed;
                    weights.x*=1-exposed*.45;weights.z*=1-exposed*.65;weights.y+=eroded;
                    sand=weights.x;green=weights.z;
                }
                half relief=dot(patterns,weights);
                half rock=weights.y;
                float strata=Grain(i.local*float3(.15,1.1,.15));
                half wet=(1-smoothstep(_WaterLevel+.05,_WaterLevel+1.5+broad*.5,i.positionWS.y))*_Wetness*(1-_Foliage);
                // Surface-gradient bump changes lighting without changing mesh/collision geometry.
                float3 dx=ddx(i.positionWS),dy=ddy(i.positionWS);
                float3 r1=cross(dy,n),r2=cross(n,dx);float det=dot(dx,r1);
                float reliefScale=dot(weights,half4(.018,.12,.022,.065));
                reliefScale=lerp(reliefScale,.01,leaf);
                float height=((relief-.5)*reliefScale+grain*.02)*_NormalStrength*distanceFade;
                height+=(strata-.5)*rock*.025*_NormalStrength*distanceFade;
                n=normalize(n-sign(det)*(ddx(height)*r1+ddy(height)*r2)/max(abs(det),.00001));
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord=ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                #else
                    float4 shadowCoord=TransformWorldToShadowCoord(i.positionWS);
                #endif
                SurfaceData surface=(SurfaceData)0;
                surface.albedo=i.color.rgb;
                if(authoredWeight>.01&&_Foliage<.5)
                {
                    half pigment=saturate(dot(i.color.rgb,half3(.25,.6,.15))*2.3);
                    half3 beach=lerp(half3(.32,.285,.215),half3(.43,.395,.315),pigment);
                    half3 stone=lerp(half3(.115,.125,.12),half3(.22,.215,.19),pigment);
                    half soil=smoothstep(.58,.78,Grain(i.local*.32));
                    half3 grass=lerp(half3(.09,.145,.052),half3(.14,.13,.08),soil*.4);
                    surface.albedo=beach*weights.x+stone*weights.y+grass*weights.z;
                }
                if(_Foliage>.5)
                {
                    half pigment=saturate(i.color.g*2.3);
                    half3 leaves=lerp(half3(.035,.08,.035),half3(.16,.24,.08),pigment);
                    half3 bark=lerp(half3(.065,.039,.021),half3(.16,.105,.057),saturate(i.color.r*2));
                    surface.albedo=lerp(bark,leaves,green);
                }
                // Broad changes stay subtle; surface detail must not look like painted clouds.
                surface.albedo*=1+(broad-.5)*.10+grain*_SurfaceDetail*.18;
                surface.albedo*=1+(strata-.5)*rock*.22;
                surface.albedo*=lerp(1,lerp(.85,1.08,relief),distanceFade*_SurfaceDetail);
                surface.albedo*=lerp(1,.69,wet);
                surface.smoothness=saturate(_Smoothness+wet*.32+leaf*.09-sand*.04+(relief-.5)*.08);
                surface.occlusion=lerp(1,lerp(.78,1,relief),distanceFade*rock);surface.alpha=1;surface.normalTS=half3(0,0,1);
                Light sun=GetMainLight(shadowCoord);
                half transmission=pow(saturate(dot(-GetWorldSpaceNormalizeViewDir(i.positionWS),sun.direction)),3);
                surface.emission=surface.albedo*sun.color*leaf*.42*transmission*sun.shadowAttenuation;
                InputData data=(InputData)0;
                data.positionWS=i.positionWS;data.positionCS=i.positionCS;data.normalWS=n;
                data.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.positionWS);data.shadowCoord=shadowCoord;
                data.bakedGI=SampleSH(n);data.vertexLighting=i.vertexLight;data.shadowMask=half4(1,1,1,1);
                data.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);
                half4 color=UniversalFragmentPBR(data,surface);
                return half4(MixFog(color.rgb,i.fog),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;float3 _LightPosition;
            float4 ShadowVert(float4 p:POSITION,float3 normal:NORMAL):SV_POSITION
            {
                float3 world=TransformObjectToWorld(p.xyz);float3 worldNormal=TransformObjectToWorldNormal(normal);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 direction=normalize(_LightPosition-world);
                #else
                    float3 direction=_LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world,worldNormal,direction)));
            }
            half4 ShadowFrag():SV_Target {return 0;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex NormalVert
            #pragma fragment NormalFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            struct NormalInput {float4 position:POSITION;float3 normal:NORMAL;};
            struct NormalOutput {float4 position:SV_POSITION;half3 normal:TEXCOORD0;};
            NormalOutput NormalVert(NormalInput i)
            {NormalOutput o;o.position=TransformObjectToHClip(i.position.xyz);o.normal=TransformObjectToWorldNormal(i.normal);return o;}
            half4 NormalFrag(NormalOutput i,FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                half3 n=normalize(i.normal)*IS_FRONT_VFACE(face,1,-1);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct=PackNormalOctQuadEncode(n);return half4(PackFloat2To888(saturate(oct*.5+.5)),0);
                #else
                    return half4(n,0);
                #endif
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            float4 DepthVert(float4 p:POSITION):SV_POSITION {return TransformObjectToHClip(p.xyz);}
            half4 DepthFrag():SV_Target {return 0;}
            ENDHLSL
        }
    }
}
