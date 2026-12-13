Shader "Still Here/Weathered Mask"
{
    Properties { _MainTex ("Mask", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex;
        struct Input { float2 uv_MainTex; };
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            float2 uv = i.uv_MainTex;
            float2 socket = float2(abs(uv.x-.5)-.231,uv.y-.75);
            float eye = 1-smoothstep(.69,1.15,length(socket*float2(7.1,12.6)));
            half3 paper = tex2D(_MainTex,uv).rgb;
            paper = lerp(paper,dot(paper,half3(.3,.59,.11)),.34);
            o.Albedo = paper * half3(.78,.75,.68) * (1-.83*eye);
            o.Smoothness = lerp(.07,.69,eye);
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
