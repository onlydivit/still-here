Shader "Still Here/Rain on Glass"
{
    Properties { _Color ("Pane tint", Color) = (.16,.3,.34,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        fixed4 _Color;
        struct Input { float3 worldPos; };
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            float2 grid = float2(i.worldPos.x + i.worldPos.z, i.worldPos.y) * float2(27, 8);
            float lane = frac(sin(floor(grid.x) * 17.13) * 4275.8);
            grid.y += lane * 5 + _Time.y * (.32 + lane * .65);
            float2 d = frac(grid) - float2(.25 + .5 * lane, .32);
            float2 bead = d * float2(4.3, 9);
            half drop = 1 - smoothstep(.25, 1, dot(bead, bead));
            half trail = (1 - smoothstep(.015, .065, abs(d.x))) * smoothstep(0, .1, d.y)
                       * (1 - smoothstep(.1, .59, d.y));
            o.Normal = normalize(float3(bead * drop * .85, 1));
            o.Albedo = _Color.rgb * (.75 + .42 * drop + .18 * trail);
            o.Smoothness = .68 + .28 * max(drop, trail);
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
