Shader "Still Here/Night Grade"
{
 SubShader { Cull Off ZWrite Off ZTest Always
 Pass { CGPROGRAM
 #pragma vertex vert_img
 #pragma fragment frag
 #include "UnityCG.cginc"
 sampler2D _MainTex;
 fixed4 frag(v2f_img i):SV_Target {
 float3 c=tex2D(_MainTex,i.uv).rgb;
 float2 p=(i.uv-.5)*1.6;
 float luminance=dot(c,float3(.299,.587,.114));
 c=lerp(luminance.xxx,c,.85)*float3(.98,1.005,1.02);
 return float4(c*(1-saturate(dot(p,p))*.38),1);
 }
 ENDCG } }
}
