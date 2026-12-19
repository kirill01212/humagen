Shader "Humagen/Studio Backdrop"
{
    HLSLINCLUDE
        #include "UnityCG.cginc"
        float4 _Centres;
        float _Selected, _Group;
        struct Varying { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; float3 ray:TEXCOORD1; };
        Varying vert(float4 vertex : POSITION)
        {
            Varying o;
            o.clip = float4(vertex.xy, .5, 1);
            o.uv = .5 + .5 * vertex.xy;
            float3 view = float3(vertex.x / UNITY_MATRIX_P._m00, vertex.y / abs(UNITY_MATRIX_P._m11), -1);
            o.ray = mul((float3x3)UNITY_MATRIX_I_V, view);
            #if UNITY_UV_STARTS_AT_TOP
                if (_ProjectionParams.x < 0) o.clip.y = -o.clip.y;
            #endif
            return o;
        }
        float ellipse(float2 d, float2 r) { d /= r; return exp(-dot(d,d)); }
        float4 frag(Varying i) : SV_Target
        {
            float2 q = i.uv - float2(.43, .65);
            float3 color = lerp(float3(.78,.79,.79), float3(.948,.945,.922), saturate(1.05 - 1.25*dot(q,q)));
            color -= float3(.055,.046,.036)*ellipse(q-float2(0,-.36),float2(1.3,.19));
            float2 floorPos = _WorldSpaceCameraPos.xz - i.ray.xz * _WorldSpaceCameraPos.y / min(-.0001,i.ray.y);
            for (int k=0;k<4;k++)
            {
                if (_Group < .5 && abs(k-_Selected) > .1) continue;
                float2 d = floorPos - float2(_Centres[k],0);
                float shadow = .16*ellipse(d+float2(.085,.09),float2(.39,.29));
                shadow += .12*ellipse(d,float2(.22,.13));
                shadow += .37*ellipse(float2(abs(d.x)-.115,d.y-.04),float2(.068,.145));
                color *= 1-shadow;
            }
            #ifndef UNITY_COLORSPACE_GAMMA
                color = GammaToLinearSpace(color);
            #endif
            return float4(color,1);
        }
    ENDHLSL
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Universal"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite Off Cull Off ZTest Always
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Opaque" }
        Pass
        {
            Name "BuiltIn"
            ZWrite Off Cull Off ZTest Always
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
