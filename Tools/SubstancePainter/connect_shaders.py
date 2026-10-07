from pathlib import Path

ROOT=Path(__file__).resolve().parents[2]
ART=ROOT/'Assets/MaydayIslands/Art'

def edit(name, replacements):
    path=ART/name
    text=path.read_text(encoding='utf-8-sig')
    for before,after in replacements:
        text=text.replace(before,after,1)
    path.write_text(text,encoding='utf-8')

edit('ModeledSurface.shader',[
('        _Metallic("Metallic",Range(0,1))=0', '''        _PainterColorMap("Painter base color",2D)="gray" {}
        _PainterSurfaceMap("Painter metallic / roughness / height",2D)="gray" {}
        _PainterNormalMap("Painter normal",2D)="bump" {}
        _PainterMapWeight("Painter contribution",Range(0,1))=0
        _Metallic("Metallic",Range(0,1))=0'''),
('            float _DetailStrength, _Relief, _Weathering, _UseVertexColor, _Cull;', '            float _DetailStrength, _Relief, _Weathering, _UseVertexColor, _Cull, _PainterMapWeight;'),
('        struct Attributes', '''        TEXTURE2D(_PainterColorMap); SAMPLER(sampler_PainterColorMap);
        TEXTURE2D(_PainterSurfaceMap); SAMPLER(sampler_PainterSurfaceMap);
        TEXTURE2D(_PainterNormalMap); SAMPLER(sampler_PainterNormalMap);

        struct Attributes'''),
('            float relief;', '''            half3 painterColor;
            half painterRoughness;
            half painterMetallic;
            float relief;'''),
('            s.broad=lerp(SurfaceNoise(p*.42)', '''            s.painterColor=half3(1,1,1);s.painterRoughness=1-_Smoothness;s.painterMetallic=_Metallic;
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
            s.broad=lerp(SurfaceNoise(p*.42)'''),
('            return normalize(normal-sign(determinant)*(ddx(height)*r1+ddy(height)*r2)/max(abs(determinant),.00001));', '''            half3 bumped=normalize(normal-sign(determinant)*(ddx(height)*r1+ddy(height)*r2)/max(abs(determinant),.00001));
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
            return bumped;'''),
('                SurfaceData surface=(SurfaceData)0;', '''                half painterLuma=max(dot(surfaceSample.painterColor,half3(.21,.72,.07)),.03);
                baseColor*=lerp(half3(1,1,1),clamp(surfaceSample.painterColor/painterLuma,.75,1.25),_PainterMapWeight*.3);
                SurfaceData surface=(SurfaceData)0;'''),
('                surface.occlusion=1-pores*.2;', '''                surface.smoothness=lerp(surface.smoothness,1-surfaceSample.painterRoughness,_PainterMapWeight*.85);
                surface.metallic=lerp(surface.metallic,surfaceSample.painterMetallic,_PainterMapWeight);
                surface.occlusion=1-pores*.2;''')])

edit('TreeLeafSurface.shader',[
('        _BarkScale("Bark tiling per metre",Float)=.65', '''        _PainterBarkColor("Painter bark base color",2D)="gray" {}
        _PainterLeafColor("Painter leaf base color",2D)="gray" {}
        _PainterMapWeight("Painter contribution",Range(0,1))=0
        _BarkScale("Bark tiling per metre",Float)=.65'''),
('        float _Cull,_BarkScale,_BarkRelief,_LeafRelief,_BarkSmoothness,_LeafSmoothness,_Transmission;', '        float _Cull,_BarkScale,_BarkRelief,_LeafRelief,_BarkSmoothness,_LeafSmoothness,_Transmission,_PainterMapWeight;'),
('        ENDHLSL', '''        TEXTURE2D(_PainterBarkColor);SAMPLER(sampler_PainterBarkColor);
        TEXTURE2D(_PainterLeafColor);SAMPLER(sampler_PainterLeafColor);
        ENDHLSL'''),
('                    height=(detail.g-.4)*_LeafRelief*fade;', '''                    half3 painterColor=SAMPLE_TEXTURE2D(_PainterLeafColor,sampler_PainterLeafColor,i.uv).rgb;
                    albedo*=lerp(half3(1,1,1),clamp(painterColor/max(dot(painterColor,half3(.21,.72,.07)),.03),.8,1.2),_PainterMapWeight*.25);
                    height=(detail.g-.4)*_LeafRelief*fade;'''),
('                    height=(detail.r-.4)*_BarkRelief*fade;', '''                    half3 painterColor=SAMPLE_TEXTURE2D(_PainterBarkColor,sampler_PainterBarkColor,p.zy).rgb*blend.x
                        +SAMPLE_TEXTURE2D(_PainterBarkColor,sampler_PainterBarkColor,p.xz).rgb*blend.y
                        +SAMPLE_TEXTURE2D(_PainterBarkColor,sampler_PainterBarkColor,p.xy).rgb*blend.z;
                    albedo*=lerp(half3(1,1,1),clamp(painterColor/max(dot(painterColor,half3(.21,.72,.07)),.03),.8,1.2),_PainterMapWeight*.3);
                    height=(detail.r-.4)*_BarkRelief*fade;'''),
('                // Derivative bump supports', '''                half painterRoughness=leaf>.5?detail.b:detail.a;
                smoothness=lerp(smoothness,saturate(1-painterRoughness),_PainterMapWeight*.85);
                // Derivative bump supports''')])

edit('EnvironmentVertexColor.shader',[
('        _PatternScale("Pattern scale",Float)=.22', '''        _PainterRoughnessMap("Painter terrain roughness",2D)="gray" {}
        _PainterMapWeight("Painter contribution",Range(0,1))=0
        _PatternScale("Pattern scale",Float)=.22'''),
('        float _PatternScale, _BlendSoftness, _ShoreWidth, _RockRelief, _SandRelief, _GrassRelief;', '        float _PatternScale, _BlendSoftness, _ShoreWidth, _RockRelief, _SandRelief, _GrassRelief, _PainterMapWeight;'),
('        TEXTURE2D(_SurfacePatterns);SAMPLER(sampler_SurfacePatterns);', '''        TEXTURE2D(_SurfacePatterns);SAMPLER(sampler_SurfacePatterns);
        TEXTURE2D(_PainterRoughnessMap);SAMPLER(sampler_PainterRoughnessMap);'''),
('                surface.occlusion=lerp(lerp(1,', '''                if(_PainterMapWeight>.001)
                {
                    half4 roughness=SAMPLE_TEXTURE2D(_PainterRoughnessMap,sampler_PainterRoughnessMap,uv.yz)*blend.x
                        +SAMPLE_TEXTURE2D(_PainterRoughnessMap,sampler_PainterRoughnessMap,uv.xz)*blend.y
                        +SAMPLE_TEXTURE2D(_PainterRoughnessMap,sampler_PainterRoughnessMap,uv.xy)*blend.z;
                    surface.smoothness=lerp(surface.smoothness,saturate(1-dot(roughness,weights)+wet*.22),_PainterMapWeight*.8);
                }
                surface.occlusion=lerp(lerp(1,''')])
