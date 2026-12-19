// Dive suit, bind-space panel lines in metres. Filter edges and the
// small tread separately so that the knees remain matte at a distance.
float DiveLine(float d,float r)
{
    float aa=max(.00018,.55*fwidth(d));
    return 1-smoothstep(r-aa,r+aa,abs(d));
}
void Neoprene(float4 q,float lining,float3 world,inout float3 base,inout float3 n,inout float gloss,inout float ao)
{
    float x=abs(q.x),y=q.y,z=q.z,s=q.w;
    // Shallow V on the back. Blend it into a rounder raglan on the front
    // without a break in the piping where the pieces meet.
    float front=smoothstep(.006,.116,z);
    float top=y-1.36+.29*sqrt(x*x+.000085)-front*.007;
    float bust=smoothstep(1.10,1.29,y)*smoothstep(.028,.085,z);
    float hip=y-.87-.41*x;
    float flank=x-.105-.036*smoothstep(1.11,1.31,y)-.04*(1-smoothstep(.92,1.085,y));
    flank=lerp(flank, .66*flank+.34*(.083-z),bust);
    float raglan=s+.064+.42*(y-1.36)-.066*bust;
    float sleeve=smoothstep(-.065,.008,s);
    float radius=.028+.032*front;
    float fillet=saturate(1-abs(raglan-top)/radius);
    float chest=max(top,raglan)+.25*radius*fillet*fillet;
    float collar=y-1.468-.012*smoothstep(-.04,.05,-z);
    float border=min(.515-s,min(y-.153,1.501-y));
    float knee=max(abs(y-.5)-.094+.45*abs(x-.095),.025-z);
    float gusset=min(min(hip,flank),-chest);
    float3 teal=float3(.07,.265,.305),dark=float3(.074,.096,.123);
    float3 sea=float3(.09,.53,.57);
    float3 signal=float3(.98,.39,.095);
    float inlay=smoothstep(-.002,.002,gusset)*(1-sleeve);
    base=lerp(base,teal,inlay);
    float yoke=smoothstep(-.002,.002,chest)*(1-smoothstep(.181,.185,s+.44*z));
    base=lerp(base,lerp(teal,sea,smoothstep(.005,.10,chest)),yoke);
    float cuff=s+.42*z;
    float piping=max(DiveLine(chest-.009,.0023)*(1-sleeve),DiveLine(cuff-.164,.006));
    base=lerp(base,signal,piping);
    base=lerp(base,dark,smoothstep(-.002,.002,collar));
    float thigh=y-.68+.49*abs(z);
    float strip=smoothstep(.092,.15,x)*(1-smoothstep(.035,.073,abs(z)));
    float leg=strip*smoothstep(.28,.45,y)*(1-smoothstep(-.001,.001,hip));
    base=lerp(base,teal*.86,leg);
    base=lerp(base,signal,strip*DiveLine(thigh,.006));
    float pad=1-smoothstep(-.002,.002,knee);
    float tread=cos(1050*(y+.49*abs(x-.095)))*saturate(1-fwidth(y)*230);
    base=lerp(base,dark*(1+.20*tread),pad);
    float band=max(smoothstep(-.001,.001,collar),1-smoothstep(.023,.025,border));
    base=lerp(base,dark*.78,band);
    base=lerp(base,sea,DiveLine(border-.017,.002)*(1-step(1.4,y)));
    float joint=min(abs(chest),min(abs(collar),abs(cuff-.185)));
    joint=min(joint,min(abs(knee),abs(border-.025)));
    joint=min(joint,abs(min(hip,flank))); // longitudinal panel join
    joint=min(joint,abs(min(hip,.135-x)));
    // Bonded seams read as two continuous dark tracks. A narrow specular
    // ridge breaks into isolated white pixels when viewed edge on.
    float seam=DiveLine(joint,.0028);
    float stitch=DiveLine(joint-.0025,.00069);
    base=base*(1-.45*seam)+.062*stitch;
    float zip=max(x,max(.03+z,1.075-y));
    base=lerp(base,dark*.54,1-smoothstep(.010,.012,zip));
    float teeth=cos(y*1510)*saturate(1-fwidth(y)*365);
    base=lerp(base,float3(.28,.31,.33)*(1+.47*teeth),1-smoothstep(.002,.003,zip));
    float pull=max(abs(y-1.442)-.009,x-.006);
    base=lerp(base,signal,(1-smoothstep(0,.001,pull))*step(z,-.03));
    // Thin stretch insert runs down the underside of the arm and
    // rounds into the side panel. Bury the end of the chest tape here.
    float insetTop=y-1.349+.33*s+.26*abs(z);
    float insetSide=-s-.039-.28*(y-1.30);
    float inset=max(insetTop,insetSide);
    float roundJoin=saturate(1-abs(insetTop-insetSide)/.041);
    inset+=.010*roundJoin*roundJoin;
    float patchWeight=1-smoothstep(-.002,.002,inset);
    base=lerp(base,float3(.058,.205,.239),patchWeight);
    float flatlock=DiveLine(inset,.0018);
    base*=1-.37*flatlock;
    seam=max(seam,flatlock);
    // Three short strokes of reflective transfer on the left chest.
    float2 emblem=float2(q.x+.079,y-1.302);
    emblem.x+=emblem.y*.36;
    float mark=1-smoothstep(.003,.004,abs(emblem.x));
    mark*=1-smoothstep(.011,.012,abs(emblem.y));
    mark=max(mark,(1-smoothstep(.003,.004,abs(emblem.x-.010)))*(1-smoothstep(.008,.009,abs(emblem.y+.003))));
    mark=max(mark,(1-smoothstep(.003,.004,abs(emblem.x+.010)))*(1-smoothstep(.007,.008,abs(emblem.y-.004))));
    base=lerp(base,float3(.85,.90,.87),mark*step(.054,z));
    float2 uv=float2(q.x+.63*z,y-.29*z);
    float micro=MaterialNoise(uv*346)-.5;
    float pleat=sin(y*246+z*55+q.x*31)*exp2(-390*(y-1.09)*(y-1.09));
    // Compressed neoprene forms broad, shallow ridges. The change of
    // area comes from the continuous cut and the posed surface. Keep
    // ridges on the inside of each hinge and clear of the abrasion pads.
    float restArea=length(cross(ddx(q.xyz),ddy(q.xyz)));
    float bentArea=length(cross(ddx(world),ddy(world)));
    float press=1-smoothstep(.46,.96,bentArea/max(restArea,1e-12));
    float elbow=exp2(-560*(s-.298)*(s-.298))*smoothstep(-.04,.017,z);
    float hock=exp2(-425*(y-.49)*(y-.49))*(1-smoothstep(-.025,.036,z));
    float lap=exp2(-192*(y-.851)*(y-.851))*smoothstep(.037,.112,z);
    // Three folds fan out from the underarm gusset into the sleeve.
    // Offset the centre and taper towards the top of the shoulder.
    float pit=exp2(-108*(s-.018)*(s-.018)-148*(y-1.325)*(y-1.325));
    float arc=s+.36*(y-1.31)+.12*z+.012*sin(34*y+21*s);
    float crease=exp2(-17800*arc*arc);
    float outerArc=arc-.030-.21*(y-1.31);
    float innerArc=arc+.023+.14*(y-1.31);
    crease+=.65*exp2(-11800*outerArc*outerArc)+.48*exp2(-15100*innerArc*innerArc);
    float bend=1.3*elbow*sin(207*s+58*z-19*y+1.15*cos(47*s-13*y))
              +1.3*hock*sin(208*y+61*z-48*x+1.4*sin(24*y+36*x))
              +.68*lap*sin(179*y-64*x+1.6*sin(37*x+9*y))
              +pit*(.64-3.2*crease+.49*sin(187*s+47*z+36*y));
    // Differentiate only the smooth pattern. Mix the relief afterwards:
    // pressure and antialiasing already depend on screen derivatives.
    float strength=(.44+.56*press)*(1-pad)*(1-band)*(1-seam)*(1-lining);
    float fold=strength*bend;
    base*=1+.051*micro+.038*pleat+.12*fold;
    n=normalize(lerp(n,Relief(n,world,.00137*bend),strength));
    ao*=1+.15*min(0,fold);
    n=Bump(n,world,uv,float2(.068*micro,.063*pleat+.087*tread*pad));
    gloss=lerp(.196+.061*inlay-.095*pad+.018*micro,.415,band);
    gloss=lerp(gloss,.156,seam);
    ao*=1-.47*lining-.34*seam;
}
