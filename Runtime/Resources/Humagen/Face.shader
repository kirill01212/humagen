Shader "Humagen/Face"
{
    Properties
    {
        _HairLocks("Hair locks",2D)="gray"{}
        _FaceField("Facial folds and zones",2D)="black"{}
        _SkinGrain("Pores",2D)="gray"{}
        _SkinMicro("Skin micro-relief",2D)="gray"{}
        _Dermis0("Skin A",2D)="white"{}
        _Dermis1("Skin B",2D)="white"{}
        _DermalSurface("Skin surface",2D)="gray"{}
        [HideInInspector] _DermisChart("Skin normal and depth",2D)="black"{}
        _HashedAlpha("Hashed Alpha Fallback",Float)=0
        [HideInInspector] _Sex("Sex",Float)=0
        [HideInInspector] _Age("Age",Float)=0
        [HideInInspector] _Freckle("Freckle",Float)=0
        [HideInInspector] _LipBase("Skin and lip tint",Vector)=(.76,.55,.44,0)
        [HideInInspector] _LipAxis("Lip axis",Float)=1.6
        [HideInInspector] _Curl("Curl",Float)=0
        [HideInInspector] _EyeMotion("Eye motion",Vector)=(0,0,0,0)
        [HideInInspector] _Gaze("Gaze",Vector)=(0,0,0,0)
        [HideInInspector] _Sockets("Sockets",Vector)=(0,0,0,0)
        [HideInInspector] _Wings("Wings",Vector)=(0,0,0,0)
        [HideInInspector] _Corners("Corners",Vector)=(0,0,0,0)
        [HideInInspector] _EyeRight("Eye right",Vector)=(1,0,0,0)
        [HideInInspector] _EyeUp("Eye up",Vector)=(0,1,0,0)
        [HideInInspector] _HeadCentre("Head centre",Vector)=(0,0,0,0)
        [HideInInspector] _TailOffset("Tail offset",Vector)=(0,0,0,0)
    }
    HLSLINCLUDE
        #include "UnityCG.cginc"
        #include "StudioLighting.cginc"
        float _Sex, _Age, _LipAxis, _Curl, _HashedAlpha;
        #include "FigureNeck.cginc"
        float4 _LipBase;
        float4 _EyeMotion, _Gaze, _Sockets, _Wings, _Corners;
        sampler2D _DermisChart;
        float3 _EyeRight, _EyeUp, _HeadCentre, _TailOffset;
        sampler2D _HairLocks, _FaceField, _Dermis0, _Dermis1, _DermalSurface, _SkinMicro;
        struct Input
        {
            float4 vertex:POSITION;
            float3 normal:NORMAL;
            fixed4 color:COLOR;
#if defined(HUMAGEN_COMPACT_HAIR)
            float4 detail:TEXCOORD0;
            float4 anatomy:TEXCOORD1;
            float3 surfaceData:TEXCOORD2;
#else
            float3 rest:TEXCOORD0;
            float4 detail:TEXCOORD1;
            float4 anatomy:TEXCOORD2;
            float3 surfaceData:TEXCOORD3;
#endif
        };
        struct Varying
        {
            float4 clip:SV_POSITION;
            // A narrow triangle can cover one MSAA sample and miss the
            // pixel centre. Evaluate the whole material at that covered
            // location. Mixing centre and centroid values can extrapolate
            // pigment and gloss past the silhouette and into HDR bloom.
            centroid half3 normal:TEXCOORD0;
            centroid fixed4 color:TEXCOORD1;
            centroid float3 world:TEXCOORD2;
            centroid float3 rest:TEXCOORD3;
            centroid half4 fabricSkin:TEXCOORD4;
            centroid float4 detail:TEXCOORD5;
            centroid float4 anatomy:TEXCOORD6;
            centroid half4 irradiance:TEXCOORD7;
            centroid half4 jointNormal:TEXCOORD8; // world normal, sunlight reaching the skin film
            centroid float3 jointRest:TEXCOORD9;
            centroid half4 diffusion:TEXCOORD11; // direct light weight, local shelter, moist lid margin
            centroid half2 brow:TEXCOORD10; // signed distance in half-widths, root density
        };
        // The HM08 lip loops form an oval in the packed head atlas.
        // U runs down the mouth, V across it. Unlike head-space heights,
        // these coordinates follow the mucosa through lip and chin edits.
        float2 LipChart(float2 uv)
        {
            return uv*float2(1024,1728)-float2(582,989.5);
        }
        Varying SceneVertex(Varying o, Input v);
        Varying vert(Input v)
        {
            Varying o;
            o.clip=UnityObjectToClipPos(v.vertex);
            o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
            StudioVertex(o.world);
            o.normal=UnityObjectToWorldNormal(v.normal);
            o.jointNormal=half4(o.normal,0);
#if defined(HUMAGEN_COMPACT_HAIR)
            float3 vRest=v.vertex.xyz;
#else
            float3 vRest=v.rest;
#endif
            o.jointRest=vRest;
            o.color=v.color;
            o.rest=vRest;
            o.detail=v.detail;
            o.anatomy=v.anatomy;
            // Gloss ranges are set by Tailor.Dye. Classify before interpolation.
            o.fabricSkin=half4(1-step(.17,v.color.a),step(.205,v.color.a)-step(.255,v.color.a),0,0);
            o.irradiance=0;
            o.brow=0;
            o.diffusion=0;
            // Evaluate ambient light here and local diffusion per fragment.
            UNITY_BRANCH if(abs(v.detail.z-5)<.05 && v.anatomy.y>1.49){
                float3 n=o.normal,sun=KeyDirection();
                float3 eye=normalize(_WorldSpaceCameraPos-o.world);
                float facing=dot(n,sun),direct=saturate(facing);
                float3 sky=StudioFill(n);
                float rim=1-saturate(dot(n,eye));
                float down=-dot(n,UnityObjectToWorldDir(_EyeUp));
                float shelter=smoothstep(1.610,1.581,v.anatomy.y)*smoothstep(.08,.52,down)*
                              smoothstep(1.544,1.555,v.anatomy.y);
                float wrap=saturate((facing+.36)/1.36);
                float mask=v.detail.w;
                float exposureSky=lerp(.72,1.06,saturate(.55+.55*n.y));
                float fill=lerp(.60,1.24,saturate(.46+.54*n.y));
                exposureSky*=lerp(1,fill,mask);
                float x=abs(v.anatomy.x);
                float2 sock=v.anatomy.x<0?_Sockets.xy:_Sockets.zw;
                float sockY=1.54+.001*sock.y;
                float dyOrb=v.anatomy.y-sockY;
                float downOrb=smoothstep(.04,.64,down);
                float orbMask=smoothstep(.058,.022,x)*smoothstep(.003,.014,x)
                    *smoothstep(.002,.010,dyOrb)*smoothstep(.029,.016,dyOrb)
                    *smoothstep(.048,.082,v.anatomy.z)*mask*downOrb;
                exposureSky=lerp(exposureSky,max(exposureSky,.96),.82*orbMask);
                float3 light=sky*exposureSky*lerp(1,float3(1.35,1.021,.915),mask*(1-wrap));
                light+=StudioKey*float3(.061,.026,.014)*rim*rim*saturate(-facing)*(1-.96*shelter);
                float thin=smoothstep(.064,.078,x)+.5*smoothstep(.102,.123,v.anatomy.z);
                // Thin cartilage glows red when the sun is behind it; part of
                // that light still reaches a viewer standing to the side.
                float behind=saturate(dot(-sun,eye));
                float ear=smoothstep(.064,.078,x);
                light+=StudioKey*float3(.105,.026,.011)*mask*thin*behind*saturate(-facing);
                light+=StudioKey*float3(.21,.066,.026)*mask*ear*(.25+.75*behind)*
                    saturate(.32-facing);
                float cavity=lerp(1,.10+.90*v.anatomy.w,mask);
                // The baked accessibility already includes the lip return.
                // Avoid counting it at full strength again in SkinTransport.
                float2 oral=LipChart(v.detail.xy)/float2(25,43);
                float lipRim=smoothstep(1.40,.68,dot(oral,oral));
                cavity=lerp(cavity,1,lipRim*(.20+.29*smoothstep(.3,.85,abs(oral.y))));
                // Tailor.LidMargins marks the moist slope of the lower lid in
                // alpha. It faces the open sky, unlike the wall behind it.
                float moist=saturate((61./255-v.color.a)*(255./7));
                cavity=lerp(cavity,max(cavity,.42),.30*moist*smoothstep(.3,.5,v.anatomy.w));
                // Retain ambient sky between the brow ridge and nose.
                // The aperture shader still occludes the upper sclera.
                float medial=smoothstep(.044,.016,x)*smoothstep(.006,.015,x)
                    *smoothstep(1.644,1.665,v.anatomy.y)*smoothstep(1.693,1.674,v.anatomy.y)
                    *smoothstep(.045,.076,v.anatomy.z);
                o.diffusion=half4(exposureSky*cavity,shelter,moist,0);
                o.irradiance=half4(light*cavity+sky*(.16*medial)+sky*float3(1.16,1.01,.93)*(.40*orbMask),direct);
                float ppm=.0005*abs(UNITY_MATRIX_P._m11)*_ScreenParams.y/max(.001,o.clip.w);
                float frontal=smoothstep(.040,.083,v.anatomy.z)*mask;
                float high=smoothstep(1.675,1.697,v.anatomy.y);
                float orbit=smoothstep(1.637,1.656,v.anatomy.y)*smoothstep(1.682,1.669,v.anatomy.y);
                float2 shift=float2(.0024,.001+.014*high)*(_Freckle-.5);
                // Move the painted orbital detail with the measured
                // socket, without moving the head-space pore field.
                float2 socket=v.anatomy.x<0?_Sockets.xy:_Sockets.zw;
                float2 orbital=float2((v.anatomy.x<0?-32:32)-socket.x,126-socket.y);
                shift+=.001*orbital*orbit*frontal;
                shift.y+=.0011*orbit*_EyeMotion.w;
                float lip=frontal*smoothstep(.028,.017,x)*smoothstep(.018,.009,abs(v.anatomy.y-_LipAxis));
                shift.y=lerp(shift.y,1.6005-_LipAxis,lip);
                // Extend the lower half of the bind chart around the
                // throat. The face field only occupies the front.
                float neck=smoothstep(1.599,1.588,v.anatomy.y);
                shift+=neck*v.surfaceData.xy;
                if(v.anatomy.y>=1.61)o.brow=v.surfaceData.xy;
                // The fractional face tag holds short-hair coverage.
                o.detail.z=5.25+.125*saturate(-v.surfaceData.z);
                o.anatomy.xy=(v.anatomy.xy+shift+float2(.090,-1.549))/float2(.18,.20);
                float crease=.33+.71*_Age-.27*high+.36*orbit*_EyeMotion.w;
                o.anatomy.zw=float2(frontal*(1-neck)+lip,lerp(crease,-1,saturate(v.surfaceData.z)));
                o.rest=PoreSpace(vRest);
                float3 localRight=UnityObjectToWorldDir(_EyeRight);
                float3 localUp=UnityObjectToWorldDir(_EyeUp);
                float3 incoming=float3(dot(localRight,sun),dot(localUp,sun),dot(cross(localRight,localUp),sun));
                o.fabricSkin=half4(incoming*(.36+.24*direct),0);
                o.color.a=smoothstep(.49,.82,ppm);
                float root=max(saturate(-v.surfaceData.z),smoothstep(1.691,1.721,v.anatomy.y)*(1-smoothstep(.15,.49,v.color.r)));
                float exposure=(1-.96*shelter)*(1-.94*root)*cavity*cavity;
                o.jointNormal.w=exposure*mask;
                float grazing=rim*rim*rim*rim*rim;
                o.normal=sky*exposure*(.028+.16*grazing);
            }
            // One LOD per head, including both ends of a strand.
            UNITY_BRANCH if(v.detail.z>6.5 && v.detail.z<9.5){
                float3 toEye=_WorldSpaceCameraPos-mul(unity_ObjectToWorld,float4(_HeadCentre,1)).xyz;
                float invDist=rsqrt(max(.0001,dot(toEye,toEye)));
                float ppm=.0005*abs(UNITY_MATRIX_P._m11)*_ScreenParams.y*invDist;
                float3 right=UnityObjectToWorldDir(_EyeRight);
                float3 up=UnityObjectToWorldDir(_EyeUp);
                float3 front=cross(right,up);
                float3 axis=front;
                float visible=1;
                bool isShell=(v.detail.z>8.30 && v.detail.z<8.40);
                if(v.detail.z>7.1)axis=v.anatomy.x*right+v.anatomy.y*up+v.anatomy.z*front;
                if(isShell)visible=1;
                else if(v.detail.z>7.5){
                    float facing=dot(axis,toEye)*invDist;
                    float threshold=v.detail.z>8.5?-.33:-.50;
                    visible=v.anatomy.w<0?1:smoothstep(threshold,threshold+.17,facing);
                    // The new four-row atlas keeps rows 0-2 at every distance.
                    // Only the temple fade and the thinnest flyaways fall off.
                    if(v.detail.z>9.2)visible*=smoothstep(.15,.40,ppm);
                    if(abs(v.detail.z-8)<.05 && v.detail.w>=0.75 && v.anatomy.w>=0)
                        visible*=smoothstep(.25,.45,ppm);
                    if(v.anatomy.w<0){
                        // The tie spans only the first few millimetres of the tail.
                        float along=abs(v.detail.z-8.25)<.05?.092+.063*o.detail.y:o.detail.y;
                        o.world+=mul((float3x3)unity_ObjectToWorld,_TailOffset)*(along*along);
                    }
                    if(v.detail.z<8.5)o.clip=UnityWorldToClipPos(o.world);
                }
                float thin=1;
                if(v.detail.z<7.5){
                    // A lash, a brow hair or a stub carries the half-width of
                    // its pair of vertices in the rest channel. Turn the strip
                    // to the eye and keep it two thirds of a pixel wide; the
                    // fragment stage then draws that fraction of the hairs.
                    float3 halfWidth=vRest.x*right+vRest.y*up+vRest.z*front;
                    float3 centre=o.world-halfWidth;
                    float3 look=normalize(_WorldSpaceCameraPos-centre);
                    float3 along=v.surfaceData.x*right+v.surfaceData.y*up+v.surfaceData.z*front;
                    float3 across=cross(along,look);
                    float sine=length(across),w=length(halfWidth),edge=v.detail.x*2-1;
                    across=sine>.12?across/sine:halfWidth*(edge/max(w,1e-7));
                    float px=w*1000*ppm,least=.33;
                    thin=min(1,px/least);
                    o.world=centre+across*(edge*max(px,least)/(1000*ppm));
                    o.clip=UnityWorldToClipPos(o.world);
                }
                // The selected lock and root colour do not change
                // inside a strip. Build atlas coordinates once here.
                if(isShell)o.irradiance.xy=(float2(0,0)+.026+.948*o.detail.xy)*.25;
                else{
                    float tile=floor(min(v.detail.w*16,15));
                    o.irradiance.xy=(float2(fmod(tile,4),floor(tile*.25))+.026+.948*o.detail.xy)*.25;
                }
                o.color.a=visible*thin;
                if(abs(v.detail.z-8)<.05 && v.anatomy.w>=0)o.color.a*=v.color.a;
                if(isShell)o.color.a=v.color.a;
                // Visibility can vary along a curved ribbon. Let coverage
                // fade it out without stretching a triangle to screen centre.
                // Evaluate indirect light once per strip vertex.
                float diffuse=saturate(dot(axis,KeyDirection()));
                float3 sky=StudioFill(axis);
                float3 light=sky+StudioKey*(diffuse*.31831);
                o.rest=GammaToLinearSpace(v.color.rgb)*light*(.89+.14*axis.y);
                // A card's triangle normal turns with its twist. The
                // longitudinal specular lobes follow its guide instead.
                float3 tangent=v.surfaceData.x*right+v.surfaceData.y*up+v.surfaceData.z*front;
                o.jointNormal=half4(tangent,1);
                o.fabricSkin.xy=half2(dot(cross(axis,toEye*invDist),KeyDirection()),diffuse);
                o.normal=sky;
                o.anatomy.w=smoothstep(.54,1.04,ppm);
            }
            return SceneVertex(o,v);
        }
        #include "FigureDermis.cginc"
        // Kajiya-Kay longitudinal response with a cuticle shift.
        // Use sin(theta)^n without an inverse trig or a half-angle.
        float FibreLobe(float tangentDotHalf, float power)
        {
            return pow(saturate(1-tangentDotHalf*tangentDotHalf),.5*power);
        }
        float3 FibreReflection(Varying i,float tilt,float split,float tip,float3 view)
        {
            float3 T=i.jointNormal.xyz;
            T*=rsqrt(max(dot(T,T),1.e-6));
            float3 L=KeyDirection();
            float3 H=view+L;
            H*=rsqrt(max(dot(H,H),1.e-6));
            float alignment=dot(T,H)+tilt;
            float longitudinal=FibreLobe(alignment-.084,85);
            float internalLobe=FibreLobe(alignment+.14,29);
            float3 pigment=i.color.rgb;
            float direct=sqrt(saturate(1-dot(L,T)*dot(L,T)))*
                i.jointNormal.w*(.19+.81*i.fabricSkin.y);
            float3 overhead=normalize(view+float3(.001,1.26,.002));
            float sky=FibreLobe(dot(T,overhead)+tilt-.08,19);
            float3 color=StudioKey*direct*(.015*longitudinal+.026*pigment*internalLobe);
            color+=i.normal*(.009+.045*sky)*(.49+pigment)*float3(1.18,.96,.61);
            return color*split*(.39+.71*tip);
        }
        float4 frag(Varying i, float sideFace:VFACE):SV_Target
        {
            StudioPixel(i.world);
            UNITY_BRANCH if(i.detail.z>5.125 && i.detail.z<5.5){
                if(sideFace<0)discard;
                float4 dermis=FaceSkin(i);
                // Below the ear keep the neck response through the
                // occipital return. The bald scalp, jaw and whiskers
                // still use the authored HM08 maps at full strength.
                float side=1-smoothstep(.011,.055,i.jointRest.z);
                float mask=i.detail.w*lerp(1,smoothstep(1.565,1.607,i.jointRest.y),side);
                if(mask>=.90)return StudioOutput(dermis);
                float4 throat=DermalLight(i.jointRest,i.world,normalize(i.jointNormal.xyz),
                    i.color.rgb,1,.23);
                return StudioOutput(lerp(throat,dermis,smoothstep(.04,.90,mask)));
            }
            float kind=i.detail.z;
            float2 chart=i.detail.xy;
            float3 ray=i.world-_WorldSpaceCameraPos;
            float coverage=1;
            UNITY_BRANCH if(kind>6.5){
                float u=chart.x-.5,t=chart.y,seed=i.detail.w;
                float detail=i.anatomy.w;
                float alpha=smoothstep(.52,.21,abs(u))*(1-.23*t);
                float diffuse=i.fabricSkin.y;
                float pigment=.85+.21*t;
                float tilt=(seed-.5)*.12;
                float glint=kind>7.1?.21:.09;
                float density=1;
                bool isShell=(kind>8.30 && kind<8.40);
                UNITY_BRANCH if(isShell){
                    // Scalp undercoat: fine grain from tile 0, dark pigment,
                    // moderate Kajiya-Kay glint. Alpha is the hairline fade.
                    float4 lock=tex2D(_HairLocks,i.irradiance.xy);
                    float streak=.5+.5*sin(i.irradiance.x*160.+sin(i.irradiance.y*30.)*2.5);
                    alpha=i.color.a*lerp(.84,1,.5*lock.a+.5*streak);
                    float relief=(lock.r-.5)*.8+(streak-.5)*.35;
                    tilt+=.09*relief;
                    pigment*=.82+.24*lock.g+.08*streak;
                    glint=.22+.45*lock.b;
                } else UNITY_BRANCH if(kind>7.5 && detail>0){
                    float4 lock=tex2Dgrad(_HairLocks,i.irradiance.xy,.146*ddx(chart),.146*ddy(chart));
                    density=lerp(1,lock.a,detail);
                    float guard=kind>8.5?.43+.57*t:.47+.30*t;
                    // A curved parting splits the centre of a wide tuft.
                    // Integrate the parting out when it is subpixel.
                    float strand=(u+.054*sin(7*t+seed*33))*(2.4+seed);
                    float resolved=1-smoothstep(.35,.95,fwidth(strand));
                    float vein=.5+.5*cos(6.283185*strand);
                    float split=lerp(.93,.67+.33*vein,resolved);
                    // The atlas already holds a clean multi-fibre alpha
                    // with zero at the borders: keep the edges wide.
                    float taper=smoothstep(.55,.32,abs(u)+.05*t);
                    alpha=lerp(alpha,lock.a*split*taper*1.22,detail);
                    float relief=(lock.r-.5)*1.03+u*.86;
                    tilt+=.112*relief;
                    pigment*=1+detail*((lock.g-.51)*(1.28*guard)-.17*abs(u)+.16*relief*i.fabricSkin.x);
                    pigment=lerp(pigment,.97+.11*t,.33*detail);
                    glint=lerp(.35,(.33+1.24*lock.b)*guard*split,detail);
                }
                if(isShell){
                    // The shell keeps the hairline alpha from the branch
                    // above; no card tip fades and no second tint.
                }else if(kind>7.5){
                    // Preserve the dense middle of a lock once individual
                    // filaments become smaller than one coverage sample.
                    alpha*=i.color.a*lerp(1.46,1,detail);
                    if(kind>8.5)alpha*=smoothstep(0,.22,t)*smoothstep(1,.71,t);
                    else {
                        float tip=smoothstep(.34,1,t);
                        alpha*=smoothstep(.0,.15,t)*smoothstep(1,.62,t)*(1-.36*tip);
                        pigment*=.94+.19*tip;
                    }
                    if(kind>9.2){
                        glint=.11;
                        pigment*=1.10;
                    }
                }else{
                    // A single hair has hard edges. Where it is narrower than
                    // the strip it covers the remaining fraction, down to one
                    // half; below that the same fraction of the hairs is drawn
                    // at one half. Thin tips fade and end, distant hairs thin
                    // out, and none dissolves into noise as the head turns.
                    float share=i.color.a;
                    alpha=share>=.5?share:.5*step(frac(seed*61.7+.123)*.5,share);
                    if(kind>7.3){
                        pigment*=.90;
                        glint=.10;
                    }else if(kind>7.1){
                        pigment*=1+.13*t;
                        glint=.16;
                    }else pigment*=.77;
                }
                if(isShell)coverage=saturate(alpha);
                if(!isShell){
                    coverage=saturate((alpha-.032)*1.1);
                    if(kind>8.06 && kind<8.30){
                        // 8.125 is the interior of an individual lock. Let its
                        // ends resolve into the same fibres as the outer layers.
                        // Only the short 8.25 tie has fully opaque edges.
                        float open=smoothstep(.40+.15*seed,.94,t);
                        coverage=kind>8.19?1:lerp(.88+.12*density,coverage,open);
                    }
                }
                if(_HashedAlpha>0.5){
                    // Wyman & McGuire (2017) screen-space hash, for the
                    // no-MSAA and WebGL fallback under AlphaToMask.
                    float2 clipPos=floor(i.clip.xy);
                    float hash=frac(sin(dot(clipPos,float2(12.9898,78.233))+seed*37.1)*43758.5453);
                    clip(coverage-lerp(0.08,0.92,hash));
                    coverage=1.0;
                }else clip(coverage-.08);
                float3 lit=i.rest*(pigment*pigment*(.69+.32*t));
                // Melanin is denser at the root. Bleaching mostly
                // raises the warm channels at the exposed tips.
                lit*=lerp(float3(.93,.85,.71),float3(1.15,1.04,.82),t);
                lit+=FibreReflection(i,tilt,glint,t,normalize(-ray))*coverage;
                return StudioOutput(float4(lit,coverage));
            }
            float3 view=normalize(-ray);
            float3 n=normalize(i.normal);
            if(dot(n,view)<0)n=-n;
            float fabric=i.fabricSkin.x,skin=i.fabricSkin.y;
            float3 albedo=i.color.rgb;
            float gloss=i.color.a,ao=1;
            float eye=0,aperture=1,cornea=0,waterline=0,canthus=0,white=0,lake=0;
            UNITY_BRANCH if(kind>5.5){
                float3 lateral=UnityObjectToWorldDir(_EyeRight);
                float3 up=UnityObjectToWorldDir(_EyeUp);
                float3 forward=cross(lateral,up);
                float2 gaze=i.anatomy.x<0?_Gaze.xy:_Gaze.zw;
                if(_EyeMotion.z>=.999)discard;
                float blink=_EyeMotion.z;
                float t=saturate(i.anatomy.w/max(.1,i.anatomy.y));
                // The narrow bead attached to the lower lid follows
                // its own skinned arc through both blink keyframes.
                if(kind>6.3){
                    float u=chart.x,section=chart.y;
                    float horiz=dot(view,lateral)*i.anatomy.x;
                    float along=(u-.48)*2.8-horiz;
                    float pool=exp(-along*along*2.8);
                    float filmOffset=section-.51+.081*sin(17*u)+.14*dot(view,up);
                    // The fluid stands along the edge of the margin in beads
                    // between the gland openings: the line of light is broken
                    // at places fixed to the lid, not to the view.
                    float bead=smoothstep(.34,.62,MaterialNoise(float2(u*33+i.anatomy.x*7.3,_Freckle*40)));
                    float film=i.detail.w*(1-blink)*exp(-11*filmOffset*filmOffset)*(.10+.90*bead);
                    float3 reflected=StudioFill(float3(0,1,0))*float3(1.34,1,.84);
                    float3 light=0.45*(reflected*(.06+.22*pool+.36*bead)+StudioKey*.008*pool*bead);
                    clip(film-.14);
                    return StudioOutput(float4(light,saturate(film*(.22+.18*pool))));
                }
                // Ray/sphere intersection in iris radii. The proxy only
                // bounds the aperture: tracing a ray from either layer
                // gives the same iris, including across the curved edge.
                float3 V=float3(dot(view,lateral),dot(view,up),dot(view,forward));
                float3 axis=normalize(float3(.424*gaze,1));
                float3 proxy=float3(chart,i.detail.w);
                const float radius=1.43,depthToIris=.34;
                float3 centre=float3(0,0,-1/.424)+axis*(1/.424-radius);
                float3 v=proxy-centre;
                float3 perp=v-V*dot(V,v);
                float det=radius*radius-dot(perp,perp);
                float3 hit=perp+V*sqrt(max(0,det));
                float3 lensNormal=hit/radius;
                float3 transmitted=refract(-V,normalize(lensNormal),.748);
                float gap=dot(hit,axis)-radius+depthToIris;
                float3 irisPoint=hit+transmitted*(gap/max(.22,-dot(transmitted,axis)));
                float3 X=normalize(float3(axis.z,0,-axis.x));
                float2 pupil=float2(dot(irisPoint,X),dot(irisPoint,cross(axis,X)));
                // Reject the back of the sphere behind the limbus.
                float r=max(length(pupil)*1.026,1.12*(1-smoothstep(-.23,.01,gap)));
                r=max(r,1.13*(1-smoothstep(-.025,.06,det)));
                cornea=smoothstep(1.13,.82,r);
                float3 globe=normalize(proxy+float3(0,0,1/.424));
                float3 normal=lerp(globe,lensNormal,cornea);
                n=normalize(forward*normal.z+lateral*normal.x+up*normal.y);
                float oblique=smoothstep(.57,.04,dot(V,axis));
                float2 radial=pupil/max(r,.0001);
                // Stroma: every octave is a noise around the ring that drifts
                // slowly outwards, so its features are radial fibres. An octave
                // fades before its fibres become narrower than a pixel: the
                // iris keeps its structure at 3 px/mm and does not shimmer.
                float foot=.7*length(fwidth(pupil))+1e-4;
                float own=_Freckle*38+i.anatomy.x*3.7;
                float strand=.08*(MaterialNoise(radial*2.7+float2(.9*r+own,.6*r))-.5);
                [unroll] for(int k=1;k<4;k++){
                    float count=2.7*exp2(k);
                    float resolved=smoothstep(.35,1.0,r/(count*foot));
                    strand+=resolved*(k==1?.30:.62)*(MaterialNoise(radial*count+float2(.7*r+own+7.1*k,.5*r-3.3*k))-.5);
                }
                float crypt=MaterialNoise(radial*4.1+float2(2.6*r+own,1.9*r));
                float collarette=.50+.045*(MaterialNoise(radial*3.1+own+11.3)-.5);
                // Lighter fibres over a darker ground, open crypts in the
                // ciliary zone and a lighter, warmer pupillary zone inside
                // the frill of the collarette.
                float luma=dot(albedo,float3(.299,.587,.114));
                float3 iris=lerp(albedo,luma,.40)*1.20;
                iris*=max(.38,.93+.80*strand)*
                    (1-.10*smoothstep(.55,.85,crypt)*smoothstep(collarette,collarette+.2,r));
                iris*=1+.16*exp(-70*(r-collarette)*(r-collarette));
                float pupillary=smoothstep(collarette+.09,collarette-.09,r);
                iris=lerp(iris,iris*float3(1.50,1.20,.80)+float3(.05,.03,.008),pupillary*(.50+.40*(1-luma*2.2)));
                // A daylight pupil.
                float stop=.315+.045*_Freckle-.022*_Age;
                iris=lerp(float3(.014,.011,.011),iris,smoothstep(stop-.040,stop+.045,r));
                float edge=r+.07*strand;
                iris*=1-.54*smoothstep(.80,1.0,edge);
                // Light gathers on the lower iris opposite the upper lid.
                float lightSide=dot(KeyDirection(),lateral)*pupil.x;
                iris*=.87-.13*pupil.y+.11*lightSide;
                // Break the smooth ring of the iris on the lit side.
                float irisLight=smoothstep(.18,.87,-pupil.y+.35*lightSide);
                // Refracted sunlight is concentrated on the far wall
                // of the iris. Keep the pupil and the limbus dark.
                float ring=smoothstep(stop,stop+.12,r)*smoothstep(1,.75,r);
                iris+=float3(.036,.025,.013)*irisLight*(.70+1.2*strand)*ring;
                // The iris is recessed behind the wet film. Attenuate
                // grazing rays inside the limbus as the head turns.
                iris*=1+.13*ring*irisLight;
                iris*=lerp(.79,1,smoothstep(.46,.93,dot(axis,V)));
                float corner=smoothstep(1.06,2.34,abs(chart.x));
                float3 sclera=lerp(float3(.716,.621,.559),float3(.601,.387,.325),corner);
                float vein=sin(chart.y*24+3*MaterialNoise(chart*5)+.51*chart.x);
                sclera-=float3(.018,.057,.051)*pow(saturate(vein),9)*corner;
                white=smoothstep(.94,1.12,edge);
                albedo=lerp(iris,sclera,white);
                // The optical layers extend underneath the eyelids. Measure
                // clearance from the exposed arcs in mm, including that overlap.
                float u=i.anatomy.z;
                float upper=(1-.80*blink)*i.anatomy.y-i.anatomy.w;
                float lower=i.anatomy.w-.20*blink*i.anatomy.y;
                // The upper fold projects a broad penumbra. The small
                // strip above the lower lid reflects the cornea into the
                // tear film only where the margin gathers fluid.
                float sunUp=dot(KeyDirection(),up);
                float shadow=upper-1.13*sunUp-.52*_EyeMotion.w;
                aperture=smoothstep(.05,1.85,upper)*smoothstep(.0,.86,lower);
                // The upper lid and its lashes shade the top of the globe: a
                // soft penumbra a few millimetres deep that follows the sun,
                // over a narrow contact shadow under the margin itself.
                ao=lerp(.12,1,smoothstep(.20,5.8,shadow));
                ao*=lerp(.52,1,smoothstep(0,1.75,upper));
                ao*=lerp(.76,1,smoothstep(0,1.35,lower))*(1-.40*corner);
                ao*=1-oblique*(.42+.28*corner);
                // The front cap is the tear film. Follow its moving lower
                // margin in mm and filter the thin meniscus at distance.
                float offsetMM=lower-.46-.18*smoothstep(.39,.74,u);
                float width=.22+.33*min(fwidth(lower),3);
                float distanceToFilm=offsetMM/width;
                waterline=exp(-distanceToFilm*distanceToFilm)*(.26/width)*smoothstep(2.23,1.21,abs(chart.x));
                waterline*=(1-blink)*smoothstep(.18,2.35,upper)*step(6.1,kind);
                float2 duct=(float2(u,t)-float2(.255,.416))*float2(12.3,2.73);
                canthus=exp(-dot(duct,duct));
                // Tear fluid pools on the caruncle: one small wet point.
                float2 drop=(float2(u,t)-float2(.205,.40))*float2(64,14);
                lake=exp(-dot(drop,drop));
                float fold=smoothstep(.345,.205,u+.033*t);
                albedo=lerp(albedo,float3(.61,.288,.248)*(.82+.54*canthus),fold);
                ao=lerp(ao,.73,canthus);
                n=normalize(n+canthus*(lateral*i.anatomy.x*duct.x+up*duct.y));
                gloss=.74;eye=1;
            }
            // Keep highlights on the fibre tips, off the scalp.
            float root=skin*step(4.5,kind)*smoothstep(1.691,1.721,i.anatomy.y)*(1-smoothstep(.15,.49,albedo.r));
            gloss=saturate(gloss)*(1-.86*root);
            float3 sun=KeyDirection();
            float facing=dot(n,sun);
            float diffuse=saturate(facing);
            // Wrap the terminator and transmit a little red through backlit
            // ears, the nose and fingers.
            float wrap=saturate((facing+.36)/1.36);
            float rim=1-saturate(dot(n,view));
            float3 lit=StudioDiffuse(albedo,n,diffuse);
            float scatter=(wrap-diffuse)+.19*rim*rim*saturate(-facing);
            lit+=skin*GammaToLinearSpace(albedo)*StudioKey*float3(.32,.135,.075)*scatter;
            lit*=ao*lerp(.72,1.06,saturate(.55+.55*n.y));
            float3 r=reflect(-view,n);
            float3 env=StudioReflection(r,saturate(gloss));
            float3 h=view+sun;h*=rsqrt(max(1e-6,dot(h,h)));
            float power=exp2(2+10*gloss);
            float sunLobe=pow(saturate(dot(n,h)),power)*(power+2)*.125*diffuse;
            float3 spec=env*(.04+.96*pow(rim,5))*gloss;
            spec+=StudioKey*sunLobe*(.04+.96*pow(1-saturate(dot(h,view)),5))*gloss;
            // Soft grazing sheen from dry fibres.
            spec+=env*fabric*rim*rim*.09*(.5+.5*albedo);
            UNITY_BRANCH if(eye>.5){
                // The nasal bridge shades the medial side. Clip the
                // reflected sky against the orbit, then the moving lids.
                float3 outward=UnityObjectToWorldDir(_EyeRight)*i.anatomy.x;
                float3 up=UnityObjectToWorldDir(_EyeUp);
                float side=dot(sun,outward);
                float nose=smoothstep(-.76,.24,side+.18*chart.x*i.anatomy.x);
                float openSky=smoothstep(-.63,.05,dot(outward,r))*
                    smoothstep(.96,.34,dot(r,up)+.17*_EyeMotion.w);
                float3 sky=StudioReflection(r,.94);
                sky/=1+.89*max(sky.x,max(sky.y,sky.z));
                float fresnel=.009+.072*pow(rim,4);
                float horizon=smoothstep(-.11,.28,r.y);
                float window=openSky*horizon*(.36+.64*nose);
                // A patch of open sky subtends a wider angle across the
                // cornea than along it. The orbital rim occludes its top.
                float3 glint=normalize(.69*view+(.16+.095*_Freckle)*up+.43*sun
                    -.062*outward*(1-nose));
                float3 d=r-glint;
                float y=dot(d,up);
                float skyLobe=exp(-dot(d,d)*8-y*y*41)*window;
                // Reflect a strip of horizon lower than the sun. Let
                // the nasal bridge eclipse it on the far side.
                float3 arc=r-normalize(.86*view+.21*sun+.083*up);
                float height=dot(arc,up);
                float gleam=exp(-dot(arc,arc)*230-height*height*520)*openSky*(.25+.75*nose);
                // Reflection of the opening under the moving upper lid.
                // Use a curved band of sky with the far end occluded
                // by the orbit, not an emissive stripe on the lid.
                float east=dot(r,outward);
                float band=dot(r,up)-.28-.13*side+.31*east*east+.18*_EyeMotion.w;
                float catchlight=exp(-band*band*381-29*(east-.23)*(east-.23))*openSky;
                float disc=pow(saturate(dot(r,sun)),359)*nose;
                float3 reflection=StudioFill(float3(0,1,0));
                // Across the limbus the sclera sees less open sky and
                // more warm light returned by the lids and cheek.
                float film=aperture*(1-.77*waterline);
                float3 bounce=dot(lit,float3(.24,.58,.18))*float3(1.59,.90,.61);
                // A warm palpebral bounce counters sky blue in the
                // whites. Retain the pigment of the unlit iris.
                lit=lerp(lit*(.80+.11*nose)*float3(1.12,1,.90),.47*lit+.39*bounce,white);
                spec=aperture*sky*(fresnel+.016*window)*(1-.61*white);
                float2 wetArc=float2(dot(r,outward)+.28*side,dot(r,up)+.52);
                float wetGlint=exp(-4.1*wetArc.x*wetArc.x-.83*wetArc.y*wetArc.y);
                float3 wetSky=(sky+.52*reflection)*float3(1.14,1,.87);
                spec+=wetSky*(.061+.48*wetGlint+.19*canthus)*waterline*.4;
                spec+=film*(sky+.54*reflection)*(.38*catchlight+.23*canthus+2.2*lake);
                spec+=film*(cornea+.39*canthus)*(StudioKey*.083*disc+
                    skyLobe*(reflection*.20+.012*StudioKey)+gleam*(5.2*reflection+.30*StudioKey));
            }
            lit+=spec*(1-.87*root);
            return StudioOutput(float4(lit,coverage));
        }
    ENDHLSL
    SubShader
    {
        PackageRequirements { "com.unity.render-pipelines.universal" }
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Universal"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            ZWrite On
            Blend Off
            AlphaToMask On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ HUMAGEN_COMPACT_HAIR
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS _CLUSTER_LIGHT_LOOP
            #define CHARACTER_UNIVERSAL
            #include "SceneLighting.cginc"
            ENDHLSL
        }
        Pass
        {
            Name "UniversalShadow"
            Tags { "LightMode"="ShadowCaster" }
            Cull Off
            ZWrite On
            Blend Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment shadowFrag
            #pragma multi_compile _ HUMAGEN_COMPACT_HAIR
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #define CHARACTER_UNIVERSAL_SHADOW
            #include "SceneLighting.cginc"
            ENDHLSL
        }
        Pass
        {
            Name "UniversalDepth"
            Tags { "LightMode"="DepthOnly" }
            Cull Off
            ZWrite On
            Blend Off
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment shadowFrag
            #pragma multi_compile _ HUMAGEN_COMPACT_HAIR
            #define CHARACTER_DEPTH
            #include "SceneLighting.cginc"
            ENDHLSL
        }
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "BuiltIn"
            Tags { "LightMode"="ForwardBase" }
            Cull Off
            ZWrite On
            Blend Off
            AlphaToMask On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ HUMAGEN_COMPACT_HAIR
            #pragma multi_compile_fragment _ SHADOWS_SCREEN
            #define CHARACTER_FORWARD_BASE
            #include "SceneLighting.cginc"
            ENDHLSL
        }
        Pass
        {
            Name "BuiltInAdd"
            Tags { "LightMode"="ForwardAdd" }
            Cull Off
            ZWrite Off
            Blend One One
            AlphaToMask On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ HUMAGEN_COMPACT_HAIR
            #pragma multi_compile_fwdadd_fullshadows
            #pragma skip_variants SHADOWS_SHADOWMASK LIGHTMAP_SHADOW_MIXING
            #define CHARACTER_FORWARD_ADD
            #include "SceneLighting.cginc"
            ENDHLSL
        }
        Pass
        {
            Name "BuiltInShadow"
            Tags { "LightMode"="ShadowCaster" }
            Cull Off
            ZWrite On
            Blend Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment shadowFrag
            #pragma multi_compile _ HUMAGEN_COMPACT_HAIR
            #pragma multi_compile_shadowcaster
            #define CHARACTER_BUILTIN_SHADOW
            #include "SceneLighting.cginc"
            ENDHLSL
        }
    }
}
