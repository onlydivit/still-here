Shader "Still Here/Damp Interior"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Surface", 2D) = "white" {}
        _Glossiness ("Dry smoothness", Range(0,1)) = 0.24
        _Paper ("Wallpaper", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex;
        fixed4 _Color;
        half _Glossiness;
        half _Paper;
        struct Input { float2 uv_MainTex; float3 worldPos; float3 worldNormal; };

        float hash(float2 cell)
        {
            float3 p = frac(cell.xyx * .1031);
            p += dot(p, p.yzx + 33.33);
            return frac((p.x + p.y) * p.z);
        }

        float noise(float2 uv)
        {
            float2 cell = floor(uv);
            float2 blend = smoothstep(0, 1, frac(uv));
            return lerp(lerp(hash(cell), hash(cell + float2(1,0)), blend.x),
                        lerp(hash(cell + float2(0,1)), hash(cell + 1), blend.x), blend.y);
        }

        void surf(Input i, inout SurfaceOutputStandard o)
        {
            float3 p = i.worldPos;
            float2 wall = float2(p.x + p.z, p.y);
            float pooling = noise(p.xz * 1.3) + .24 * noise(p.xz * 4.7);
            float streaks = noise(wall * float2(4.5, .75)) + .24 * noise(wall * float2(17, 1.8));
            half wet = smoothstep(.57, .82, lerp(streaks, pooling, abs(i.worldNormal.y)));
            float horizontal = abs(i.worldNormal.y);
            float2 uv = lerp(wall * float2(.82, .70), p.xz * float2(.9, .43), horizontal);
            half3 base = tex2D(_MainTex, uv).rgb;
            // The ceiling shares the plaster material with the upper walls.
            half ceiling = _Paper * smoothstep(.65, .9, horizontal);
            base = lerp(base, half3(.39,.38,.34) * (.75 + .25 * pooling), ceiling);
            o.Albedo = base * _Color.rgb * lerp(1, .79, wet);
            o.Smoothness = lerp(.15, lerp(.47,.25,_Paper), wet);
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
