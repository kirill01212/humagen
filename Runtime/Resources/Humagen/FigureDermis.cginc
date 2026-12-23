// Relief at the scale a portrait resolves: follicle openings, the net of
// furrows between them and the domes of the plateaus.
// The same projections as Pores; the slope is the true tangent of the tilt.
float4 Micro(float3 coord,out float3 slope)
{
    float3 dx=ddx(coord),dy=ddy(coord);
    float3 area=cross(dx,dy);
    float3 w=area*area;
    w/=max(1e-20,w.x+w.y+w.z);
    w=max(0,w*w-.008);
    w/=max(.0001,w.x+w.y+w.z);
    dx*=.6; dy*=.6;
    float4 side=float4(.5,.5,.75,.5),top=side,front=side;
    UNITY_BRANCH if(w.x>0)side=tex2Dgrad(_SkinMicro,coord.zy+.39,dx.zy,dy.zy);
    UNITY_BRANCH if(w.y>0)top=tex2Dgrad(_SkinMicro,coord.xz+1.72,dx.xz,dy.xz);
    UNITY_BRANCH if(w.z>0)front=tex2Dgrad(_SkinMicro,coord.xy,dx.xy,dy.xy);
    slope=2*float3((front.r-.5)*w.z+(top.r-.5)*w.y,
                   (front.g-.5)*w.z+(side.g-.5)*w.x,
                   (side.r-.5)*w.x+(top.g-.5)*w.y);
    return side*w.x+top*w.y+front*w.z;
}

// The front chart is a .192 m square in head space, independent of
// HM08's UV islands. Filter *irradiance*, before adding surface glints.
// The 3D distance term prevents light leaking through the nose or lips.
float3 SkinTransport(float3 p,float3 n,float3 sun,float front,out float occlusion,out float visibility)
{
    float2 uv=(p.xy+float2(96,0))/192;
    float3 centre=DiffuseProfile(dot(n,sun));
    float3 sum=centre,weight=1;
    visibility=1;
    occlusion=1;
    float valid=front*smoothstep(.07,.58,n.z)*smoothstep(190,181,p.y);
    UNITY_BRANCH if(valid>.001){
        float cavity=0;
        // Two rings over the diffusion profile, in millimetres.
        float2 dir=float2(.895,.446);
        [unroll] for(int j=0;j<12;j++){
            float2 d=dir*(j<6?1.06:3.21);
            float4 tap=tex2Dlod(_DermisChart,float4(uv+d/192,0,0));
            float3 delta=float3(d,tap.w-p.z);
            float distance2=dot(delta,delta);
            float3 w=exp2(-distance2*float3(.129,.49,.97))*saturate(dot(n,tap.xyz)*1.5);
            sum+=w*DiffuseProfile(dot(tap.xyz,sun));
            weight+=w;
            cavity+=saturate(dot(n,delta)*rsqrt(.25+distance2)-.076)*smoothstep(88,13,distance2);
            dir=float2(.5*dir.x-.8660254*dir.y,.8660254*dir.x+.5*dir.y);
            if(j==5)dir=float2(.5547,.83205);
        }
        occlusion-=valid*min(.48,.125*cavity);
        // A soft cone from the skin to the sun resolves local shadows
        // in fine features, including the alar fold.
        float occ=0;
        [unroll] for(int k=1;k<=10;k++){
            float reach=k*(1.18+.30*k);
            float3 q=p+sun*reach;
            float z=tex2Dlod(_DermisChart,float4(uv+sun.xy*(reach/192),0,0)).w;
            occ=max(occ,smoothstep(.46,1.32+.105*reach,z-q.z));
        }
        visibility-=.77*valid*occ;
    }
    float3 transported=lerp(centre,sum/weight,valid);
    // The wider red profile continues a little into cast shadow.
    return transported*lerp(float3(.24,.093,.045),1,visibility);
}

float Gaussian(float x,float width)
{
    x/=width;
    return exp(-x*x);
}

// Normal and micro-occlusion of an incised line with a raised border.
// Coordinates, width and depth are in mm. No view-dependent height
// derivatives, so fine creases rotate and blink with the skin.
void Groove(inout float3 map,float distance,float2 axis,float width,float depth)
{
    float q=distance/width;
    float h=exp(-q*q),rim=exp(-.24*q*q);
    float slope=depth/width;
    map.xy+=axis*(slope*q*(.19*rim-2.25*h));
    map.z+=slope*(h-.11*rim);
}

float3 Folds(float2 xy,float2 socket,float2 wing,float2 corner,float lip,float phase)
{
    float side=xy.x<0?-1:1;
    float x=abs(xy.x),y=xy.y;
    float age = .03 + .95 * pow(saturate(_Age), 1.30);
    float sideAge = age*(1+.14*sin(side*7+phase));
    float2 d=float2(x-abs(socket.x),y-socket.y);
    float3 map=0;
    // Tear trough and two fine dynamic folds. Follow the orbital rim
    // rather than a fixed band across both eyes.
    float tear=d.y+11.2+.16*d.x-.012*d.x*d.x;
    float2 arc=float2(.16-.024*d.x,1);
    float span=Gaussian(d.x+1,14);
    float wave=.19*sin(x*.82+phase)+.22*sin(x*.38+side);
    Groove(map,tear+wave*.58,arc,1.65,(.06+.34*sideAge)*span);
    Groove(map,tear-2.31+.51*wave,arc,.48,.13*sideAge*span);
    Groove(map,tear+2.02+wave,arc,.46,.12*sideAge*Gaussian(d.x-2,10));
    // Supratarsal crease: a sharp fold over a broader shadow above the
    // upper margin. It follows the margin arc and smooths out in a blink.
    float open=1-_EyeMotion.z;
    float crease=d.y-(9.4+1.2*_Sex)+.015*d.x*d.x-.05*d.x+.25*wave;
    float creaseSpan=Gaussian(d.x+.5,11.5)*open;
    Groove(map,crease,float2(.03*d.x-.05,1),.55,.28*creaseSpan);
    Groove(map,crease+1.1,float2(.03*d.x-.05,1),1.8,.13*creaseSpan);
    float temple=smoothstep(10,17,d.x)*smoothstep(34,18,d.x);
    [unroll] for(int j=0;j<3;j++){
        float angle=(j-1)*.29-.14+side*.036;
        Groove(map,d.y-.18-(d.x-11)*angle+wave,float2(-angle,1),.43,
               sideAge*temple*(.093+.04*sin(phase+j+side)));
    }
    // Fine horizontal forehead lines and the glabellar pair. No line
    // crosses the whole forehead and no two have the same strength, length
    // or place: each takes its own from the face.
    float forehead=d.y+.0022*x*x+.51*sin(.15*xy.x+phase)+wave;
    [unroll] for(int k=0;k<6;k++){
        float key=frac(sin(k*12.9898+phase*3.1)*43758.5453),place=frac(key*7.13+.37);
        float taper=Gaussian(xy.x-46*(place-.5),14+22*key)*(.70+.30*sin(.23*xy.x+k*3+phase));
        float level=26.5+4.1*k+1.7*sin(k*2.3+phase)+.9*sin(x*.16+k*1.7);
        Groove(map,forehead-level,float2(.0044*x,1),.31+.10*place,taper*sideAge*(.100+.210*key));
    }
    Groove(map,x-3.8-.105*(d.y-19)+.36*sin(.54*d.y+phase),float2(1,-.105),
           .83,.19*sideAge*Gaussian(d.y-19,8));
    // Wing to commissure. Widen and fade the fold below the mouth.
    float t=saturate((wing.y+3-y)/max(8,wing.y-corner.y+10));
    float spread=abs(corner.x)+2-abs(wing.x);
    float slope=spread*(1.65-1.30*t)/max(8,wing.y-corner.y+10);
    float fold=x-abs(wing.x)-spread*t*(1.65-.65*t);
    float taperFold=smoothstep(0,.18,t)*smoothstep(1,.52,t);
    float strength=(.21+.45*sideAge)*taperFold;
    // Older skin has a deeper fold at the alar attachment. Let it
    // disappear before the corner, where the lip has its own crease.
    strength*=1+1.62*smoothstep(.75,1,_Age)*Gaussian(t-.25,.14);
    Groove(map,fold,float2(1,slope),1.68+1.31*t,strength);
    Groove(map,fold+.16*wave,float2(1,slope),.47,strength*.21);
    Groove(map,fold-3.21-.36*wave,float2(1,slope),.62,strength*.15*age);
    Groove(map,x-abs(corner.x)+.32*(y-corner.y),float2(1,.32),1.21,
           .31*sideAge*Gaussian(y-corner.y+3.4,5.1));
    // Vermilion ridges change direction around the cupid's bow.
    // Each furrow is short: it starts and ends inside one lip, at its
    // own height, depth and distance from its neighbours.
    float h=y-1000*(_LipAxis-1.54);
    float coord=x-.026*h*x+wave+.19*sin(h*.91+x);
    [unroll] for(int f=0;f<2;f++){
        float pitch=f==0?.70:1.62;
        float run=coord*pitch+(.17*sin(coord*1.31+phase)+.07*sin(coord*2.9+1.7*phase))*(1+f)+phase*(1+.3*f)+7.7*step(0,h);
        float id=floor(run)+31*f+17*side;
        float key=frac(sin(id*127.1)*43758.5453),place=frac(key*17.3+.21);
        float middle=h<0?-1.4-5.2*place:.9+3.4*place;
        float reach=f==0?2.2+3.0*key:1.1+1.6*key;
        float depth=1.3*(f==0?.060+.100*key:.026+.045*key)*Gaussian(h-middle,reach);
        // The film bends light across a furrow; only a little pigment
        // gathers in it, so it does not print as a dark dash.
        float3 furrow=0;
        Groove(furrow,(frac(run)-.5)/pitch,float2(1,-.026*x),f==0?.20:.13,lip*depth);
        map.xy+=furrow.xy;
        map.z+=.45*furrow.z;
    }
    map.x*=side;
    return map;
}

// Use the broad diffuse field for subsurface light. Pore slopes
// perturb the film in head space, independent of UV seams and gaze.
float4 FaceSkin(Varying i)
{
    float3 p=(i.jointRest-float3(0,1.54,0))*1000;
    float2 socket=p.x<0?_Sockets.xy:_Sockets.zw;
    float2 wing=p.x<0?_Wings.xy:_Wings.zw;
    float2 corner=p.x<0?_Corners.xy:_Corners.zw;
    float2 chart=i.detail.xy;
    float3 pigment;
    UNITY_BRANCH if(_Sex<=0)pigment=tex2D(_Dermis0,chart).rgb;
    else if(_Sex>=1)pigment=tex2D(_Dermis1,chart).rgb;
    else pigment=lerp(tex2D(_Dermis0,chart).rgb,tex2D(_Dermis1,chart).rgb,_Sex);
    float4 surface=tex2D(_DermalSurface,chart);
    float mask=i.detail.w;
    float3 tint=pigment/float3(.84,.65,.54);
    tint *= .94 + .06 * tint;
    tint = lerp(tint, clamp(tint, .80, 1.11), mask * .63);
    float3 dye=i.color.rgb*lerp(1,tint,mask);
    dye*=lerp(NeckShade(i.jointRest),1,mask);
    float frontal=saturate(i.anatomy.z);
    float x=abs(p.x);
    float2 orbit=float2(x-abs(socket.x),p.y-socket.y);
    float h=p.y-1000*(_LipAxis-1.54)+1.31;
    float2 oral=LipChart(chart);
    float span=abs(oral.y)/43;
    float lower=smoothstep(-6,6,oral.x);
    // The dip between the peaks of the upper lip and the taper
    // towards each corner are part of the material, even in profile.
    float bow=1.65*Gaussian(span-.30,.21);
    float height=lerp(24.5+bow,26.1,lower);
    float roll=oral.x/height;
    float radius=roll*roll+span*span;
    float lip=smoothstep(1.22,.74,radius);
    float inner=smoothstep(.65,.30,radius);
    float cornerWeight=smoothstep(.45,.95,span);
    float4 field=tex2D(_FaceField,i.anatomy.xy);
    float eyelid=frontal*Gaussian(orbit.x,16)*Gaussian(orbit.y,7.2);
    float underEye=frontal*Gaussian(orbit.x+2,18)*Gaussian(orbit.y+9,5.3);
    float ao=lerp(1,surface.z,mask)*(1-.045*eyelid-.016*underEye);
    float forehead=smoothstep(.64,.78,i.anatomy.y);
    float border=lip*(1-.73*cornerWeight);
    float moisture=border*(.09+.34*lower)*(1-.39*_Age);
    float groove=frontal*Gaussian(h+12.4,3.1)*Gaussian(x,13.7);
    float contact=inner*(1-.5*cornerWeight);
    ao*=1-.179*groove-.31*contact;
    float nose=Gaussian(p.x,11)*Gaussian(p.y-wing.y-12,26);
    float malar=Gaussian(orbit.x-10,17)*Gaussian(orbit.y+18-.23*orbit.x,11);
    float bridge=Gaussian(x,15)*Gaussian(p.y-socket.y-14,14);
    float oil = frontal * saturate(.20 * field.a + .19 * forehead + .36 * malar + .46 * nose + .28 * bridge + .32 * eyelid);
    float coverage=saturate((i.detail.z-5.25)*8);
    dye+=frontal*field.r*float3(.017,-.009,-.013);
    // The lower lid hollow is darker and slightly violet, not red.
    dye*=1-eyelid*float3(.006,.014,.012)-underEye*float3(.016,.014,.004);
    dye*=1-groove*float3(.042,.066,.045);
    // The broad lip tint on the vertices also reaches the surrounding
    // skin. Confine the saturated part to the actual vermilion. Both
    // lips share a pigment, with slightly greater density on the upper lip.
    float lipTint=_LipBase.w;
    float3 bloodTone=float3(.037,-.063,.024)+float3(.040,-.056,-.009)*lipTint;
    float3 vermilion=_LipBase.rgb+bloodTone*(1.13-.32*lower)*(1-.19*_Age);
    dye=lerp(dye,vermilion,.74*border);
    float brow=i.brow.y*smoothstep(1.22,.31,abs(i.brow.x))*smoothstep(58,47,abs(p.x));
    dye=lerp(dye,dot(dye,float3(.299,.587,.114)),.22*brow)*(1-.50*brow);
    float relief = 1 + .55 * dot((surface.xy - .5) * mask, i.fabricSkin.xy);
    // Crossfade the projected neck grain into the facial relief.
    // Keep the mobile lid smoother than the cheek.
    // The moist slope of the lower lid margin has no pores or creases.
    float margin=i.diffusion.z;
    float fine=i.color.a*smoothstep(.0,.72,mask)*(.62+.37*_Age-.31*eyelid-.11*lip)*(1-.85*margin);
    float3 tilt=0;
    float sheen=1;
    float3 ridges=0;
    float3 slope=0;
    float cavity=1;
    UNITY_BRANCH if(fine>0){
        float3 gradient;
        // A second pitch lets individual pits survive below one pixel.
        float4 grain=Pores(i.rest,gradient);
        float3 pits;
        float4 coarse=Pores(.57*i.rest+_Freckle*13,pits);
        gradient+=pits*(.64+.45*oil);
        float phase=19*_Freckle;
        ridges=Folds(p.xy,socket,wing,corner,border,phase)*frontal*i.color.a*(1-coverage);
        float broken=MaterialNoise(p.xy*.76+phase);
        ridges *= .82 + .28 * broken;
        // Haemoglobin and occlusion modulate both sides of the crease.
        float stain=clamp(ridges.z,-.075,.54);
        dye *= 1 - stain * float3(.085, .115, .110);
        // A sparse population of individual pigment spots on top
        // of the lower-frequency colour variation. Keep each ellipse
        // wholly inside its own cell, with a different centre and tilt.
        float2 grid=p.xy/8+phase;
        float2 cell=floor(grid);
        float chance=GrainHash(cell);
        float2 offset=float2(GrainHash(cell+19.9),GrainHash(cell+75.4))-.5;
        float2 mark=(frac(grid)-.5-.54*offset)*8;
        mark.x+=.65*offset.y*mark.y;
        float radius=.36+.69*GrainHash(cell+14.3);
        float pigmentSpot=smoothstep(1.48,.31,length(mark*float2(1,1.18))/radius);
        float2 spotUV=p.xy+.31*float2(sin(.42*p.y),sin(.53*p.x));
        float blood=MaterialNoise(spotUV*.11+phase)-.5;
        float motes=MaterialNoise(spotUV*.45+phase);
        float fleck=smoothstep(.71,.97,motes+.17*blood);
        // Vary the diameter and the density independently. Keep the
        // larger pigment islands sparse, with most over the malar crest.
        float region=saturate(.20+.88*malar+.41*nose-.44*lip-.65*eyelid-.45*underEye);
        float freckleChance = smoothstep(.84, .97, _Freckle) * smoothstep(.42, .72, i.color.r);
        float ageSpots = smoothstep(.45, .95, _Age) * .25;
        float freckling = saturate(.006 + .022 * malar + .012 * _Age);
        float moles=pigmentSpot*smoothstep(1-freckling,1,chance);
        dye*=1-frontal*fine*region*moles*float3(.13,.17,.18);
        float islands=MaterialNoise(.074*spotUV.yx+phase*2);
        float spots=MaterialNoise(.29*spotUV+phase*.53+1.1*blood);
        float freckles = region * (fleck * .65 * freckleChance + smoothstep(.82, .97, spots) * smoothstep(.42, .70, islands) * ageSpots);
        float vessels=(MaterialNoise(.21*spotUV+.9*phase)-.5)*(.29+.86*malar+.47*nose);
        dye *= 1 + frontal * fine * vessels * float3(.020, -.020, -.018);
        dye += frontal * fine * (blood * float3(.018, -.006, -.007) - freckles * float3(.042, .050, .045));
        float2 patchUV=i.rest.xy*(.091+.039*_Freckle)+_Freckle*78;
        float pad=tex2D(_SkinGrain,patchUV).w-.53;
        float pore=grain.w-.53;
        float ageLines = smoothstep(.18, .85, _Age);
        float lines=field.g*(max(0,i.anatomy.w)*ageLines+.65*border)*(1+.15*pad);
        // Sparse pigment is independent of the grain and of the
        // wrinkle amplitude. Keep the forehead and chin less mottled.
        float cheek=field.r*frontal*(1-lip);
        float speckle = (.005 + .006 * cheek) * pad * mask;
        // Pore pits and the cell pattern between them carry most of the
        // micro-contrast that separates skin from a smooth cast.
        dye*=1+fine*(pore*(.115-.045*lip)+1.6*speckle-frontal*.075*lines);
        dye += frontal * fine * .004 * pad * float3(.91, -.25, -.31);
        float rough=1.14-.33*forehead+.14*cheek-.48*lip-.26*eyelid+.16*oil;
        float pores=grain.z-.76+.65*(coarse.z-.76);
        // Mesostructure. Single pores are far below a pixel even in close
        // portraits; what a camera resolves is the 0.3-2 mm relief of
        // enlarged follicles, orange-peel bumps and fine creases. Its
        // strength follows the zones of a real face: open pores on the
        // nose and the inner cheek, finer texture on the forehead and chin,
        // almost none on the lids and the vermilion.
        float3 mesoSlope;
        float4 meso=Pores(.15*i.rest+3.7*_Freckle,mesoSlope);
        float chin=frontal*Gaussian(x,21)*Gaussian(p.y-corner.y+23,13);
        float inner=frontal*Gaussian(x-24,13)*Gaussian(p.y-wing.y+4,17);
        float zone=saturate(.26+.95*nose+.55*inner+.58*malar+.45*forehead+.38*chin+.25*bridge
                            -.85*eyelid-.9*lip-.2*underEye)*(1-coverage);
        float pit=(meso.z-.76)+.55*(meso.w-.53);
        gradient += mesoSlope * (.22 * zone);
        pores += .28 * zone * pit;
        dye *= 1 + fine * zone * (.035 * pit + .012 * (meso.w - .53));
        // Micro-relief in the normal: every follicle opening tilts the
        // film around it, so a highlight breaks into glints beside the
        // pores instead of the pores printing as dark dots. The diffuse
        // term stays gentle, also under raking light.
        float3 microSlope;
        float4 micro=Micro(.7*i.rest+5.3*_Freckle,microSlope);
        float open=saturate(.75-micro.z);
        tilt = microSlope * (fine * zone * 2.35);
        relief += 1.05 * dot(tilt, i.fabricSkin.xyz);
        ao *= 1 - .26 * fine * zone * open;
        dye *= 1 - fine * zone * open * float3(.055, .058, .056);
        sheen = saturate(1 - .38 * fine * zone * open) * (1 + .24 * zone * (micro.w - .5));
        ao *= 1 + fine * (.095 * pores - .045 * frontal * lines) - .16 * ridges.z;
        relief += .75 * fine * rough * dot(gradient, i.fabricSkin.xyz);
        slope = gradient * fine * 1.80;
        cavity = 1 + fine * (.52 * pores + .24 * pore - .22 * frontal * lines) - .42 * ridges.z;
        oil = saturate(oil + .07 * pad + .05 * pore);

        // Short undercoat visible between the locks. Follow the
        // crown backwards, then turn down along the temples.
        UNITY_BRANCH if(coverage>0){
            float3 q=i.rest-14*_Freckle;
            float side=smoothstep(1.7,2.9,abs(q.x));
            float2 crown=float2(q.x+.47*q.z+.07*q.y,.27*q.z+.18*q.y);
            float2 temple=float2(q.z-.29*q.y,.15*q.y);
            float2 strand=lerp(crown,temple,side);
            strand+=_Curl*.064*sin(17*q.xy+11*q.yz-9*q.zx);
            float4 tuft=tex2Dbias(_SkinGrain,float4(strand*.38,0,-.41));
            float variation=((tuft.w-.53)*.48+(tuft.z-.76)*.20)*(1+.78*_Curl);
            dye*=1+fine*coverage*variation;
        }
    }
    float3 right=UnityObjectToWorldDir(_EyeRight);
    float3 up=UnityObjectToWorldDir(_EyeUp);
    float3 forward=cross(right,up);
    float3 n0=normalize(i.jointNormal.xyz);
    float3 L=KeyDirection();
    float3 sunHead=float3(dot(L,right),dot(L,up),dot(L,forward));
    float3 head=float3(dot(n0,right),dot(n0,up),dot(n0,forward));
    float localAO,visibility;
    float3 foldNormal=head+float3(.83*ridges.xy,0);
    float3 direct=SkinTransport(p,normalize(foldNormal),sunHead,
                               frontal*(1-coverage),localAO,visibility);
    float3 irradiance=i.irradiance.rgb+StudioKey*(.31831*i.diffusion.x)*
                      lerp(direct,i.irradiance.aaa,i.diffusion.y);
    // The tear trough also receives indirect light from the
    // malar plane. Keep the lower lid distinct from its broad shadow.
    irradiance+=i.irradiance.rgb*underEye*(.28-.16*_Age);
    // Scattered light reaches the corners from adjacent skin.
    float bounce=lip*(.075+.17*cornerWeight);
    ao=lerp(ao,1,bounce);
    localAO=lerp(localAO,1,bounce);
    irradiance+=i.irradiance.rgb*(bounce+.41*lip*(1-lower));
    float upperOrb=frontal*smoothstep(58,22,x)*smoothstep(4,14,x)
        *smoothstep(2,10,orbit.y)*smoothstep(28,15,orbit.y)*smoothstep(-.05,-.62,head.y);
    irradiance+=i.irradiance.rgb*float3(1.14,1.01,.93)*(.38*upperOrb);
    float3 lit=GammaToLinearSpace(saturate(dye))*irradiance;
    // Short red paths through capillary-rich areas remain visible
    // under the brow and at the transition to ambient sky light.
    float dermis=mask*(1-coverage)*smoothstep(1.56,1.61,i.jointRest.y);
    lit *= lerp(1, float3(1.065, .992, .992), dermis);
    // Light scatters further in red than in green and blue. Fine relief
    // and pore occlusion therefore read mostly in the shorter wavelengths,
    // leaving a warm, translucent fill in the small shadows.
    float3 grainShade = lerp(1, max(.72, relief), float3(.86, .94, 1));
    float poreShade=saturate(ao*localAO);
    lit *= lerp(1, poreShade, float3(.88, .96, 1)) * grainShade;
    slope.xy+=ridges.xy;
    slope+=tilt;
    float3 micro=right*slope.x+up*slope.y+forward*slope.z;
    float3 n=normalize(n0+micro-n0*dot(n0,micro));
    float3 view=normalize(_WorldSpaceCameraPos-i.world);
    // The film is tightest over the bone of the nose and loosest on the
    // cheek: a narrow broken streak on the bridge, soft glints beside it.
    float taut=frontal*(Gaussian(x,7)*Gaussian(p.y-socket.y+2,22)-.55*malar);
    float polish=saturate(.82-.68*surface.w+.64*oil+.68*moisture+.24*slope.y+.22*taut+.12*margin);
    float strength=saturate(.29+.95*oil+.81*moisture+.14*eyelid-.12*underEye+.12*margin);
    float sun=SkinReflection(n,view,KeyDirection(),polish,i.color.a);
    // The sky opens above the horizon, producing a broken reflection
    // on the wet roll of the lower lip even when the sun is off-axis.
    float lift=2*dot(n,view)*n.y-view.y;
    float skyWindow=smoothstep(-.09+.10*taut,.48-.14*taut,lift);
    float skyWeight=strength*(1.06+3.20*oil*skyWindow)+moisture*(.8+3.4*skyWindow)+margin*(.12+.35*skyWindow);
    float3 spec=i.normal*lerp(1,skyWeight,mask)+StudioKey*(i.jointNormal.w*sun*strength*visibility*1.39);
    lit+=spec*(1-.87*coverage)*(clamp(cavity,0,1.85)*sheen*saturate(ao*ao*localAO)*saturate(1-3*brow));
    return float4(lit,1);
}
