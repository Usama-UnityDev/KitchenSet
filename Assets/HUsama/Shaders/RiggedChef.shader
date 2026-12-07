Shader "KitchenSet/Rigged Chef"
{
    Properties
    {
        _MainTex ("Face, Hair and Shoes", 2D) = "white" {}
        [NoScaleOffset] [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 2)) = 0.7
        [NoScaleOffset] _MetallicGlossMap ("Metallic (R), Smoothness (A)", 2D) = "black" {}
        _GlossMapScale ("Smoothness Strength", Range(0, 1)) = 0.75

        _JacketColor ("Jacket Color", Color) = (0.92, 0.91, 0.88, 1)
        _ApronColor ("Apron Color", Color) = (0.11, 0.13, 0.16, 1)
        _TrouserColor ("Trouser Color", Color) = (0.26, 0.29, 0.32, 1)
        _HatColor ("Hat Color", Color) = (0.94, 0.93, 0.89, 1)

        [Toggle(_CHEF_OUTFIT)] _CustomizeOutfit ("Customize Outfit", Float) = 0
        _OutfitTexture ("Outfit Texture", 2D) = "white" {}
        _OutfitTint ("Outfit Tint", Color) = (1, 1, 1, 1)
        _OutfitBlend ("Outfit Texture Opacity", Range(0, 1)) = 1
        [Toggle(_CHEF_CAP)] _CustomizeCap ("Customize Cap", Float) = 0
        _CapTexture ("Cap Texture", 2D) = "white" {}
        _CapTint ("Cap Tint", Color) = (1, 1, 1, 1)
        _CapBlend ("Cap Texture Opacity", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0
        #pragma shader_feature_local _CHEF_OUTFIT
        #pragma shader_feature_local _CHEF_CAP

        sampler2D _MainTex;
        sampler2D _BumpMap;
        sampler2D _MetallicGlossMap;
        sampler2D _OutfitTexture;
        sampler2D _CapTexture;
        float4 _OutfitTexture_ST;
        float4 _CapTexture_ST;
        half4 _JacketColor;
        half4 _ApronColor;
        half4 _TrouserColor;
        half4 _HatColor;
        half4 _OutfitTint;
        half4 _CapTint;
        half _OutfitBlend;
        half _CapBlend;
        half _BumpScale;
        half _GlossMapScale;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv2_MainTex;
            fixed4 color : COLOR;
        };

        half JacketButtons(float2 fabricUv)
        {
            float row = clamp(round((1.163 - fabricUv.y) / 0.062), 0, 2);
            float2 offset = float2(abs(fabricUv.x) - lerp(0.046, 0.041, row * 0.5),
                                   fabricUv.y - (1.163 - row * 0.062));
            float distanceToButton = length(offset);
            float edge = clamp(fwidth(distanceToButton), 0.0007, 0.004);
            return 1 - smoothstep(0.008 - edge, 0.008 + edge, distanceToButton);
        }

        void surf(Input input, inout SurfaceOutputStandard output)
        {
            float2 uv = input.uv_MainTex;
            float2 fabricUv = input.uv2_MainTex;

            // The mesh stores outfit coverage, cap coverage, trouser coverage and apron coverage.
            half4 region = input.color;
            half clothCoverage = max(region.r, region.g);
            half jacketCoverage = 1 - saturate(region.b + region.a);
            float2 threads = fabricUv * float2(325, 416);
            half weave = 1 + 0.016 * sin(threads.x) * sin(threads.y) *
                         (1 - smoothstep(0.3, 1.4, max(fwidth(threads.x), fwidth(threads.y))));

            half3 jacket = _JacketColor.rgb * weave;
            half3 outfit = jacket * jacketCoverage +
                           (_TrouserColor.rgb * region.b + _ApronColor.rgb * region.a) * weave;
            half3 cap = _HatColor.rgb * weave;
            #if defined(_CHEF_OUTFIT)
                float2 outfitUv = fabricUv * _OutfitTexture_ST.xy + _OutfitTexture_ST.zw;
                outfit = lerp(outfit, tex2D(_OutfitTexture, outfitUv).rgb, _OutfitBlend) * _OutfitTint.rgb;
            #endif
            #if defined(_CHEF_CAP)
                float2 capUv = fabricUv * _CapTexture_ST.xy + _CapTexture_ST.zw;
                cap = lerp(cap, tex2D(_CapTexture, capUv).rgb, _CapBlend) * _CapTint.rgb;
            #endif
            outfit = lerp(outfit, half3(0.10, 0.115, 0.13), JacketButtons(fabricUv) * jacketCoverage);

            half3 original = tex2D(_MainTex, uv).rgb;
            half4 metallicSmoothness = tex2D(_MetallicGlossMap, uv);
            half3 originalNormal = UnpackScaleNormal(tex2D(_BumpMap, uv), _BumpScale);
            output.Albedo = lerp(lerp(original, outfit, region.r), cap, region.g);
            output.Normal = normalize(lerp(originalNormal, half3(0, 0, 1), clothCoverage));
            output.Metallic = metallicSmoothness.r * (1 - clothCoverage);
            output.Smoothness = lerp(metallicSmoothness.a * _GlossMapScale, 0.22, clothCoverage);
            output.Alpha = 1;
        }
        ENDCG
    }

    FallBack "Standard"
}
