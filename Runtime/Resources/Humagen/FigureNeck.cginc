// Both skinned meshes meet at the same bind positions. Project in
// metres so that the pores follow the neck even where the UV atlas ends.
sampler2D _SkinGrain;
float _Freckle;

float3 PoreSpace(float3 bind)
{
    float3 tile=bind*(44+3*_Freckle);
    float3 warp=sin(2.07*tile+1.72*tile.yzx-1.35*tile.zxy+19*_Freckle);
    return tile+.063*warp+14*_Freckle;
}

// Select the most nearly tangent projections using the area of
// each projected triangle. The phase is independent of the camera.
// Return the slope in head space, not the tangent basis of the UV chart.
float4 Pores(float3 coord,out float3 slope)
{
    float3 dx=ddx(coord),dy=ddy(coord);
    float3 area=cross(dx,dy);
    float3 w=area*area;
    w/=max(1e-20,w.x+w.y+w.z);
    w=max(0,w*w-.008);
    w/=max(.0001,w.x+w.y+w.z);
    dx*=.515; dy*=.515;
    float4 side=0,top=0,front=0;
    UNITY_BRANCH if(w.x>0)side=tex2Dgrad(_SkinGrain,coord.zy+.39,dx.zy,dy.zy);
    UNITY_BRANCH if(w.y>0)top=tex2Dgrad(_SkinGrain,coord.xz+1.72,dx.xz,dy.xz);
    UNITY_BRANCH if(w.z>0)front=tex2Dgrad(_SkinGrain,coord.xy,dx.xy,dy.xy);
    slope=float3((front.r-.5)*w.z+(top.r-.5)*w.y,
                 (front.g-.5)*w.z+(side.g-.5)*w.x,
                 (side.r-.5)*w.x+(top.g-.5)*w.y);
    return side*w.x+top*w.y+front*w.z;
}

// Integrate max(0,n.l) over an angular box around the terminator.
// Red diffuses furthest. Integrating first keeps the narrowest lobe
// continuous between texels, even when the sun moves below the cheek.
float3 DiffuseProfile(float cosine)
{
    float3 width=float3(.29,.132,.081);
    float3 u=saturate(.5+.5*cosine/width);
    return width*u*u+max(0,cosine-width);
}

// Normalized Blinn lobes. Add the variance of unresolved pores to
// the narrow lobe at distance, retaining its integrated energy.
float SkinReflection(float3 n,float3 view,float3 sun,float polish,float resolved)
{
    float3 h=view+sun;
    h*=rsqrt(max(1e-6,dot(h,h)));
    float ndh=saturate(dot(n,h));
    float width=lerp(.075,.014,polish)+.036*(1-resolved);
    float power=2/width-2;
    float broad=ndh*ndh;
    broad*=broad;
    broad*=broad;
    broad*=broad;
    float lobe=.66*(power+2)*pow(ndh,power)+.34*18*broad;
    float f=1-saturate(dot(h,view));
    float fresnel=.028+.972*f*f*f*f*f;
    return lobe*(1/(8*UNITY_PI))*fresnel*saturate(dot(n,sun));
}

// Ambient occlusion from the jaw is strongest beneath the chin. It
// follows the rest surface, without a horizontal stain across the nape.
float JawShelter(float3 p)
{
    float front=smoothstep(-.006,.042,p.z);
    return front*smoothstep(1.471,1.561,p.y)*smoothstep(1.615,1.565,p.y)
         * (1-.52*smoothstep(.021,.059,abs(p.x)));
}

float NeckShade(float3 p)
{
    return 1-.086*JawShelter(p);
}

// Shared for the trunk, both sides of the HM08 joint and the underside
// of the jaw. Normal-map gradients live in the same bind chart as the
// face. Project them into the deformed surface with its dual basis.
float4 DermalLight(float3 p,float3 world,float3 n,float3 pigment,float occlusion,float gloss)
{
    float3 sun=KeyDirection();
    float3 ray=_WorldSpaceCameraPos-world;
    float3 view=normalize(ray);
    float cosine=dot(n,sun);
    float shelter=JawShelter(p);
    float3 coord=PoreSpace(p);
    float3 slope,pits,meso;
    float4 grain=Pores(coord,slope);
    float4 coarse=Pores(.57*coord+_Freckle*13,pits);
    float4 grain2=Pores(.15*coord+3.7*_Freckle,meso);
    float3 gradient=slope+.64*pits+.26*meso;
    float3 x=ddx(world),y=ddy(world);
    float3 u=cross(y,n),v=cross(n,x);
    float det=dot(x,u);
    float3 g=(u*dot(ddx(p),gradient)+v*dot(ddy(p),gradient))*sign(det)/max(abs(det),1e-12);
    float resolved=smoothstep(.35,.86,.001*rsqrt(max(1e-12,max(dot(x,x),dot(y,y)))));
    g*=resolved*min(1,.25*rsqrt(max(1e-8,dot(g,g))));
    float pit=grain.z-.76+.65*(coarse.z-.76)+.28*(grain2.z-.76);
    float pore=grain.w-.53;
    float blood=MaterialNoise((coord.xy+.41*coord.zy)*1.76)-.5;
    pigment *= NeckShade(p) * (1 + .088 * pore + .024 * (grain2.w - .53) + .012 * blood);
    pigment += blood * float3(.008, -.002, -.003);
    // Let the warmth around the ear and lower cheek continue down
    // the side of the neck. Keep the occipital hollow in shade.
    float blush=smoothstep(1.437,1.577,p.y)*smoothstep(.01,.05,abs(p.x));
    pigment += blush * float3(.014, -.005, -.004);
    float3 albedo=GammaToLinearSpace(saturate(pigment));
    float3 sky=StudioFill(n);
    float wrap=saturate((cosine+.36)/1.36);
    float rim=1-saturate(dot(n,view));
    float exposure=lerp(.72,1.06,saturate(.55+.55*n.y));
    float3 light=sky*lerp(1,float3(1.30,1.016,.92),1-wrap);
    light+=StudioKey*(.31831)*DiffuseProfile(cosine);
    light*=exposure*(1-.24*shelter);
    light+=StudioKey*float3(.061,.026,.014)*rim*rim*saturate(-cosine)*(1-shelter);
    float3 lit = albedo * light * float3(1.060, .990, .992);
    float relief=dot(g,sun)*(.38+.21*saturate(cosine));
    lit *= occlusion * max(.72, 1 + float3(.86, .94, 1) * (relief * .65 + .09 * pit));
        float3 film=normalize(n+1.80*g);
        float polish=saturate(.19+gloss+.26*g.y);
        float strength=.09+gloss;
        float lobe=SkinReflection(film,view,sun,polish,resolved);
        float3 spec=sky*(.028+.16*pow(rim,5))+StudioKey*(lobe*1.39);
        float cavity=clamp(1+.30*pit+.10*pore,.08,1.5);
        lit+=spec*(strength*cavity*occlusion*(1-.84*shelter));
        return float4(lit,1);
}
