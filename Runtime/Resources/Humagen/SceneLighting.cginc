// Lights of one pass. The pass defines CHARACTER_UNIVERSAL,
// CHARACTER_UNIVERSAL_SHADOW, CHARACTER_DEPTH, CHARACTER_FORWARD_BASE,
// CHARACTER_FORWARD_ADD or CHARACTER_BUILTIN_SHADOW before including it.

float3 SceneColor(float3 color)
{
    #if defined(UNITY_COLORSPACE_GAMMA)
        color = GammaToLinearSpace(color);
    #endif
    return color;
}

// Light probes (or ambient light) as L2 spherical harmonics, in linear space.
float3 SceneProbeLight(float3 n)
{
    float4 v = float4(n,1);
    return max(0,SHEvalLinearL0L1(v)+SHEvalLinearL2(v));
}

// The object's reflection probe or the sky, blurred by roughness.
float3 SceneProbeReflection(float3 r, float gloss)
{
    float rough = 1-saturate(gloss);
    float4 sample = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0,r,rough*(1.7-.7*rough)*6);
    return SceneColor(DecodeHDR(sample,unity_SpecCube0_HDR));
}

#if defined(CHARACTER_UNIVERSAL)
// Universal Render Pipeline forward lights. Declared here by name, so the
// shader compiles without the URP package in a Built-in project.
#if defined(SHADER_API_MOBILE) || (defined(SHADER_API_GLCORE) && !defined(SHADER_API_SWITCH)) || defined(SHADER_API_GLES3) || defined(SHADER_API_WEBGPU)
    #define CHARACTER_VISIBLE_LIGHTS 32
#else
    #define CHARACTER_VISIBLE_LIGHTS 256
#endif
float4 _MainLightPosition;
float4 _MainLightColor;
float4 _AdditionalLightsCount;
float4 _AdditionalLightsPosition[CHARACTER_VISIBLE_LIGHTS];
float4 _AdditionalLightsColor[CHARACTER_VISIBLE_LIGHTS];
float4 _AdditionalLightsAttenuation[CHARACTER_VISIBLE_LIGHTS];
float4 _AdditionalLightsSpotDir[CHARACTER_VISIBLE_LIGHTS];
float4 unity_LightData;
float4 unity_LightIndices[2];

#if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
Texture2D _MainLightShadowmapTexture;
SamplerComparisonState sampler_LinearClampCompare;
float4x4 _MainLightWorldToShadow[5];
float4 _CascadeShadowSplitSpheres0, _CascadeShadowSplitSpheres1;
float4 _CascadeShadowSplitSpheres2, _CascadeShadowSplitSpheres3;
float4 _CascadeShadowSplitSphereRadii;
float4 _MainLightShadowParams; // strength, soft, fade scale, fade bias

float SceneShadow(float3 world)
{
    int cascade = 0;
    #if defined(_MAIN_LIGHT_SHADOWS_CASCADE)
        float3 a = world-_CascadeShadowSplitSpheres0.xyz, b = world-_CascadeShadowSplitSpheres1.xyz;
        float3 c = world-_CascadeShadowSplitSpheres2.xyz, d = world-_CascadeShadowSplitSpheres3.xyz;
        float4 inside = float4(float4(dot(a,a),dot(b,b),dot(c,c),dot(d,d)) < _CascadeShadowSplitSphereRadii);
        inside.yzw = saturate(inside.yzw-inside.xyz);
        cascade = (int)(4-dot(inside,float4(4,3,2,1)));
    #endif
    float3 coord = mul(_MainLightWorldToShadow[cascade],float4(world,1)).xyz;
    float shadow = _MainLightShadowmapTexture.SampleCmpLevelZero(sampler_LinearClampCompare,coord.xy,coord.z);
    shadow = coord.z<=0 || coord.z>=1 ? 1 : lerp(1,shadow,_MainLightShadowParams.x);
    float3 ray = world-_WorldSpaceCameraPos;
    return lerp(shadow,1,saturate(dot(ray,ray)*_MainLightShadowParams.z+_MainLightShadowParams.w));
}
#else
float SceneShadow(float3 world) { return 1; }
#endif

void SceneVertexLight(float3 world)
{
    SceneKeyDirection = _MainLightPosition.xyz;
    StudioKey = _MainLightColor.rgb*UNITY_PI;
}

void ScenePixelLight(float3 world)
{
    if(StudioPreset())return;
    SceneVertexLight(world);
    StudioKey *= SceneShadow(world);
}

Varying SceneVertex(Varying o, Input v) { return o; }

// Additional lights. Forward lists up to eight per object. Forward+ has no
// per-object list: visit every visible light (directional ones first)
// instead of URP's clustered iteration.
#if defined(_CLUSTER_LIGHT_LOOP)
    #define CHARACTER_ADDITIONAL_LIGHTS
    float4 _FPParams0; // z: local lights, w: additional directional lights
    uint SceneLightCount() { return min((uint)_FPParams0.z+(uint)_FPParams0.w,(uint)CHARACTER_VISIBLE_LIGHTS); }
    int SceneLightIndex(uint i) { return (int)i; }
#elif defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
    #define CHARACTER_ADDITIONAL_LIGHTS
    uint SceneLightCount() { return (uint)min(_AdditionalLightsCount.x,unity_LightData.y); }
    int SceneLightIndex(uint i) { return (int)unity_LightIndices[i/4][i%4]; }
#endif

#if defined(CHARACTER_ADDITIONAL_LIGHTS)
float3 SceneLight(uint i, float3 world, out float3 direction)
{
    int index = SceneLightIndex(i);
    float4 position = _AdditionalLightsPosition[index];
    float4 attenuation = _AdditionalLightsAttenuation[index];
    float3 v = position.xyz-world*position.w;
    float distance2 = max(dot(v,v),6.1e-5);
    direction = v*rsqrt(distance2);
    float range = distance2*attenuation.x;
    float smooth = saturate(1-range*range);
    float cone = saturate(dot(_AdditionalLightsSpotDir[index].xyz,direction)*attenuation.z+attenuation.w);
    return _AdditionalLightsColor[index].rgb*(smooth*smooth/distance2)*cone*cone;
}
#endif

float3 SceneAmbient(float3 n)
{
    float3 light = SceneProbeLight(n);
    #if defined(CHARACTER_ADDITIONAL_LIGHTS)
        uint count = SceneLightCount();
        for(uint i=0;i<count;i++){
            float3 direction;
            float3 color = SceneLight(i,ScenePosition,direction);
            light += color*saturate(dot(n,direction));
        }
    #endif
    return light;
}

float3 SceneReflection(float3 r, float gloss)
{
    float3 light = SceneProbeReflection(r,gloss);
    #if defined(CHARACTER_ADDITIONAL_LIGHTS)
        float power = exp2(2+10*saturate(gloss))*.25;
        uint count = SceneLightCount();
        for(uint i=0;i<count;i++){
            float3 direction;
            float3 color = SceneLight(i,ScenePosition,direction);
            light += color*pow(saturate(dot(r,direction)),power)*(power+2)*.5;
        }
    #endif
    return light;
}

#elif defined(CHARACTER_FORWARD_BASE) || defined(CHARACTER_FORWARD_ADD)
// Built-in forward rendering: the base pass adds the main directional light,
// probes and ambient light; each additional pixel light adds one more pass.
#include "UnityLightingCommon.cginc"
#include "AutoLight.cginc"

// Light falloff and cookie. Level zero lookups work in both stages.
float SceneFalloff(float3 world)
{
    #if defined(POINT)
        float3 c = mul(unity_WorldToLight,float4(world,1)).xyz;
        return tex2Dlod(_LightTexture0,float4(dot(c,c).xx,0,0)).r;
    #elif defined(SPOT)
        float4 c = mul(unity_WorldToLight,float4(world,1));
        return (c.z>0)*tex2Dlod(_LightTexture0,float4(c.xy/c.w+.5,0,0)).w*
            tex2Dlod(_LightTextureB0,float4(dot(c.xyz,c.xyz).xx,0,0)).r;
    #elif defined(POINT_COOKIE)
        float3 c = mul(unity_WorldToLight,float4(world,1)).xyz;
        return tex2Dlod(_LightTextureB0,float4(dot(c,c).xx,0,0)).r*texCUBElod(_LightTexture0,float4(c,0)).w;
    #elif defined(DIRECTIONAL_COOKIE)
        float2 c = mul(unity_WorldToLight,float4(world,1)).xy;
        return tex2Dlod(_LightTexture0,float4(c,0,0)).w;
    #else
        return 1;
    #endif
}

void SceneVertexLight(float3 world)
{
    float3 v = _WorldSpaceLightPos0.xyz-world*_WorldSpaceLightPos0.w;
    SceneKeyDirection = v*rsqrt(max(1e-8,dot(v,v)));
    StudioKey = SceneColor(_LightColor0.rgb)*(UNITY_PI*SceneFalloff(world));
}

void ScenePixelLight(float3 world)
{
    #if defined(CHARACTER_FORWARD_ADD)
        if(StudioPreset())discard;
    #else
        if(StudioPreset())return;
    #endif
    SceneVertexLight(world);
    StudioKey *= UnityComputeForwardShadows(0,world,ComputeScreenPos(UnityWorldToClipPos(world)));
}

Varying SceneVertex(Varying o, Input v) { return o; }

#if defined(CHARACTER_FORWARD_ADD)
float3 SceneAmbient(float3 n) { return 0; }
float3 SceneReflection(float3 r, float gloss) { return 0; }
#else
float3 SceneAmbient(float3 n) { return SceneProbeLight(n); }
float3 SceneReflection(float3 r, float gloss) { return SceneProbeReflection(r,gloss); }
#endif

#else
// Shadow casters and depth: geometry and hair coverage only.
void SceneVertexLight(float3 world) {}
void ScenePixelLight(float3 world) {}
float3 SceneAmbient(float3 n) { return 0; }
float3 SceneReflection(float3 r, float gloss) { return 0; }

#if defined(CHARACTER_UNIVERSAL_SHADOW)
float4 _ShadowBias;
float3 _LightDirection;
float3 _LightPosition;
#endif

// Offset the material's vertex output toward the light.
Varying SceneVertex(Varying o, Input v)
{
    float3 n = UnityObjectToWorldNormal(v.normal);
    float3 p = o.world;
    // A culled strip is already collapsed.
    bool culled = all(o.clip==float4(0,0,0,1));
    #if defined(CHARACTER_UNIVERSAL_SHADOW)
        #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
            float3 l = normalize(_LightPosition-p);
        #else
            float3 l = _LightDirection;
        #endif
        p += l*_ShadowBias.x+n*((1-saturate(dot(l,n)))*_ShadowBias.y);
        float4 clip = UnityWorldToClipPos(p);
        #if !defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
            #if defined(UNITY_REVERSED_Z)
                clip.z = min(clip.z,clip.w*UNITY_NEAR_CLIP_VALUE);
            #else
                clip.z = max(clip.z,clip.w*UNITY_NEAR_CLIP_VALUE);
            #endif
        #endif
        o.clip = culled ? o.clip : clip;
    #elif defined(CHARACTER_BUILTIN_SHADOW)
        float3 l = normalize(UnityWorldSpaceLightDir(p));
        float c = dot(n,l);
        p -= n*(unity_LightShadowBias.z*sqrt(saturate(1-c*c)));
        o.clip = culled ? o.clip : UnityApplyLinearShadowBias(UnityWorldToClipPos(p));
    #endif
    return o;
}

// Run the material for its hair coverage test and discard the colour.
float4 shadowFrag(Varying i, float face:VFACE):SV_Target
{
    frag(i,face);
    #if defined(CHARACTER_BUILTIN_SHADOW) && defined(SHADOWS_CUBE) && !defined(SHADOWS_CUBE_IN_DEPTH_TEX)
        return UnityEncodeCubeShadowDepth((length(i.world-_LightPositionRange.xyz)+unity_LightShadowBias.x)*_LightPositionRange.w);
    #else
        return 0;
    #endif
}
#endif
