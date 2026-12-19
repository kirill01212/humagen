// Garment charts. Warp runs from cuff to armhole, or from hem to
// neckline. Mip and anisotropy derivatives use the unwrapped chart.
// A raised lip with a short shadowed valley along the tension line.
float PleatSection(float distance,float width)
{
    float d=distance/width;
    float lip=d-1.32;
    return .68*exp2(-lip*lip)-exp2(-1.6*d*d);
}

void PanelMaterial(float4 chart,float4 detail,float3 world,inout float3 albedo,
                   inout float3 n,inout float gloss,inout float ao)
{
    float kind=round(detail.z);
    float2 uv=chart.xy;
    float2 metric=uv;
    float shell=kind==21,vest=kind==22;
    float metal=kind==27,poly=kind==26;
    float tape=kind==25,zip=kind==24;

    // Once one pixel spans several millimetres, retain the major folds
    // and colour blocks. Individual fibres and stitches are sub-pixel.
    float depth=abs(dot(UNITY_MATRIX_V[2].xyz,world-_WorldSpaceCameraPos));
    float footprint=2*depth/max(1,_ScreenParams.y*abs(UNITY_MATRIX_P[1][1]));
    float lod=smoothstep(.0034,.0052,footprint);
    float3 distant=albedo;
    float distantAO=ao;
    float distantGloss=gloss;
    UNITY_BRANCH if(lod>0){
        if(detail.x>.5){
            bool arm=detail.x>1.5;
            float2 map=arm?float2(.5+.5*uv.x/.185,(uv.y+(detail.x>2.5?-.067:.32))/.54):
                float2(.5*uv.x/.464,(uv.y+.049*shell+.12*vest)/.54);
            float4 folds=tex2Dlod(_CutFolds,float4(clamp(map,
                float2(arm?.503:.003,.004),float2(arm?.997:.497,.996)),0,3));
            float response=(vest>.5?.48:shell>.5?1.36:1)*detail.w;
            distantAO*=saturate(1-response*(1-folds.b));
            distant*=.94+.23*response*(folds.a-.44);
            if(shell>.5){
                float high=arm?.37+.018*cos(uv.x*24):.348+.035*cos(uv.x*18);
                float yoke=smoothstep(high-.006,high+.006,uv.y)*detail.w;
                distant*=lerp(1,float3(.47,.57,.59),yoke);
                distantGloss+=.052+.095*yoke;
            }
        }else if(kind==30){
            distant=lerp(distant*.94,float3(.09,.115,.122),smoothstep(.381,.388,uv.y));
        }else if(kind==31){
            distant=lerp(distant,float3(.49,.48,.41),1-smoothstep(.037,.043,uv.y));
            distant=lerp(distant,float3(.108,.126,.129),1-smoothstep(.017,.022,uv.y));
        }else{
            distantAO*=.92;
            if(metal+poly>.5)distantGloss=metal>.5?.76:.38;
        }
        distantAO*=.96*(1-.35*(1-smoothstep(.06,.35,abs(detail.y-.5)))-.22*detail.y);
        UNITY_BRANCH if(lod>=1){
            albedo=distant;
            gloss=distantGloss;
            ao=distantAO;
            return;
        }
    }
    float3 coarseNormal=n;
    float2 atlas=kind==20 || kind==28 || kind==23?float2(0,1):
        kind==21 || kind==30?float2(1,1):float2(0,0);
    float2 q=metric/(shell>.5?.068:.086);
    float2 tc=.5*(atlas+frac(q));
    float2 dx=ddx(q)*.5,dy=ddy(q)*.5;
    float4 surface=tex2Dgrad(_TextileSurface,tc,dx,dy);
    float pigment=tex2Dgrad(_Textile,tc,dx,dy).r;
    float dust=MaterialNoise(metric*17.2)-.5;
    float noise=MaterialNoise(metric*224)-.5;
    float warp=cos(6.28318*(metric.x*554+metric.y*74))*saturate(1-fwidth(metric.x)*840);
    float weft=sin(6.28318*metric.y*652)*saturate(1-fwidth(metric.y)*1000);
    float wear=0,relief=0,thread=0;
    float x=uv.x,y=uv.y;
    float dist=min(chart.z,chart.w);
    float seam=0;
    float lining=detail.y;
    float rim=1-smoothstep(.06,.35,abs(lining-.5));
    float normalStrength=.55;
    float edge=0;
    if(detail.x>.5){
        bool sleeve=detail.x>1.5;
        float hem=sleeve?(detail.x>2.5?.037:.025):.014;
        float seamLine=chart.w-hem;
        float2 patternUV=sleeve?float2(.5+.5*uv.x/.185,(uv.y+(detail.x>2.5?-.067:.32))/.54):
            float2(.5*uv.x/.464,(uv.y+.049*shell+.12*vest)/.54);
        float4 fold=tex2D(_CutFolds,clamp(patternUV,float2(sleeve?.503:.003,.004),float2(sleeve?.997:.497,.996)));
        float pressure=(fold.a-.44)*1.92;
        float chartWeight=detail.w;
        float response=(vest>.5?.48:shell>.5?1.36:1)*chartWeight;
        n=Bump(n,world,patternUV,(fold.xy-.5)*2.36*response);
        ao*=saturate(1-response*(1-fold.b));
        ao*=1-.21*chartWeight*saturate(-pressure);
        float press=pressure*response;
        // Folds fan out from the armhole and die away before the
        // placket. The shorter sleeve gathers at the ribbed cuff.
        if(vest<.5){
            float gather;
            if(sleeve){
                float span=x-.102;
                float pull=y-hem-.043-.37*span-2.7*span*span;
                gather=PleatSection(pull,.011)+.63*PleatSection(pull-.032+.22*span,.008);
                gather*=smoothstep(.01,.03,y-hem)*(1-smoothstep(.035,.096,abs(span)));
            }else{
                float span=x-.232;
                float side=1-smoothstep(.041,.195,abs(span));
                float pull=y-.262+.44*abs(span)+1.42*span*span;
                float tuck=y-.111-.016*sin(27*span)-.19*span;
                gather=side*(PleatSection(pull,.014)+.55*PleatSection(pull-.042+.29*span,.011));
                gather+=smoothstep(.025,.094,x)*(.67*PleatSection(tuck,.012)
                    +.42*PleatSection(tuck+.038+.09*span,.008));
            }
            gather*=chartWeight*(shell>.5?1.13:kind==28?.82:1);
            relief+=.0029*gather;
            ao*=1-.14*saturate(-gather);
        }
        float band=Coverage(seamLine)*chartWeight;
        float panel=abs(chart.z-.019);
        thread=Thread(seamLine,x)+Thread(seamLine+.0034,x)*.67+Thread(panel,y);
        seam=Coverage(abs(seamLine+.002)-.0018)+Coverage(panel-.0016);
        thread*=chartWeight;
        seam*=chartWeight;
        relief-=seam*.00092;
        ao*=1-.115*seam-.14*band-.105*saturate(-press);
        float light=.94+.124*press+.06*noise;
        // Waxed yoke and turnover at the high point of each rain panel.
        // Use the grain direction of that piece for both rows of stitching.
        if(shell>.5){
            float h=sleeve?.37+.018*cos(x*24):.348+.035*cos(x*18);
            float yokeSeam=y-h;
            float yoke=smoothstep(-.002,.002,yokeSeam);
            float contrast=chartWeight*yoke;
            albedo=lerp(albedo,albedo*float3(.47,.57,.59),contrast);
            float welt=Coverage(abs(yokeSeam)-.002)*chartWeight;
            thread+=chartWeight*(Thread(yokeSeam-.004,x)+Thread(yokeSeam+.005,x));
            ao*=1-.23*welt;
            gloss+=.095*contrast;
            relief+=.0016*welt;
            if(sleeve){
                float elbow=smoothstep(.069,.087,x)*smoothstep(.045,.041,abs(y-.223));
                albedo*=1-.22*elbow;
                ao*=1-.14*elbow;
                thread+=Thread(abs(y-.223)-.041,x)*smoothstep(.07,.08,x);
            }
        }
        albedo*=light;
        if(sleeve){
            albedo*=1-.135*band;
            float piping=Coverage(abs(seamLine+.007)-.00165);
            albedo=lerp(albedo,float3(.68,.48,.27),piping*.78*chartWeight);
        }
        wear=.48*band+.56*seam+.19*press;
        if(vest>.5 && chartWeight>.001){
            float channel=abs(frac(x/.115+.5)-.5)*.115;
            float dart=Coverage(channel-.0013)*chartWeight;
            relief+=.004*chartWeight*smoothstep(.001,.023,channel);
            ao*=1-.13*chartWeight*(1-smoothstep(0,.016,channel));
            albedo*=1-.29*dart;
            thread+=chartWeight*Thread(channel-.003,y);
        }
    }else if(kind==30){
        // Diagonal twill. The rolled hem and the waistband are
        // measured from the trouser chart, even during knee flexion.
        float belt=smoothstep(.381,.388,y),hem=1-smoothstep(.031,.038,y);
        float pocket=1-smoothstep(.04,.075,abs(x-.135));
        float used=saturate(.55*hem+.25*pocket+.42*dust+.13*noise);
        float side=abs(x-.144);
        float off=abs(y-.033);
        float ridge=sin(6.283*(x-y*.51)*397)*saturate(1-500*(fwidth(x)+fwidth(y)));
        float fold=y+.021*sin(34*x+8*y)-.07*x;
        float gather=(1-smoothstep(.08,.181,y))*sin(121*fold+1.6*dust);
        relief=.0015*gather+.00037*ridge-.0016*Coverage(side-.003);
        thread=Thread(off-.003,x)+Thread(side-.004,y)+Thread(chart.w-.012,x);
        ao*=1-.18*Coverage(side-.003)-.095*gather-.17*pocket*(1-smoothstep(.17,.24,y));
        albedo*=.94+.125*ridge+.085*gather+.09*dust;
        albedo=lerp(albedo,float3(.106,.137,.145)*(.84+.17*ridge),belt);
        // Slash pocket, bartacks and lapped fly on the front leg.
        float front=1-smoothstep(.091,.125,x);
        float opening=y-.32+.78*(x-.064);
        float slit=Coverage(abs(opening)-.0052)*front*smoothstep(.01,.021,x);
        float piping=Coverage(abs(opening-.006)-.0019)*front;
        float zip=abs(x-.044+.018*saturate((y-.269)*10));
        float overlap=smoothstep(.237,.275,y)*(1-belt)*Coverage(zip-.003);
        ao*=1-.59*slit-.31*overlap;
        thread+=front*Thread(opening+.009,x)+Thread(zip-.005,y)*smoothstep(.241,.263,y)*(1-belt);
        relief+=.0025*piping-.003*slit-.0015*overlap;
        float seam=abs(y-.038);
        float hemstitch=Coverage(seam-.002)+Coverage(abs(y-.049)-.001);
        albedo*=1-.22*hemstitch-.27*hem;
        float2 foldUV=float2(.5*saturate(x/.248),saturate((.406-y)/.54));
        float4 folds=tex2D(_CutFolds,foldUV);
        n=Bump(n,world,foldUV,(folds.xy-.5)*(1-belt)*2.1);
        ao*=1-(1-belt)*(.91*(1-folds.z)+.15*saturate(.5-folds.a));
        albedo*=1+.24*(folds.a-.46)*(1-belt);
        wear=used*.91+.22*hemstitch+.36*piping;
        normalStrength=.89;
    }else if(kind==31){
        float rubber=1-smoothstep(.037,.043,y);
        float sole=1-smoothstep(.017,.022,y);
        float groove=Coverage(abs(y-.029)-.0017);
        float toe=1-smoothstep(.036,.062,x);
        float tread=Coverage(abs(frac((x+y*.32)*80)-.5)*.0125-.0011);
        float3 gum=float3(.536,.52,.445)*(.95+.1*noise);
        gum*=1-.27*groove;
        gum=lerp(gum,float3(.114,.134,.136)*(.94-.37*tread),sole);
        albedo=lerp(albedo,gum,rubber);
        float collar=Coverage(abs(y-.108)-.007);
        float foxing=Coverage(abs(y-.052-.047*sin(x*22))-.004)*(1-toe);
        albedo*=1-.43*collar-.39*foxing;
        albedo=lerp(albedo,albedo.bgr*.7,.43*(1-rubber));
        gloss=lerp(.24,.43,rubber);
        thread=Thread(y-.049,x)+Thread(y-.111,x);
        relief-=.0013*groove+.0016*sole*tread;
        ao*=1-.22*toe*smoothstep(.042,.061,y);
        wear=.57*rubber+.16*toe;
        normalStrength=.75-.49*rubber;
    }else{
        edge=1-smoothstep(.0005,.004,dist);
        thread=Thread(chart.w-.003,x)+Thread(chart.z-.003,y);
        relief+=.0012*edge;
        ao*=.85+.15*edge;
        wear=.4+.37*edge;
        if(tape+zip>.5){
            float rib=cos((zip>.5?1900:2710)*y)*saturate(1-320*fwidth(y));
            albedo*=.89+.12*rib;
            if(zip>.5){
                float teeth=Coverage((x>.017?abs(x-.0155):abs(x-.0085))-.0025);
                albedo=lerp(albedo,float3(.50,.48,.423)*(.86+.27*rib),teeth);
                gloss+=.35*teeth;
                relief+=.0012*teeth*(1+.54*rib);
            }
        }
        if(metal+poly>.5){
            normalStrength=.07;
            albedo*=.9+.22*edge;
            gloss=metal>.5?.76:.38;
            thread=0;
        }
    }
    float faded=1-smoothstep(.001,.006,fwidth(x)+fwidth(y));
    n=Bump(n,world,q,(surface.xy-.5)*normalStrength);
    ao*=.77+.23*surface.z;
    albedo*=1+.23*(pigment-.52)+.048*dust+.09*noise+.052*(warp+weft);
    albedo+=float3(.033,.031,.025)*saturate(wear+.075*dust);
    thread=saturate(thread)*faded;
    albedo=lerp(albedo,float3(.75,.70,.58),thread*.39);
    relief+=.00047*thread;
    n=Relief(n,world,relief*faded);
    gloss=saturate(gloss+(.052*shell+.22*(.58-surface.w))*(1-poly-metal));
    ao*=1-.35*rim-.22*lining;
    albedo=lerp(albedo,distant,lod);
    gloss=lerp(gloss,distantGloss,lod);
    ao=lerp(ao,distantAO,lod);
    n=normalize(lerp(n,coarseNormal,lod));
}
