Shader "KelimeZirvesi/Alpine"
{
    Properties
    {
        _MainTex("Artwork", 2D) = "white" {}
        _Kind("Layer", Float) = 0
        _State("Tile state", Float) = 0
        _Lift("Camera height", Float) = 0
        _Veil("Foreground", Float) = 0
        _WriteDepth("Write depth", Float) = 1
        _SafeZone("Safe zone", Vector) = (0,1,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Pass
        {
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite [_WriteDepth]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _Kind, _State, _Lift, _Veil;
                float4 _SafeZone;
            CBUFFER_END
            struct Vertex {float4 positionOS : POSITION; float2 uv : TEXCOORD0;};
            struct Pixel {float4 pos : SV_POSITION; float2 uv : TEXCOORD0;};
            Pixel vert(Vertex v)
            {
                Pixel o;
                o.pos = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }
            half4 frag(Pixel f) : SV_Target
            {
                float2 uv = f.uv;
                if (_Kind < 0.5)
                {
                    half opacity = 1;
                    if (_Veil > .5)
                    {
                        // Local UVs avoid render-target flips between Android and the Editor.
                        uv.y = lerp(_SafeZone.z, _SafeZone.w, uv.y);
                        opacity = 1 - smoothstep(_SafeZone.x-.018, _SafeZone.x+.035, uv.y)
                            + smoothstep(_SafeZone.y-.023, _SafeZone.y+.016, uv.y);
                    }
                    // Keep the snowy bank behind the climber. Reveal more sky as the camera rises.
                    float2 scene = float2(uv.x, uv.y * .86 + .047 + _Lift * .089);
                    half3 sky = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, scene).rgb;
                    float2 xy = uv * float2(9,18) + float2(_Time.y*.11 + .25*sin(_Time.y*.42 + uv.y*5), _Time.y*.53 + _Lift*6);
                    float2 id = floor(xy);
                    float h = frac(52.982 * frac(dot(id,float2(.06711,.00584))));
                    float d = length(frac(xy) - (.14 + .72*float2(h,frac(33.4*h))));
                    half snow = (1-smoothstep(.008,.047,d)) * smoothstep(.2,.9,h) * .62;
                    sky = lerp(sky,half3(1,1,1),snow);
                    sky = lerp(sky,half3(.005,.025,.071),.68*(1-smoothstep(.12,.36,uv.y)));
                    return half4(sky,opacity);
                }
                if (_Kind < 1.5)
                {
                    half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(uv.x, .36 + uv.y*.25));
                    clip(tex.a-.48);
                    return half4(tex.rgb,1);
                }
                // Bevel and inset face share one distance field, including the round corners.
                float2 q=abs(uv-.5)-.315;
                float dist=length(max(q,0))+min(max(q.x,q.y),0)-.175;
                clip(-dist);
                half3 rim=half3(.008,.029,.085);
                half3 edge=half3(.29,.62,.88);
                half3 face=lerp(half3(.022,.084,.19),half3(.053,.20,.35),uv.y);
                if (_State > 2.5)
                {
                    rim=half3(.32,.085,.006); edge=half3(1,.89,.33);
                    face=lerp(half3(1,.45,.018),half3(1,.86,.22),uv.y);
                }
                else if (_State > 1.5)
                {
                    edge=half3(.85,1,1);face=half3(.79,.94,1);
                }
                else
                {
                    if (_State > .5)
                    {
                        edge=half3(.42,1,1);
                        face=lerp(half3(.013,.27,.55),half3(.06,.61,.85),uv.y);
                        face *= 1+.08*sin(_Time.y*3);
                    }
                    float dash = length(float2(max(abs(uv.x-.5)-.14,0),uv.y-.33));
                    face=lerp(face,edge,.84*(1-smoothstep(.022,.051,dash)));
                }
                half3 rgb=lerp(rim,edge*(.5+.5*uv.y),smoothstep(.022,.051,-dist));
                rgb=lerp(rgb,face,smoothstep(.058,.085,-dist));
                rgb+=.15*smoothstep(.74,.91,uv.y)*smoothstep(.02,.09,-dist);
                #ifdef UNITY_COLORSPACE_GAMMA
                rgb=LinearToSRGB(rgb);
                #endif
                return half4(rgb,1);
            }
            ENDHLSL
        }
    }
}