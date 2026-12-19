// Character lighting. A global value selects the preset. 0 (default): the
// scene's main and additional lights, shadows, light probes and reflection
// probes. 1: analytic portrait lighting independent of the scene. See
// CharacterLighting.Mode. Directions in the studio are relative to the
// camera, with the key above screen left, a cool fill and a narrow strip
// behind the right.
float _HumagenStudio;

// Key radiance times pi. Scene passes replace it with the light colour,
// including attenuation and, per fragment, its shadow.
static float3 StudioKey = float3(2.60, 2.50, 2.39);
static float3 SceneKeyDirection = float3(0,1,0);
static float3 ScenePosition = 0;

bool StudioPreset() { return _HumagenStudio > .5; }

// Defined per pass in SceneLighting.cginc.
void SceneVertexLight(float3 world);
void ScenePixelLight(float3 world);
float3 SceneAmbient(float3 direction);
float3 SceneReflection(float3 direction, float gloss);

// Called first in the vertex and fragment programs.
void StudioVertex(float3 world)
{
    ScenePosition = world;
    if(!StudioPreset())SceneVertexLight(world);
}

void StudioPixel(float3 world)
{
    ScenePosition = world;
    ScenePixelLight(world);
}

float3 KeyDirection()
{
    float3 key = SceneKeyDirection;
    if(StudioPreset())key = mul(normalize(float3(-.54,.53,.72)), (float3x3)UNITY_MATRIX_V);
    return key;
}

float3 StudioFill(float3 direction)
{
    float3 fill = 0;
    if(StudioPreset()){
        float3 d = mul((float3x3)UNITY_MATRIX_V, direction);
        float high = saturate(.5+.5*d.y);
        float bounce = saturate(.42+.53*d.x+.24*d.z);
        float strip = saturate(dot(d,normalize(float3(.83,.28,-.50))));
        fill = lerp(float3(.17,.155,.15),float3(.32,.36,.42),high)
             + float3(.113,.135,.168)*bounce + float3(.47,.57,.65)*pow(strip,5);
    }
    else fill = SceneAmbient(direction);
    return fill;
}

float3 StudioReflection(float3 direction, float gloss)
{
    float3 reflection = 0;
    if(StudioPreset()){
        float bright = saturate(dot(direction,KeyDirection()));
        float window = pow(bright,lerp(3,23,gloss));
        reflection = StudioFill(direction)+float3(.58,.57,.54)*window;
    }
    else reflection = SceneReflection(direction, gloss);
    return reflection;
}

// Painted catchlights follow the ambient level outside the studio.
float StudioGleam()
{
    float gleam = 1;
    if(!StudioPreset())gleam = saturate(3*dot(SceneAmbient(float3(0,1,0)),float3(.2126,.7152,.0722)));
    return gleam;
}

float3 StudioDiffuse(float3 pigment, float3 n, float cosine)
{
    return GammaToLinearSpace(max(0,pigment))*(StudioFill(n)+StudioKey*(cosine/UNITY_PI));
}

// Accumulate in linear space even for a Gamma project. The studio
// compresses bright reflections, after the two materials meet at the throat.
// Scene lighting stays linear for additive lights and camera tone mapping.
float4 StudioOutput(float4 sampleColor)
{
    float3 color = max(0,sampleColor.rgb);
    if(StudioPreset()){
        float3 peak = max(0,color-.72);
        color = min(.72,color)+.28*peak/(.28+peak);
    }
    #if defined(UNITY_COLORSPACE_GAMMA)
        color = LinearToGammaSpace(color);
    #endif
    return float4(color,sampleColor.a);
}

// Integer mixing keeps the material grain repeatable at negative coordinates.
// Fractional offsets choose different random values at a given lattice site.
float GrainHash(float2 p)
{
    uint2 grid = asuint((int2)floor(16*p+.5));
    uint bits = grid.x*371263111u + grid.y*1942948217u + 987479u;
    bits ^= bits >> 15;
    bits *= 2842520833u;
    bits ^= bits >> 12;
    bits *= 493135427u;
    bits ^= bits >> 16;
    return (bits >> 8)*(1.0/16777216.0);
}

float MaterialNoise(float2 p)
{
    float2 cell = floor(p);
    float2 t = frac(p);
    t = t*t*t*(10+t*(6*t-15));
    float row0 = lerp(GrainHash(cell),GrainHash(cell+float2(1,0)),t.x);
    float row1 = lerp(GrainHash(cell+float2(0,1)),GrainHash(cell+1),t.x);
    return lerp(row0,row1,t.y);
}
