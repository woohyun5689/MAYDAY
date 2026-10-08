Shader "Mayday/Ocean"
{
    Properties
    {
        _BaseColor("Deep water",Color)=(.05,.26,.28,1)
        _ShallowColor("Shallow water",Color)=(.12,.32,.265,1)
        _FoamColor("Shore foam",Color)=(.64,.69,.65,1)
        _WaveStrength("Ripple strength",Range(0,1))=.42
        _FoamWidth("Foam depth",Range(.1,3))=.55
        _DepthRange("Shallow depth range",Range(1,30))=4.5
    }
    SubShader
    {
        // Opaque terrain is already in the depth texture when water is drawn.
        Tags { "RenderType"="Opaque" "Queue"="Transparent-50" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "OceanForward" Tags { "LightMode"="UniversalForward" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            struct A { float4 positionOS:POSITION; float2 stitch:TEXCOORD0; };
            struct V {float4 pos:SV_POSITION;float3 world:TEXCOORD0;float fog:TEXCOORD1;};
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _ShallowColor, _FoamColor;
            float _WaveStrength, _FoamWidth, _DepthRange;
            CBUFFER_END
            float4 _MaydayWave0,_MaydayWave1,_MaydayWave2,_MaydayWake;
            float _MaydayOceanTime;
            float3 OceanWave(float2 p,float4 wave)
            {
                float k=6.2831853/max(wave.w,1),omega=sqrt(9.81*k);
                float phase=k*dot(p,wave.xz)-omega*_MaydayOceanTime;
                return float3(wave.y*sin(phase),wave.y*k*cos(phase)*wave.xz);
            }
            float3 OceanSurface(float2 p)
            {return OceanWave(p,_MaydayWave0)+OceanWave(p,_MaydayWave1)+OceanWave(p,_MaydayWave2);}
            float WaterHash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float WaterNoise(float2 p)
            {
                float2 a=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(WaterHash(a),WaterHash(a+float2(1,0)),f.x),lerp(WaterHash(a+float2(0,1)),WaterHash(a+1),f.x),f.y);
            }
            float WaterHeight(float2 p,float t)
            {return WaterNoise(p*.19+float2(t*.065,-t*.04))+.22*WaterNoise(p*.71+float2(-t*.09,t*.05));}
            V vert(A a)
            {
                V o;o.world=TransformObjectToWorld(a.positionOS.xyz);
                float height=OceanSurface(o.world.xz).x;
                if(dot(a.stitch,a.stitch)>0)
                    height=(OceanSurface(o.world.xz-a.stitch).x+OceanSurface(o.world.xz+a.stitch).x)*.5;
                o.world.y+=height;
                o.pos=TransformWorldToHClip(o.world);o.fog=ComputeFogFactor(o.pos.z);return o;
            }
            half4 frag(V i):SV_Target
            {
                float2 p=i.world.xz;float t=_MaydayOceanTime;
                float dist=distance(_WorldSpaceCameraPos,i.world);float detail=1-smoothstep(100,700,dist);
                float swell=sin(dot(p,float2(.019,.031))+t*.23);
                float wave=WaterHeight(p,t);
                float2 slope=float2(WaterHeight(p+float2(.35,0),t)-wave,WaterHeight(p+float2(0,.35),t)-wave)*2.8;
                slope*=1-smoothstep(65,420,dist);
                float2 surfaceSlope=OceanSurface(p).yz;
                half3 n=normalize(float3(-surfaceSlope.x-slope.x*_WaveStrength,1,-surfaceSlope.y-slope.y*_WaveStrength));
                half3 view=GetWorldSpaceNormalizeViewDir(i.world);
                float2 uv=GetNormalizedScreenSpaceUV(i.pos);float raw=SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    bool hasFloor=raw>.00001;
                #else
                    bool hasFloor=raw<.99999;
                    raw=lerp(UNITY_NEAR_CLIP_VALUE,1,raw);
                #endif
                float3 floorWS=ComputeWorldSpacePosition(uv,raw,UNITY_MATRIX_I_VP);
                // Optical path length softens submerged cliff faces at grazing views.
                float depth=hasFloor?length(i.world-floorWS):1000;
                half shallow=exp2(-depth/max(_DepthRange,.01));
                half3 water=lerp(_BaseColor.rgb,_ShallowColor.rgb,shallow)*(1+(wave-.6)*.14*detail+swell*.015*detail);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord=ComputeScreenPos(TransformWorldToHClip(i.world));
                #else
                    float4 shadowCoord=TransformWorldToShadowCoord(i.world);
                #endif
                Light sun=GetMainLight(shadowCoord);
                half fresnel=.02+.78*pow(1-saturate(dot(n,view)),5);
                half3 reflection=GlossyEnvironmentReflection(reflect(-view,n),i.world,.28,1,uv);
                // The open ocean also reflects the sky when no local reflection probe exists.
                half3 skyReflection=unity_FogColor.rgb*lerp(.5,.85,saturate(reflect(-view,n).y));
                reflection=max(reflection,skyReflection);
                half3 color=water*(SampleSH(half3(0,1,0))*.65+sun.color*.48*lerp(.65,1,sun.shadowAttenuation));
                // The opaque color and depth come from the same pixel: no shore halos from UV distortion.
                half3 absorption=exp(-depth*half3(.48,.19,.13));
                half3 seabed=SampleSceneColor(uv)*absorption;
                float caustic=pow(saturate(sin(p.x*2.1+sin(p.y*1.3+t*.5))+sin(p.y*2.4-t*.7))*.5,5);
                seabed+=_ShallowColor.rgb*caustic*.28;
                color=lerp(color,seabed,exp2(-depth*.36)*.42);
                color=lerp(color,reflection,fresnel);
                half glint=pow(saturate(dot(n,normalize(sun.direction+view))),lerp(80,240,detail));
                color+=sun.color*glint*.38*sun.shadowAttenuation;
                // A smooth wash avoids the repeating sawtooth band from thresholded sine waves.
                float wash=WaterNoise(p*.42+float2(t*.045,-t*.025));
                float width=_FoamWidth*lerp(.65,1.2,wash);
                float shore=1-smoothstep(.015,width,depth);
                float breakup=WaterNoise(p*1.15+float2(-t*.065,t*.04));
                float foam=shore*(.24+.24*breakup);
                // Broad whitecaps and a widening V wake connect hull motion to
                // the water. Wake fades automatically when parked or airborne.
                foam+=smoothstep(.39,.62,OceanSurface(p).x)*(.12+.12*breakup)*detail;
                float2 offset=p-_MaydayWake.xy;
                float2 forward=float2(sin(_MaydayWake.w),cos(_MaydayWake.w));
                float along=-dot(offset,forward),across=abs(dot(offset,float2(forward.y,-forward.x)));
                float trail=exp(-abs(across-(2.6+along*.24))*2)*exp(-max(0,along)*.055);
                foam+=trail*smoothstep(0,3,along)*(1-smoothstep(30,48,along))*_MaydayWake.z*(.35+.25*breakup);
                foam=saturate(foam);
                color=lerp(color,_FoamColor.rgb*(SampleSH(n)+sun.color*.45),foam);
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
    }
}

