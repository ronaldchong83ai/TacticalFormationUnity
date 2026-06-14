// AnimeToon.shader
// Cel-shaded anime toon shader with rim lighting, posterization bands,
// outline support (rendered via a second pass), and emission for glow effects.
// Ported from the Godot V2 anime_toon.gdshader reference implementation.
Shader "TacticalFormation/AnimeToon"
{
    Properties
    {
        _Albedo        ("Albedo Color",       Color)  = (1, 1, 1, 1)
        _ShadeBands    ("Shade Bands",        Range(2, 5)) = 3
        _RimStrength   ("Rim Strength",       Range(0, 2)) = 0.8
        _RimColor      ("Rim Color",          Color)  = (0.8, 0.9, 1.0, 1.0)
        _OutlineWidth  ("Outline Width",      Range(0, 0.1)) = 0.015
        _OutlineColor  ("Outline Color",      Color)  = (0.05, 0.05, 0.05, 1)
        _EmissionStrength("Emission Strength",Range(0, 3)) = 0.0
        _EmissionColor ("Emission Color",     Color)  = (0, 0, 0, 1)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        // ── Pass 1: Outline (back-face extrusion) ────────────────────────────
        Pass
        {
            Name "Outline"
            Cull Front
            ZWrite On

            CGPROGRAM
            #pragma vertex vert_outline
            #pragma fragment frag_outline
            #include "UnityCG.cginc"

            float4 _OutlineColor;
            float  _OutlineWidth;

            struct appdata_o
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f_o
            {
                float4 pos : SV_POSITION;
            };

            v2f_o vert_outline(appdata_o v)
            {
                v2f_o o;
                float3 norm = normalize(v.normal);
                float4 wPos = mul(unity_ObjectToWorld, v.vertex);
                wPos.xyz += norm * _OutlineWidth;
                o.pos = mul(UNITY_MATRIX_VP, wPos);
                return o;
            }

            fixed4 frag_outline(v2f_o i) : SV_Target
            {
                return _OutlineColor;
            }
            ENDCG
        }

        // ── Pass 2: Cel-shaded surface ────────────────────────────────────────
        Pass
        {
            Name "CelShade"
            Cull Back
            ZWrite On
            Lighting Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Albedo;
            int    _ShadeBands;
            float  _RimStrength;
            fixed4 _RimColor;
            float  _EmissionStrength;
            fixed4 _EmissionColor;

            struct appdata
            {
                float4 vertex  : POSITION;
                float3 normal  : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos    : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 viewDir: TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.pos     = UnityObjectToClipPos(v.vertex);
                // World-space normal and view direction for lighting
                o.normal  = normalize(mul((float3x3)unity_ObjectToWorld, v.normal));
                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.viewDir = normalize(_WorldSpaceCameraPos.xyz - worldPos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 N = normalize(i.normal);
                float3 V = normalize(i.viewDir);

                // Fixed directional light direction (matches Godot V2 reference)
                float3 L = normalize(float3(1.0, 2.0, 1.0));

                // Cel-shading: posterise NdotL
                float NdotL = saturate(dot(N, L));
                float bands = float(_ShadeBands);
                float cel   = floor(NdotL * bands) / bands;
                float shade = lerp(0.35, 1.0, cel);

                float3 color = _Albedo.rgb * shade;

                // Rim lighting
                float rim = 1.0 - saturate(dot(N, V));
                rim = pow(rim, 3.0) * _RimStrength;
                color += _RimColor.rgb * rim;

                // Emission (for selection glow / buffs)
                color += _EmissionColor.rgb * _EmissionStrength;

                return fixed4(color, _Albedo.a);
            }
            ENDCG
        }
    }

    FallBack "Diffuse"
}
