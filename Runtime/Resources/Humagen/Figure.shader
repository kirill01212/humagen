Shader "Humagen/Figure"
{
    Properties
    {
        _SkinGrain("Pores",2D)="gray"{}
        _CutFolds("Pattern folds",2D)="gray"{}
        _FieldNormal("Carrier normal, AO and curvature",2D)="bump"{}
        _FieldDye("Carrier dye and roughness",2D)="white"{}
        _UniformNormal("Uniform normal, AO and curvature",2D)="bump"{}
        _UniformDye("Uniform dye and roughness",2D)="white"{}
        _Textile("Cloth",2D)="gray"{}
        _TextileSurface("Weave",2D)="gray"{}
        _Dermis0("Skin A",2D)="white"{}
        _Dermis1("Skin B",2D)="white"{}
        _DermalSurface("Skin surface",2D)="gray"{}
        [HideInInspector] _Sex("Sex",Float)=0
        [HideInInspector] _Age("Age",Float)=0
        [HideInInspector] _Freckle("Freckle",Float)=0
        [HideInInspector] _Tone("Tone",Float)=0
        [HideInInspector] _Fold("Fold",Float)=0
        [HideInInspector] _PalmFat("Palm fat",Float)=0
        [HideInInspector] _Briefs("Briefs",Float)=0
        [HideInInspector] _NeckSkin("Neck skin",Vector)=(0,0,0,1)
        [HideInInspector] _NeckChart("Neck chart",Vector)=(0,0,0,0)
        [HideInInspector] _NeckProfile("Neck profile",Vector)=(0,0,0,0)
        [HideInInspector] _BriefsFrame("Briefs frame",Vector)=(0,0,0,0)
        [HideInInspector] _LimbLift("Limb lift",Vector)=(0,0,0,0)
    }
    HLSLINCLUDE
        #include "UnityCG.cginc"
        #include "StudioLighting.cginc"
        float _Sex, _Age;
        #include "FigureNeck.cginc"
        // Origin and inverse scale of the facial bind chart.
        float4 _NeckSkin, _NeckChart;
        float4 _NeckProfile;
        // Muscle tone and fat fold depth of the body (Figure.Tone,
        // BodySurface.Fullness). anatomy.w is -tone less twice the
        // arm's share of the skinning (FigureCut).
        float _Tone,_Fold;
        // 1 while plain briefs are worn (Figure.Wear). Their outline is drawn
        // per pixel in rest-pose body coordinates, with the rule of Tailor.InBriefs.
        float _Briefs;
        float4 _BriefsFrame; // (HipY, 1/LegScale, 1/trunk, 1/HipScale)
        float4 _LimbLift; // left and right arm elevation, then left and right hip flexion
        sampler2D _CutFolds, _Textile, _TextileSurface, _Dermis0, _Dermis1, _DermalSurface;
        struct Input
        {
            float4 vertex:POSITION;
            float3 normal:NORMAL;
            fixed4 color:COLOR;
            float3 rest:TEXCOORD0;
            float4 detail:TEXCOORD1;
            float4 anatomy:TEXCOORD2;
            float4 cloth:TEXCOORD3;
        };
        struct Varying
        {
            float4 clip:SV_POSITION;
            half3 normal:TEXCOORD0;
            fixed4 color:TEXCOORD1;
            float3 world:TEXCOORD2;
            float3 rest:TEXCOORD3;
            half2 fabricSkin:TEXCOORD4;
            float4 detail:TEXCOORD5;
            float4 anatomy:TEXCOORD6;
            float4 cloth:TEXCOORD7;
        };
        Varying SceneVertex(Varying o, Input v);
        Varying vert(Input v)
        {
            Varying o;
            o.clip=UnityObjectToClipPos(v.vertex);
            o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
            StudioVertex(o.world);
            o.normal=UnityObjectToWorldNormal(v.normal);
            // The permanent fabric uses opaque vertex alpha for export.
            // Decode its gloss only here, before classifying the triangle.
            if(v.anatomy.w<=0 && abs(v.detail.z)<.05 && v.color.a>.999)v.color.a=.10;
            o.color=v.color;
            o.rest=v.rest;
            o.detail=v.detail;
            if(v.anatomy.w<0 && abs(v.detail.z)<.05){
                o.detail.w*=v.rest.x<0?_LimbLift.x:_LimbLift.y;
                o.detail.y*=1-(v.rest.x<0?_LimbLift.z:_LimbLift.w);
            }
            o.anatomy=v.anatomy;
            o.cloth=v.cloth;
            // Gloss ranges are set by Tailor.Dye. Classify before interpolation.
            o.fabricSkin=half2(1-step(.17,v.color.a),step(.205,v.color.a)-step(.255,v.color.a));
            return SceneVertex(o,v);
        }
        // Cotangent frame from the posed triangle and its material chart.
        // Avoids a tangent seam along mirrored limbs and the crown.
        float3 Bump(float3 n,float3 p,float2 uv,float2 g)
        {
            float3 x=ddx(p),y=ddy(p);
            float3 tx=cross(y,n),ty=cross(n,x);
            float2 a=ddx(uv),b=ddy(uv);
            float3 t=tx*a.x+ty*b.x, v=tx*a.y+ty*b.y;
            float w=rsqrt(max(1e-20,max(dot(t,t),dot(v,v))));
            return normalize(n+(g.x*t+g.y*v)*w);
        }
        #include "FigureFabric.cginc"
        #include "FigurePanels.cginc"
        #include "FigureNeoprene.cginc"
        #include "FigureWoodland.cginc"
        #include "FigureVests.cginc"
        #include "FigureThermal.cginc"
        // FigureTorso needs Spot and _PalmFat, which BodyDermis used to
        // provide. They live here now so Torso can come before BodyDermis
        // (and Palm can call JointRelief directly, no forward declaration).
        float Spot(float2 p,float2 centre,float2 width)
        {
            float2 q=(p-centre)/width;
            return exp(-dot(q,q));
        }
        float _PalmFat;
        #include "FigureTorso.cginc"
        #include "BodyDermis.cginc"
        float3 BriefsClothLit(float3 plain,float3 view,float3 cloth,float mottling,
            float2 fq,float2 fdx,float2 fdy,float3 wx,float3 wy)
        {
            float2 tc=.5*(float2(0,1)+frac(fq));
            float4 fsurf=tex2Dgrad(_TextileSurface,tc,fdx*.5,fdy*.5);
            float3 fpig=tex2Dgrad(_Textile,tc,fdx*.5,fdy*.5).rgb;
            float3 tx=cross(wy,plain),ty=cross(plain,wx);
            float3 ft=tx*fdx.x+ty*fdy.x,fv=tx*fdx.y+ty*fdy.y;
            float fw=rsqrt(max(1e-20,max(dot(ft,ft),dot(fv,fv))));
            float2 fg=(fsurf.xy-.5)*.94;
            float3 fn=normalize(plain+(fg.x*ft+fg.y*fv)*fw);
            float3 falbedo=cloth*(.37+1.2*fpig+.12*mottling);
            float fao=.6+.4*fsurf.z;
            float fgloss=saturate(.10+.21*(.6-fsurf.w));
            float3 sun=KeyDirection();
            float fd=saturate(dot(fn,sun)),frim=1-saturate(dot(fn,view));
            float3 flit=StudioDiffuse(falbedo,fn,fd)*fao*lerp(.72,1.06,saturate(.55+.55*fn.y));
            float3 fr=reflect(-view,fn),fenv=StudioReflection(fr,fgloss);
            float3 fh=view+sun;fh*=rsqrt(max(1e-6,dot(fh,fh)));
            float fpow=exp2(2+10*fgloss);
            float flobe=pow(saturate(dot(fn,fh)),fpow)*(fpow+2)*.125*fd;
            float3 fspec=fenv*(.04+.96*pow(frim,5))*fgloss
                +StudioKey*flobe*(.04+.96*pow(1-saturate(dot(fh,view)),5))*fgloss
                +fenv*frim*frim*.09*(.5+.5*falbedo);
            return flit+fspec;
        }
        float4 frag(Varying i, float face:VFACE):SV_Target
        {
            StudioPixel(i.world);
            float3 ray=i.world-_WorldSpaceCameraPos;
            float3 view=normalize(-ray);
            float3 n=i.detail.z>32.5?i.normal*rsqrt(max(1e-15,dot(i.normal,i.normal))):normalize(i.normal);
            // At the trapezius silhouette the interpolated normal can
            // turn past grazing while the triangle still faces us.
            // Flipping it there leaves a dark line across the slope.
            if(dot(n,view)<0){
                bool slope=i.anatomy.w<0 && i.anatomy.y>1.477 && i.anatomy.y<1.53 && i.rest.z<.016 && i.rest.z>-.065
                    && abs(i.rest.x)>.081 && abs(i.anatomy.x)<.176
                    && UnityWorldToObjectDir(view).z<.4;
                // A bent thigh can also turn through grazing inside its fold.
                bool thigh=i.anatomy.w<0 && i.rest.y>.62 && i.rest.y<1.0
                    && (i.rest.x<0?_LimbLift.z:_LimbLift.w)>.65;
                // The posterior dome also passes through grazing in profile.
                bool seat=_Sex>0 && i.anatomy.w<0 && i.rest.z<-.028 &&
                    i.anatomy.y>.91 && i.anatomy.y<1.07 && abs(UnityWorldToObjectDir(view).z)<.35;
                if(!(slope || thigh || seat) || face<0)n=-n;
            }
            float fabric=i.fabricSkin.x,skin=i.fabricSkin.y;
            float kind=i.detail.z;
            float2 uv=i.rest.xy+i.rest.z*float2(.68,-.24);
            float mottling=MaterialNoise(uv*27)-.5;
            float3 albedo=i.color.rgb;
            float gloss=i.color.a,ao=1;
            float briefsCover=0;
            float3 briefsCloth=0;
            float2 briefsFq=0,briefsFdx=0,briefsFdy=0;
            float3 briefsWx=0,briefsWy=0,briefsPlain=n;
            UNITY_BRANCH if(_Briefs>.5 && kind<.5 && i.anatomy.w<0){
                float dy=i.rest.y-_BriefsFrame.x;
                float qy=.92+dy*(dy<0?_BriefsFrame.y:_BriefsFrame.z);
                float dTop=.985-qy,dBot=qy-.80,dBand=qy-.966;
                float wTop=max(length(float2(ddx(dTop),ddy(dTop))),1e-5);
                float wBot=max(length(float2(ddx(dBot),ddy(dBot))),1e-5);
                float wBand=max(length(float2(ddx(dBand),ddy(dBand))),1e-5);
                float limb=saturate((-i.anatomy.w-_Tone)*.5);
                briefsCover=limb<.5?saturate(dTop/wTop+.5)*saturate(dBot/wBot+.5):0;
                briefsCloth=lerp(float3(52,53,57),float3(34,35,38),saturate(dBand/wBand+.5))/255;
                // Precompute derivatives uniformly across the whole body mesh so
                // skin (DermalLight/Pores/Relief) and cloth (Bump/tex2Dgrad) never
                // diverge across 2x2 pixel quads at the briefs edge or waist.
                briefsFq=uv/.16;
                briefsFdx=ddx(briefsFq);briefsFdy=ddy(briefsFq);
                briefsWx=ddx(i.world);briefsWy=ddy(i.world);
                fabric=0;skin=1;gloss=.24;
            }
            float2 chart=i.detail.xy;
            float eye=0,hair=0,coverage=1;
            float3 tangent=0;
            bool panel=kind>10.5;
            UNITY_BRANCH if(!panel && kind>6.5){
                float u=chart.x-.5,t=chart.y,seed=i.detail.w;
                float fibre=u*3+seed*52+sin(t*5+seed*25)*.33;
                float edge=abs(u+.034*sin(7*t+seed*31));
                float comb=cos(6.283*fibre)*saturate(1-fwidth(fibre));
                float alpha=smoothstep(.51,.22,edge)*(1-.43*t);
                if(kind>7.5){
                    float fade=frac(sin(floor(fibre)*417.37+seed)*413.4);
                    alpha+=comb*(.26+.35*t)-.11-.24*t*t;
                    alpha*=1-smoothstep(.64+.3*fade,.98,t);
                }
                float3 v=ddy(i.world)*ddx(u)-ddx(i.world)*ddy(u);
                tangent=v*rsqrt(max(1e-21,dot(v,v)));
                // Retain subpixel fibres with four-sample coverage.
                coverage=saturate((alpha-.04)*1.05);
                clip(coverage-.10);
                albedo*=(.52+.46*t)*(1+.32*comb);
                ao=.61+.36*t;gloss=.16;hair=1;
            }
            else if(!panel && kind>5.5){
                float2 pupil=chart-.063*view.xy*(1-saturate(dot(chart,chart)));
                float r=length(pupil);
                float fibres=MaterialNoise(normalize(pupil+.0001)*48+2*r);
                albedo=lerp(albedo,dot(albedo,float3(.299,.587,.114)),.32);
                albedo*=.30+fibres*.92;
                albedo=lerp(float3(.036,.027,.02),albedo,smoothstep(.36,.42,r));
                albedo*=1-.74*smoothstep(.80,1,r);
                float3 sclera=lerp(float3(.68,.63,.58),float3(.44,.265,.21),smoothstep(1.05,2.23,r));
                albedo=lerp(albedo,sclera,smoothstep(.95,1.02,r));
                albedo*=1-.52*smoothstep(.4,.99,i.detail.w)-.22*smoothstep(.28,.01,i.detail.w);
                gloss=.56;eye=1;
            }
            else if(!panel && (skin>.5 || kind>4.5)){
                skin=1; fabric=0;
                bool head=_NeckSkin.a>0;
                float3 bind=head?(i.rest-_NeckChart.xyz)*_NeckChart.w+float3(0,1.58,.01):i.rest;
                float3 base=head?_NeckSkin.rgb:i.color.rgb;
                float ring=head?smoothstep(1.48,1.527,bind.y):0;
                float3 plain=n;
                float3 pores=PoreSpace(bind);
                albedo=base;
                if(!head){
                    float4 grain=BodyPores(pores,i.world,n,.5,n);
                    albedo*=1+.18*(grain.w-.53)+.11*(grain.z-.76);
                    gloss*=.76+.25*(grain.w-.53)+.16*(grain.z-.76);
                }
                if(kind>4.5){
                    float3 pigment=lerp(tex2D(_Dermis0,chart).rgb,tex2D(_Dermis1,chart).rgb,_Sex);
                    float4 surface=tex2D(_DermalSurface,chart);
                    albedo*=lerp(1,pow(max(.04,pigment/float3(.84,.65,.54)),1.27),i.detail.w);
                    ao*=lerp(1,surface.z,i.detail.w);
                    gloss=lerp(gloss,.46-.27*surface.w,i.detail.w);
                    float uvJump=step(.15,max(length(ddx(chart)),length(ddy(chart))));
                    float dermalBump=lerp(1.22,.78,step(i.anatomy.y,1.49))*(1-uvJump);
                    n=Bump(n,i.world,chart,(surface.xy-.5)*dermalBump*i.detail.w);
                }
                if(i.anatomy.w<0 && kind<4.5 && dot(ray,ray)<36){
                    float limb=saturate((-i.anatomy.w-_Tone)*.5);
                    BodyRelief(i.anatomy.xyz,i.world,_Tone*(1-ring),limb,_Fold*(1-ring),n);
                    // The deltoid and the clavicle have different chart
                    // axes. Their interpolated height derivatives are
                    // unreliable over the upper fold of the shoulder.
                    float shoulder=smoothstep(1.38,1.46,bind.y)*smoothstep(.077,.132,abs(i.rest.x));
                    // Fade the chart transition in the moving fold.
                    if(kind<.5)ao=1-i.detail.w*(1-smoothstep(25,36,dot(ray,ray)));
                    n=normalize(lerp(n,plain,max(smoothstep(0,.015,1-ao),max(ring,head?shoulder:0))));
                    if(kind<.5 && i.detail.y>0){
                        float w=max(.0038,fwidth(i.detail.x));
                        float weight=i.detail.y*(1-smoothstep(31,36,dot(ray,ray)));
                        float u=(i.detail.x+.0007)/w;
                        float shade=exp(-u*u)*weight;
                        // Fade the short medial crease before the side.
                        float depth=.47+.26*(1-smoothstep(.030,.074,abs(i.rest.x)));
                        ao*=1-lerp(depth,.26,_Sex)*shade;
                        n=Relief(n,i.world,-.0017*shade);
                    }
                    // Short vertical depression on the abdominal chart.
                    if(_Sex>0 && kind<.5 && i.anatomy.z>.025 && abs(i.anatomy.x)<.035 && abs(i.anatomy.y-1.116)<.043){
                        float2 q=(i.anatomy.xy-float2(0,1.116))/float2(.0055,.0075);
                        q.y+=.11*q.x*q.x;
                        float pit=exp(-dot(q,q));
                        float rim=exp(-dot(q,q)*.27);
                        float fade=1-smoothstep(25,36,dot(ray,ray));
                        ao*=1-.67*pit*fade;
                        n=Relief(n,i.world,fade*(.0015*rim-.0055*pit));
                    }
                    if(head && bind.y>1.40){
                        float3 q=i.rest-_NeckChart.xyz+float3(0,1.58,_NeckChart.z);
                        q.x/=max(.5,_NeckProfile.x);
                        n=Relief(n,i.world,NeckRelief(q,.35+.56*_Tone));
                    }
                }
                else if(kind>4.5 && dot(ray,ray)<36){
                    if(i.anatomy.y>1.49){
                        if(i.anatomy.w>.1)
                            Complexion(i.anatomy.xyz,i.world,_Age,_Freckle,mottling,albedo,n,gloss,ao);
                    }
                    else{
                        // The hand's own surface fades in with its mask
                        // over the wrist, so no line marks where the
                        // forearm ends; the wrist keeps its bones.
                        // Palm() runs unconditionally here: Relief(),
                        // Coverage() and fwidth() inside it must never sit
                        // behind a k-dependent branch, or ddx()/ddy() split
                        // across the 2x2 quad at the wrist/palm boundary
                        // (dotted black line). Palm() folds the wrist bones
                        // (JointRelief) into its single Relief() call and
                        // blends its result by k itself.
                        float k=smoothstep(.1,.9,i.anatomy.w);
                        Palm(i.anatomy.xyz,i.cloth,i.world,mottling,base,k,albedo,n,gloss,ao);
                    }
                }
                if(head){
                    float4 dermal=DermalLight(bind,i.world,n,albedo,ao,lerp(gloss,.23,ring));
                    if(briefsCover>0)
                        dermal.rgb=lerp(dermal.rgb,BriefsClothLit(briefsPlain,view,briefsCloth,mottling,
                            briefsFq,briefsFdx,briefsFdy,briefsWx,briefsWy),briefsCover);
                    return StudioOutput(dermal);
                }
            }
            else if(kind>35.5){
                skin=0;fabric=1;
                Thermal(i.cloth,i.detail.y,i.world,albedo,n,gloss,ao);
            }
            else if(kind>34.5){
                skin=0;fabric=1;
                Equipment(i.cloth,i.detail,i.rest,i.world,view,albedo,n,gloss,ao,fabric);
            }
            else if(kind>33.5){
                skin=0;fabric=1;
                Woodland(i.cloth,i.detail.y,i.world,albedo,n,gloss,ao);
            }
            else if(kind>32.5){
                skin=0;fabric=1;
                Neoprene(i.cloth,i.detail.y,i.world,albedo,n,gloss,ao);
            }
            else if(kind>19.5){
                skin=0;fabric=kind>25.5 && kind<27.5?0:1;
                PanelMaterial(i.cloth,i.detail,i.world,albedo,n,gloss,ao);
            }
            else if(kind>.5 || fabric>.5){
                float item=round(kind-10);
                float k=panel?(item==5?2:item-1):max(0,kind-1);
                fabric=1;
                float2 id=float2(fmod(k,2),1-floor(k*.5));
                float2 q=uv/.16;
                float2 tc=.5*(id+frac(q));
                float2 dx=ddx(q)*.5,dy=ddy(q)*.5;
                float4 surface=tex2Dgrad(_TextileSurface,tc,dx,dy);
                float3 pigment=tex2Dgrad(_Textile,tc,dx,dy).rgb;
                n=Bump(n,i.world,q,(surface.xy-.5)*.94);
                albedo*=.37+1.2*pigment+.12*mottling;
                ao=.6+.4*surface.z;
                gloss=saturate(gloss+.21*(.6-surface.w));
                if(panel){
                    float grain=tex2D(_SkinGrain,uv*7.3).w;
                    Tailoring(item,i.detail.xyw,i.world,grain,mottling,albedo,n,gloss,ao);
                }
            }
            // Keep highlights on the fibre tips, off the scalp.
            float root=skin*smoothstep(1.691,1.731,i.anatomy.y)*(1-smoothstep(.13,.37,albedo.r));
            gloss*=1-.86*root;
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
            if(kind>32.5){
                // Charlie microfibre distribution with a Neubelt visibility term.
                float sin2=max(0,1-dot(n,h)*dot(n,h));
                float sheen=(4.5/6.283185)*pow(sin2,1.25);
                float nv=1-rim;
                float vis=.25/max(.035,diffuse+nv-diffuse*nv);
                spec+=StudioKey*sheen*vis*diffuse*albedo*.28*fabric;
                // Mask the broad sky reflection under the fasteners
                // as well as diffuse light. The carrier finish index
                // follows the Field page in OffshoreCut.Finish.
                if(kind>34.5 && kind<35.5 && i.detail.w>16.5){
                    float exposed=saturate(ao);
                    if(i.detail.w>24.5){
                        // Rolled steel. Broad facets catch the horizon
                        // between the small glints on the worn bevels.
                        float3 metalTint=lerp(float3(.82,.88,.96),albedo,.24);
                        float bevel=pow(saturate(dot(n,h)),32)*diffuse;
                        float coating=smoothstep(.57,.71,gloss);
                        float sky=lerp(.18,.47,coating);
                        spec=spec*2.3+metalTint*(env*sky+StudioKey*(.22*bevel));
                        lit*=.42;
                    }
                    else if(i.detail.w>23.5){
                        // Rough moulded acetal. Suppress the sharp lobe
                        // on the flat socket. The radiused edges show
                        // a broader directional shoulder at grazing angles.
                        float glancing=smoothstep(.045,.62,rim);
                        float broad=pow(saturate(dot(n,h)),9)*diffuse;
                        float moulded=lerp(.14,1,glancing);
                        spec=spec*(.13+.60*glancing);
                        spec+=StudioKey*(.032*broad*moulded);
                        spec+=env*(.018*glancing);
                    }
                    spec*=.13+.87*exposed;
                }
                else if(kind>33.5 && kind<34.5)
                    spec*=.16+.84*saturate(ao*1.22);
                else if(kind>34.5 && fabric<.1 && gloss>.55)
                    spec*=lerp(1,2.4,gloss);
            }
            if(hair>.5){
                // Kajiya-Kay reflection along the fibre rather than
                // along the flat normal of the strip supporting it.
                float th=dot(tangent,h);
                float lobe=pow(saturate(1-th*th),27);
                spec=env*.008+StudioKey*(.014*lobe)*(.36+albedo);
            }
            if(eye>.5){
                float2 gleam=chart-float2(-.29,.37);
                spec*=.44;
                spec+=StudioGleam()*float3(1.55,1.55,1.64)*exp(-dot(gleam,gleam)*64);
                spec+=.085*StudioGleam()*smoothstep(.34,.75,r.y);
            }
            lit+=spec*(1-.87*root);
            if(briefsCover>0)
                lit=lerp(lit,BriefsClothLit(briefsPlain,view,briefsCloth,mottling,
                    briefsFq,briefsFdx,briefsFdy,briefsWx,briefsWy),briefsCover);
            if(kind>34.5)lit=clamp(lit,0,4);
            return StudioOutput(float4(lit,hair>.5?coverage:1));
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
            #pragma multi_compile_shadowcaster
            #define CHARACTER_BUILTIN_SHADOW
            #include "SceneLighting.cginc"
            ENDHLSL
        }
    }
}
