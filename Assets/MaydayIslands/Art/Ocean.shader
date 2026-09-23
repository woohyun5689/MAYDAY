Shader "Mayday/Ocean"
{
    Properties { _BaseColor("Deep water",Color)=(0.035,0.36,0.43,1) _ShallowColor("Wave color",Color)=(0.16,0.65,0.64,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 positionOS:POSITION; };
            struct V {float4 pos:SV_POSITION;float3 world:TEXCOORD0;float fog:TEXCOORD1;};
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _ShallowColor;
            CBUFFER_END
            V vert(A a){V o;o.world=TransformObjectToWorld(a.positionOS.xyz);o.pos=TransformWorldToHClip(o.world);o.fog=ComputeFogFactor(o.pos.z);return o;}
            half4 frag(V i):SV_Target
            {
                float2 p=i.world.xz;float t=_Time.y;
                float waves=sin(p.x*.16+t*.7+sin(p.y*.08))*sin(p.y*.22-t*.65);
                float detail=pow(saturate(sin(p.x*.9+p.y*.47+t*1.5)),28)*.09;
                float dist=distance(_WorldSpaceCameraPos,i.world);
                float3 c=lerp(_BaseColor.rgb,_ShallowColor.rgb,.36+waves*.075*saturate(400/max(dist,1))+detail*saturate(1-dist/600));
                return half4(MixFog(c,i.fog),1);
            }
            ENDHLSL
        }
    }
}
