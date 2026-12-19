// Signed distances in unscaled pattern metres. Fade individual stitches
// below pixel size, keeping the silhouette of the seam at play distance.
float Coverage(float d)
{
    float w=max(.00023,.5*fwidth(d));
    return smoothstep(w,-w,d);
}
float Rect(float2 p,float2 halfSize,float radius)
{
    float2 e=abs(p)-halfSize+radius;
    return length(max(e,0))+min(max(e.x,e.y),0)-radius;
}
float Thread(float d,float u)
{
    float t=frac(u*207);
    return Coverage(abs(d)-.00057)*lerp(.6,smoothstep(.47,.24,abs(t-.5)),saturate(1-fwidth(u)*180));
}
float3 Relief(float3 n,float3 world,float height)
{
    float3 dx=ddx(world),dy=ddy(world);
    float3 r=cross(dy,n),s=cross(n,dx);
    float det=dot(dx,r);
    float3 g=(ddx(height)*r+ddy(height)*s)*sign(det)/max(abs(det),1e-12);
    return normalize(n-g*min(1,rsqrt(max(1e-8,dot(g,g)))));
}
void Tailoring(float item,float3 p,float3 world,float grain,float dust,
               inout float3 dye,inout float3 n,inout float gloss,inout float ao)
{
    float x=abs(p.x),y=p.y,z=p.z;
    float front=smoothstep(.004,.042,z);
    float3 tape=float3(.081,.103,.114);
    float seamShade=0,h=0,stitch=0,wear=0;
    float across=p.x+.47*p.z;
    float field=MaterialNoise(float2(across,y)*16);
    float wave=sin(131*y+34*across+3.8*field)+.52*sin(245*y-67*across+5*field);
    wave*=.11+.66*smoothstep(.21,.81,field);
    float fold=saturate((wave+.41)*.67);
    float fade=1-smoothstep(.004,.018,fwidth(y));
    if(item==3){
        // The press studs and ladder locks lie on the two tension straps.
        float seam=abs(x-(.104-.031*smoothstep(1.21,1.45,y)));
        float arm=smoothstep(.154,.198,x)*smoothstep(1.23,1.365,y);
        float binding=min(min(y-1.116,1.496-y),.18*(.66-arm));
        float rim=Coverage(binding);
        float dart=Coverage(seam-.0017);
        h=.0013*wave+.0024*field;
        h+=.006*smoothstep(.001,.022,seam)-.003*dart;
        float zip=Coverage(x-.011)*front;
        float flap=Coverage(x-.022)*front;
        float teeth=Coverage(x-.0044)*front;
        float rib=sin(1380*y+3.14159*step(0,p.x))*saturate(1-fwidth(y)*165);
        dye*=lerp(float3(.88,.74,.68),float3(1,.95,.98),smoothstep(.023,.10,x));
        dye=lerp(dye,tape,max(flap,rim));
        dye=lerp(dye,float3(.056,.068,.074),zip);
        dye=lerp(dye,float3(.44,.40,.33)*(.81+.24*rib),teeth);
        h+=.002*rim+.004*flap-.003*zip+.0016*teeth;
        stitch=Thread(x-.017,y)*front+Thread(seam-.003,y)+Thread(binding-.002,across);
        seamShade=dart+Coverage(abs(binding)-.002)+Coverage(abs(x-.022)-.002)*front;
        // Reinforced retroreflective chest panels, cut on the bias.
        float2 uv=float2(x-.060-(y-1.36)*.11,y-1.355);
        float badge=Rect(uv,float2(.020,.040),.0035);
        float panel=Coverage(badge);
        float silver=Coverage(badge+.004);
        float split=Coverage(abs(uv.y)-.0022);
        dye=lerp(dye,tape,panel);
        dye=lerp(dye,float3(.81,.855,.818),silver*(1-split));
        gloss+=silver*.26;h+=.0037*panel+.0008*silver*(1-split);
        stitch+=Thread(badge+.002,across+y);
        seamShade+=Coverage(abs(badge-.001)-.002);
        float dy=y-(y>1.203?1.252:1.156)+.012*x;
        float sy=abs(dy);
        float belt=Coverage(sy-.021);
        float web=sin(2380*across)*saturate(1-fwidth(across)*310);
        dye=lerp(dye,tape*(.89+.15*web),belt);
        h+=.005*belt+.001*Coverage(sy-.018);
        stitch+=Thread(sy-.0173,across);
        seamShade+=Coverage(abs(sy-.0225)-.0025);
        float2 local=float2(p.x-.058,dy);
        float d=Rect(local,float2(.038,.026),.005);
        float latch=Coverage(d)*front;
        float recess=Coverage(Rect(local,float2(.022,.015),.003))*front;
        float jaw=Coverage(abs(local.x-.010)-.0016)*latch;
        float stud=Coverage(length(float2(abs(local.x)-.031,abs(dy)-.018))-.0022)*front;
        dye=lerp(dye,float3(.184,.209,.212),latch);
        dye=lerp(dye,float3(.058,.073,.08),recess);
        dye+=recess*.18*Coverage(abs(dy)-.006);
        dye+=stud*.36;
        h+=.006*latch-.003*recess-.003*jaw+.002*stud;
        seamShade+=Coverage(abs(d-.0004)-.0027)*front+jaw;
        gloss+=.19*latch+.21*stud;
        wear=.24+.37*fade*fold+.16*abs(field-.5)+.33*rim;
    }else if(item==2){
        float cuff=abs(y-.637);
        float fly=abs(p.x+.016-.028*smoothstep(.79,.88,y));
        float waist=Coverage(.979-y);
        float leg=Coverage(cuff-.015);
        float inseam=min(abs(p.z-.003),fly+.12*(1-front));
        float2 bag=float2(x-.108,y-.784);
        float pocket=Rect(bag,float2(.046,.080),.006);
        float canvas=Coverage(pocket)*front;
        float lid=Coverage(abs(bag.y-.055)-.017)*canvas;
        float snap=Coverage(length(bag-float2(.0,.052))-.005)*front;
        float loop=Coverage(abs(x-.09)-.011)*waist;
        seamShade=Coverage(abs(pocket)-.0018)*front+Coverage(inseam-.0015)+Coverage(abs(y-.977)-.002);
        stitch=Thread(pocket+.004,across+y)*front+Thread(inseam-.004,y)+Thread(cuff-.009,across);
        stitch+=Thread(y-.986,across)+Thread(y-1.013,across);
        dye*=1-.13*canvas+.17*lid-.16*leg;
        dye=lerp(dye,tape,waist*(1-loop));
        dye=lerp(dye,float3(.26,.25,.22),snap);
        gloss+=.24*snap;
        h=.00145*wave+.0025*leg+.003*waist+.004*loop+.003*canvas+.0025*lid+.0018*snap;
        wear=.31+.31*fold+.27*smoothstep(.725,.61,y);
    }else if(item==4){
        float axis=abs(x-.095);
        float sole=Coverage(y-.035);
        float toe=Coverage(.119-z);
        float band=Coverage(abs(y-.031)-.002);
        float vamp=Coverage(axis-.027)*Coverage(.043-y)*front*(1-toe);
        float t=(z-.028)*70;
        float lace=Coverage(abs(frac(t+p.x*.94)-.5)*.014-.0021)*vamp;
        float rim=Coverage(abs(z-.119)-.002);
        seamShade=max(band,rim)+Coverage(abs(axis-.027)-.001)*front;
        dye=lerp(dye,float3(.54,.49,.40),max(sole,.58*toe));
        dye=lerp(dye,tape,vamp);
        dye=lerp(dye,float3(.68,.60,.43),lace);
        stitch=Thread(z-.116,p.x);
        h=.003*lace+.0015*toe+.0025*sole-.001*band;
        wear=.55+.36*sole;gloss+=.08*(1-sole);
    }else if(item==5){
        float brim=Coverage(y-1.733);
        float seam=min(x,abs(x-.70*abs(z)));
        float labelD=Rect(float2(p.x,y-1.747),float2(.028,.014),.004);
        float badge=Coverage(labelD)*front;
        dye=lerp(dye,tape,brim+badge);
        dye+=badge*.62*Coverage(min(abs(x-.007),abs(y-1.747))-.0021);
        h=.0014*brim+.0013*wave+.002*badge;
        stitch=Thread(seam-.002,y+z)+Thread(y-1.73,across)+Thread(labelD+.002,across+y)*front;
        seamShade=Coverage(seam-.0014)+Coverage(abs(y-1.734)-.002);
        wear=.45+.2*brim;
    }else{
        float sleeve=smoothstep(.142,.182,x);
        float cuff=abs(y-1.238);
        float hem=abs(y-1.046);
        float collar=Coverage(1.49-y);
        float facing=Coverage(cuff-.013)*sleeve;
        float piping=Coverage(abs(cuff-.016)-.0026)*sleeve;
        float raglan=abs(x+.49*(y-1.41)-.115);
        dye=lerp(dye,tape,max(facing,collar));
        dye=lerp(dye,float3(.81,.82,.73),piping);
        stitch=Thread(cuff-.009,across)*sleeve+Thread(hem-.006,across)+Thread(y-1.485,across);
        stitch+=Thread(raglan-.003,y)*smoothstep(1.34,1.42,y);
        seamShade=Coverage(raglan-.002)*smoothstep(1.34,1.42,y)+Coverage(abs(y-1.49)-.002);
        h=.0017*wave+.0015*collar+.002*facing+.001*piping;
        wear=.21+.24*fold+.3*max(sleeve,1-smoothstep(1,1.19,y));
    }
    h+=.00065*stitch-.0017*seamShade;
    n=Relief(n,world,h*fade);
    dye*=.95+.19*dust+.12*(field-.5)+.44*(grain-.5);
    float bleach=wear*(.09+.22*max(0,grain-.5));
    dye+=bleach*float3(.95,.89,.79);
    dye=lerp(dye,float3(.17,.117,.071),wear*smoothstep(.37,.78,field*.68+dust*.44)*.46);
    dye+=stitch*float3(.31,.277,.212);
    ao*=saturate(1-.32*seamShade-.12*fold*fade);
}
