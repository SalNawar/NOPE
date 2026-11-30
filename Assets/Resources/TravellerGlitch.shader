// The traveller's time glitch (TravellerView, MotionKnobs.traveller*): the figure's own sprite cut into
// horizontal slices; each slice slips sideways and drops out on its own turn as _Glitch rises from 0
// (whole) to 1 (gone). The red and blue channels split sideways at the same rate (the figure's own colours, none added).
// _Plain = 1 is the Reduced Motion fade: no slip, no split, one even fade.
// In Resources so a built player carries it; the sprite layers keep their own material until a glitch runs.
Shader "NOPE/Traveller Glitch"
{
    Properties { [PerRendererData] _MainTex("Character", 2D) = "white" {} _Color("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _Color;
            float _Glitch, _Slices, _Shift, _Seed, _Plain;
            struct A { float4 position : POSITION; float2 uv : TEXCOORD0; float4 colour : COLOR; };
            struct V { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float4 colour : COLOR; };
            V vert(A v) { V o; o.position = TransformObjectToHClip(v.position.xyz); o.uv = v.uv; o.colour = v.colour * _Color; return o; }
            float hash(float x) { return frac(sin(x * 127.1 + _Seed * 311.7) * 43758.5453); }
            half4 frag(V v) : SV_Target
            {
                float slice = floor(v.uv.y * _Slices);
                float turn = hash(slice);
                float slip = (hash(slice + 91.0) * 2.0 - 1.0) * _Shift * sin(_Glitch * 3.14159) * (1.0 - _Plain);
                float2 uv = float2(v.uv.x + slip, v.uv.y);
                float split = _Shift * 0.6 * sin(_Glitch * 3.14159) * (1.0 - _Plain);
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                half4 red = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(split, 0.0));
                half4 blue = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv - float2(split, 0.0));
                c = half4(red.r, c.g, blue.b, max(c.a, max(red.a, blue.a))) * v.colour;
                float inside = step(0.0, uv.x) * step(uv.x, 1.0);
                // each slice drops out over half of the glitch, on its own turn (a soft dissolve: no frame changes much); whole at 0, gone at 1
                float keep = lerp(saturate((turn - _Glitch * 1.5 + 0.5) / 0.5), 1.0 - _Glitch, _Plain);
                c.a *= keep * inside;
                return c;
            }
            ENDHLSL
        }
    }
}
