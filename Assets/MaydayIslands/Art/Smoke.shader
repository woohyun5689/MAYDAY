Shader "Mayday/Smoke"
{
    SubShader
    {
        Tags {"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A {float4 vertex:POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
            struct V {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;float fog:TEXCOORD1;};
            V vert(A i){V o;o.pos=TransformObjectToHClip(i.vertex.xyz);o.uv=i.uv;o.color=i.color;o.fog=ComputeFogFactor(o.pos.z);return o;}
            half4 frag(V i):SV_Target{float d=length((i.uv-.5)*2);float alpha=saturate(1-d*d);alpha=alpha*alpha*i.color.a;return half4(MixFog(i.color.rgb,i.fog),alpha);}
            ENDHLSL
        }
    }
}
