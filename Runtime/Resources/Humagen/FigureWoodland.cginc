// Linear data. Each half of the two maps is a 2048-square cutting table.
// The packed rectangles have extruded borders, including the inseams.
sampler2D _UniformNormal, _UniformDye;
static const float4 UniformRect[18]={
    float4(16,16,800,2016), float4(848,16,800,2016),          // legs
    float4(1680,16,352,354), float4(1680,402,352,112),        // cargo
    float4(1680,546,352,454), float4(1680,1032,352,454),     // knees
    float4(1680,1518,85,158), float4(1680,1708,300,100),     // loop, wrist
    float4(1680,1840,352,92),                                 // name
    float4(16,2064,704,1056), float4(752,2064,704,1056),     // sleeves
    float4(16,3152,2016,928),                                 // jacket
    float4(1488,2064,242,300), float4(1488,2396,242,80),     // sleeve pocket
    float4(1488,2508,242,278), float4(1488,2818,242,94),     // breast pocket
    float4(1762,2064,94,1056),                                // placket
    float4(1888,2064,144,1056)                             // yoke and gusset
};

float UniformAngle(float x,float z)
{
    return atan2(x,z+1e-8)*.159154943;
}

// Reconstruct the cotangent frame in the posed triangle. Keep the two
// slopes at their physical scale when a sleeve is viewed edge-on. A quad
// straddling the cut must not derive a normal from two unrelated charts.
float3 UniformBump(float3 n,float3 world,float2 dx,float2 dy,float2 slope)
{
    float3 px=ddx(world),py=ddy(world);
    float3 r=cross(py,n),s=cross(n,px);
    float3 t=dx.x*r+dy.x*s,b=dx.y*r+dy.y*s;
    float scale=sign(dot(px,r))*rsqrt(max(1e-18,max(dot(t,t),dot(b,b))));
    return normalize(n+scale*(slope.x*t+slope.y*b));
}

void Woodland(float4 q,float lining,float3 world,inout float3 base,inout float3 n,inout float gloss,inout float ao)
{
    if(q.w>6.5){
        float R=max(q.z,.003);
        float hole=Coverage(length(abs(q.xy)-.28*R)-.00079);
        float ring=Coverage(abs(length(q.xy)-.81*R)-.105*R);
        float bar=Coverage(max(abs(abs(q.x)-.28*R)-.00039,abs(q.y)-.28*R));
        base=lerp(float3(.168,.158,.12)*(1+.27*ring)*(1-.75*hole),float3(.47,.44,.28),bar);
        n=Relief(n,world,.00036*ring-.0006*hole+.00038*bar);
        gloss=.34-.16*bar;
        ao*=(1-.43*hole)*(1-.5*lining);
        return;
    }
    float coat=1-step(1.85,q.w);
    float piece=step(2.75,q.w);
    float pants=1-coat-piece;
    float edge=q.w-1-pants;
    float x=abs(q.x), z=q.z;
    float shoulder=(base.r-.5)*.5;
    float reach=base.g-.20;
    // A set-in sleeve meets the cap almost vertically. Turn the seam
    // towards the axilla below the shoulder, without crossing the neck.
    float scye=reach+.009+.33*clamp(shoulder,-.117,.080)
              -.014*smoothstep(.011,.095,abs(z+.007));
    float sleeve=coat*step(0,scye);
    float side=step(0,q.x);
    float h=.1+1.04*base.g;

    // Wrap the legs from inseam to inseam. The polar centre migrates
    // from the shin to the upper thigh. Above the fork the half-waist
    // is a separate half-turn from the button fly to the seat seam.
    float centre=lerp(-.019,.022,smoothstep(.36,.61,h));
    float hip=abs(base.r-.5);
    float shin=frac(.25+UniformAngle(hip-.095,z-centre));
    float waist=2*UniformAngle(hip,z-.006);
    float2 leg=float2(lerp(shin,waist,smoothstep(.764,.892,h)),(h-.112)/1.024);
    float2 arm=float2(frac(.25+UniformAngle(shoulder-.008,z+.013)),(.556-reach)/.6);
    float2 trunk=float2(frac(UniformAngle(q.x,z+.004)),(base.b-.08)/.56);
    float2 uv=piece>.5?q.xy:pants>.5?leg:sleeve>.5?arm:trunk;
    float cut=piece>.5?q.z:pants>.5?side:sleeve>.5?9+side:11;
    // The crown lies nearly parallel to the ground in the bind pose.
    // Continue over it as an arc about the arm axis, then open a bias
    // gusset around the inside bend. Distances are in the flat cut.
    float across=z+.012;
    float shoulderRun=max(0,-reach-.038);
    float capLine=shoulder+.014-8*shoulderRun*shoulderRun;
    float collar=edge-.029;
    float cap=coat*(1-sleeve)*step(0,min(capLine,collar));
    float alongBias=.7071*(reach+shoulder+.089);
    float under=min(-shoulder-.024,.064-abs(across)-.51*abs(alongBias));
    float gusset=coat*step(0,under);
    float angle=atan2(across,shoulder+.038);
    float2 crown=float2(1+scye/.154,.269+.18*angle);
    float2 biasUV=float2(.5+across/.135,.758+alongBias/.624);
    uv=lerp(lerp(uv,crown,cap),biasUV,gusset);
    cut=lerp(cut,17,cap+gusset);
    float4 rect=UniformRect[clamp((int)round(cut),0,17)];

    // Work in cut-local texels until after the derivatives. Undo the
    // winding at a seam and bound the mip level inside the 14 px gutter.
    float2 dx=ddx(uv),dy=ddy(uv);
    dx.x-=round(dx.x);
    dy.x-=round(dy.x);
    float continuous=1-step(.5,abs(ddx(cut))+abs(ddy(cut)));
    dx*=rect.zw*continuous;
    dy*=rect.zw*continuous;
    float2 size=float2(2048,4096);
    float2 tc=(rect.xy+.5+saturate(uv)*(rect.zw-1))/size;
    float2 gx=clamp(dx,-12,12)/size,gy=clamp(dy,-12,12)/size;
    float4 detail=tex2Dgrad(_UniformNormal,tc,gx,gy);
    float4 dye=tex2Dgrad(_UniformDye,tc,gx,gy);

    // The bind area is measured on the actual graded cut. Let creases
    // open under tension and deepen on the short side of a moving joint.
    float area=length(cross(ddx(world),ddy(world)));
    float rest=length(cross(ddx(q.xyz),ddy(q.xyz)));
    // Knee overlays are parameterized in unit squares, unlike the main
    // patterns. Recover their metric Jacobian before comparing areas.
    float knee=1-step(.4,abs(q.w-6));
    rest*=lerp(1,.123*.159,knee);
    float strain=area/max(1e-12,rest);
    float joint=sleeve*exp2(-77*(reach-.3)*(reach-.3))+pants*exp2(-79*(h-.5)*(h-.5));
    float fork=pants*smoothstep(.64,.78,h)*(1-smoothstep(.91,1.02,h))*smoothstep(.016,.075,z);
    float pit=coat*(1-smoothstep(.04,.134,abs(reach)))*(1-smoothstep(-.06,.02,shoulder));
    float amplitude=1+(.31*(1-smoothstep(.65,1,strain))-.45*smoothstep(1.03,1.49,strain))
                      *saturate(joint+fork+pit);
    amplitude*=1-knee*.54*smoothstep(1.08,1.52,strain);
    float2 slope=detail.xy*2-1;
    slope/=sqrt(max(.18,1-dot(slope,slope)));
    float rim=1-smoothstep(.015,.35,abs(lining-.5));
    n=UniformBump(n,world,dx,dy,slope*amplitude*(1-rim));
    float curvature=detail.w*2-1;
    float visibility=pow(max(.04,detail.z),amplitude);
    float3 color=dye.rgb*(1+.20*curvature)+float3(.020,.019,.015)*saturate(curvature);
    float facing=lerp(.018,.041,saturate(pants*smoothstep(.78,.92,h)+sleeve));
    float stand=coat*(1-sleeve)*smoothstep(1.4,1.462,base.b+.9);
    facing=lerp(facing,.029,stand);
    // Hem and wrist lines follow the actual cut after grading. Register
    // the meeting of two prints under a lapped shoulder seam.
    float seam=min(abs(edge-facing),edge);
    float needle=smoothstep(.005,.022,abs(under));
    float join=max(abs(scye),under);
    join=min(join,max(abs(capLine),scye));
    join=min(join,1.4*abs(under));
    seam=lerp(seam,min(seam,join),coat);
    float topstitch=1-.32*coat*smoothstep(-.078,.002,shoulder);
    float valley=Coverage(seam-.00132)*(1-piece)*topstitch;
    float onCap=coat*(1-smoothstep(.009,.023,abs(scye)));
    float throat=stand*Coverage(edge-.031);
    color*=1-.17*throat-.12*onCap;
    float welt=Coverage(abs(seam-.0035)-.0021)*(1-piece)*topstitch;
    float along=lerp(q.x+q.z*.76,q.y+q.z*.74,sleeve);
    along=lerp(along,across+.80*alongBias,coat*(1-smoothstep(.01,.03,abs(under))));
    float thread=(Thread(seam-.0034,along)+Thread(seam-.007,along))*
                 saturate(1-115*fwidth(seam))*(1-piece);
    float band=Coverage(edge-facing)*(1-piece);
    // Fan of short tension wrinkles from the point of the armhole.
    // Keep the long compression folds on the baked sleeve.
    float bias=lerp(-.015,.017,side);
    float pull=shoulder-.42*reach+.34*z+.004*sin(57*reach+24*z);
    float tuck=exp2(-19500*(pull+.083+bias)*(pull+.083+bias));
    tuck+=.75*exp2(-28100*(pull+.06-.32*reach)*(pull+.06-.32*reach));
    tuck*=pit*amplitude;
    thread*=topstitch*(1-.46*coat*(1-needle));
    float groove=.00116*welt-.00152*valley+.00025*thread+.00057*band-.0038*tuck;
    color*=1-.19*tuck;

    // Short valleys in the broad folds follow the graded pattern.
    // The inner elbow gathers towards the seam and the rear knee
    // opens into a longer fan, deeper on the compressed side.
    float squeeze=1-smoothstep(.66,1.25,strain);
    float front=smoothstep(-.037,.02,across);
    float crook=sleeve*front*smoothstep(-.047,.007,shoulder);
    float r=reach-.29-.94*across*across;
    float a=r+.37*shoulder+.22*across-.036+bias*.36;
    float b=r-.26*shoulder+.32*across+.039;
    float gathers=crook*(exp2(-8800*a*a)+.66*exp2(-5600*b*b));
    // A bias pleat closes around the lateral seam as the elbow
    // flexes. Fade both ends towards the stretched back of the arm.
    float sweep=sleeve*smoothstep(-.044,.021,shoulder+.42*across)
                *smoothstep(-.062,-.018,across)*(1-rim);
    float turn=reach-.304+.53*across-.05*shoulder-1.8*shoulder*shoulder
              +.49*bias;
    float forkLine=turn-.061+.59*shoulder-.98*across;
    float low=sweep*(exp2(-4010*turn*turn)+.85*exp2(-4020*forkLine*forkLine));
    float lip=sweep*(exp2(-2400*(turn+.021)*(turn+.021))
                 +.68*exp2(-3020*(forkLine+.019)*(forkLine+.019)));
    float m=hip-.097;
    float shank=pants*(1-smoothstep(-.041,.016,z))*smoothstep(.058,.102,hip);
    float k=h-.443+.18*z+3.1*m*m+.39*bias;
    float c=k-.54*m;
    float d=k+.26*m-.064;
    float fan=shank*(exp2(-6200*c*c)+.78*exp2(-4000*d*d));
    // The low side of a roll keeps its shadow at the distance
    // where a narrow normal valley averages away in the mip chain.
    float pressed=lerp(.74,1.15,squeeze);
    float broad=crook*(exp2(-2750*a*a)+.62*exp2(-1900*b*b))
               +shank*(exp2(-2180*c*c)+.73*exp2(-1470*d*d));
    float roll=crook*exp2(-3210*(a-.022)*(a-.022))
              +shank*exp2(-2010*(c+.026)*(c+.026));
    // The second crease opens towards the side seam. Its lip
    // stays narrower than the top of the load-bearing fold.
    roll+=.63*crook*exp2(-3970*(b-.019)*(b-.019))
         +.54*shank*exp2(-2940*(d+.023)*(d+.023));
    groove+=pressed*(.0102*roll-.0084*broad)-.0098*gathers-.0106*fan;
    visibility*=exp2(-1.85*pressed*broad);
    color*=1+.32*pressed*roll-(.19+.26*squeeze)*(gathers+fan);
    // Keep the broad ridge visible when the stitch is subpixel and in dim
    // ambient light where dark camo blotches otherwise mask the fold crest.
    float strength=lerp(.64,1.18,squeeze);
    float pleat=(.0145*lip-.0135*low)*strength;
    visibility*=exp2(-2.25*strength*low);
    float elbowCrest=saturate(strength*lip+.65*pressed*crook*roll);
    color=color*(1+strength*(.78*lip-.44*low))+float3(.032,.030,.024)*elbowCrest;
    n=Relief(n,world,groove*saturate(1-65*fwidth(seam))+pleat);
    color=lerp(color,float3(.54,.48,.32),.38*thread);
    color*=1-.13*band+.085*welt;
    base=color;
    gloss=.10+.32*(1-dye.w)+.037*welt;
    gloss*=1-.49*gusset;
    ao*=visibility*(1-.49*valley-.12*band)*(1-.54*lining)*(1-.23*rim);
}
