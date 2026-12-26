Shader "KelimeZirvesi/SummitScout"
{
 SubShader
 {
  Tags { "RenderType"="Opaque" }
  Pass
  {
   Cull Back
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
   struct Input { float4 p:POSITION; float3 n:NORMAL; half4 c:COLOR; };
   struct Output { float4 p:SV_POSITION; half3 n:TEXCOORD0; half3 c:COLOR; };
   Output vert(Input v) {
    Output o;
    o.p=TransformObjectToHClip(v.p.xyz);
    o.n=TransformObjectToWorldNormal(v.n);
    o.c=v.c.rgb;
    return o;
   }
   half4 frag(Output i):SV_Target {
    half3 n=normalize(i.n);
    half key=dot(n,half3(-.46,.73,-.5));
    half3 color=i.c*(.76+.18*smoothstep(-.35,-.23,key)+.1*smoothstep(.48,.9,key));
    color+=half3(.17,.115,.06)*smoothstep(.88,1.,key);
    color=lerp(color,half3(.055,.09,.18),.7*(1-smoothstep(.05,.32,abs(n.z))));
    #ifndef UNITY_COLORSPACE_GAMMA
    color=SRGBToLinear(color);
    #endif
    return half4(color,1);
   }
   ENDHLSL
  }
 }
}