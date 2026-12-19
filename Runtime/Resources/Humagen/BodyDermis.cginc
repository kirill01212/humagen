// Pigment and relief are evaluated in head and palm space. These coordinates
// precede the bone transforms so the details stay fixed during a stroke.
float Spot(float2 p,float2 centre,float2 width)
{
    float2 q=(p-centre)/width;
    return exp(-dot(q,q));
}

void Complexion(float3 q,float3 world,float age,float sunburn,float dust,
                inout float3 dye,inout float3 n,inout float gloss,inout float cavity)
{
    float2 p=float2(q.x,q.y-1.58);
    float2 m=float2(abs(p.x),p.y);
    float frontal=smoothstep(.043,.084,q.z);
    float cheek=Spot(m,float2(.047,.058),float2(.025,.017));
    float socket=Spot(m,float2(.032,.085),float2(.023,.014));
    float tzone=Spot(m,float2(.00,.066),float2(.012,.031));
    float brow=Spot(m,float2(.018,.117),float2(.041,.016));
    float fleck=MaterialNoise(p*539+q.z*23+sunburn*127);
    float islands=MaterialNoise(p*85+age*69);
    float freckles=Coverage(.763-fleck)*smoothstep(.35,.71,islands)*cheek;
    float mole=Spot(p,float2(.032-.071*sunburn,.050+.008*sunburn),float2(.0011,.00093));
    float salt=MaterialNoise(p*127+q.z*31)*.37+islands*.48+fleck*.15;
    float stain=smoothstep(.45,.80,salt)*saturate(.37+1.4*cheek+.54*socket)*(.48+.52*age);
    float h=0;
    float phi=(m.y-.111-.003*cos(54*m.x+4*age)+.00084*dust+.001*islands)*1090;
    float folds=pow(saturate(cos(phi)),4)*brow*(.06+.94*age)*(.25+.72*islands);
    float crease=abs(m.y-.077+.006*sin(m.x*97+1.45));
    folds+=Coverage(crease-.00065)*socket*.55;
    float frown=abs(m.x-.005-.19*(m.y-.108)+.00067*sin(240*m.y)+.0012*dust);
    folds+=Coverage(frown-.00085)*Spot(m,float2(.006,.108),float2(.009,.008))*age*.42;
    float lip=abs(m.x-.017+.49*(p.y-.059)+.002*sin(115*p.y));
    folds+=Coverage(lip-.00078)*Spot(m,float2(.023,.043),float2(.010,.015))*.45*(.28+age);
    folds*=1-smoothstep(.0004,.0017,fwidth(p.y));
    float nick=p.x+.043-.46*(p.y-.094)+.00041*dust;
    float scar=Coverage(abs(nick)-.00095)*Spot(p,float2(-.043,.094),float2(.011,.017))*smoothstep(.37,.62,age);
    h+=.00025*scar-.000175*folds+.000039*fleck;
    n=Relief(n,world,frontal*h);
    dye*=1-frontal*(.26*freckles+.58*mole+.20*folds);
    dye=lerp(dye,float3(.18,.117,.076),.47*stain);
    dye+=frontal*(scar*float3(.035,-.088,-.083)+cheek*float3(.034,-.021,-.009));
    cavity*=saturate(1-frontal*(.25*socket+.09*folds));
    gloss+=frontal*(.10*tzone+.05*brow-.064*stain);
}

float _PalmFat;
// Landmarks are in the registered hand, before finger flexion.
// The little finger ends well before the other three.
void Palm(float3 q,float3 world,float dust,float3 skin,
          inout float3 dye,inout float3 n,inout float gloss,inout float cavity)
{
    float x=abs(q.x),y=q.y,z=q.z;
    float dorsal=smoothstep(.195,.21,x);
    float2 p=float2(z,y);
    float joint=0,cord=0;
    [unroll] for(int i=0;i<4;i++){
        float root=i==0?.029:i==1?.005:i==2?-.015:-.03;
        float base=i==3?.803:.792;
        float z0=lerp(root,.55*root-.003,smoothstep(base,.878,y));
        float2 d=p-float2(z0,base);
        joint+=Spot(d,0,float2(.007,.008));
        cord+=Spot(d,float2(0,.034),float2(.0029,.031));
    }
    float relief=(1-.62*_PalmFat)*(1-.26*_Sex)*dorsal;
    float vein=Spot(p,float2(-.01+.004*sin(172*y),.836),float2(.0019,.027))*relief;
    float tip=z>.018?.727:z>-.011?.718:z>-.033?.729:.760;
    float axis=z>.018?.0325:z>-.011?.001:z>-.033?-.024:-.037;
    float joint1=z>.018?.766:z>-.011?.76:z>-.033?.77:.786;
    float joint2=z>.018?.747:z>-.011?.738:z>-.033?.75:.775;
    float f=y-tip;
    float width=z<-.033?.0047:.0057;
    float rise=z<-.033?.0055:.0068;
    float slant=z<-.011?.235:.025;
    float2 uv=float2(z-axis-slant*(f-.007),f-rise-.0017);
    float creaseDistance=min(abs(y-joint1),abs(y-joint2))+.0003*sin(566*z);
    float crease=exp(-creaseDistance*creaseDistance*245000)*(.55+.31*MaterialNoise(p*485));
    crease*=1-smoothstep(.039,.05,z);
    float size=1-smoothstep(.001,.003,fwidth(y));
    float nail=Rect(uv,float2(width,rise),.0039);
    float facing=smoothstep(.194,.199,x-.44*f+(z<-.033?.005:0));
    float thumb=Rect(float2(.68*(x-.167)-.735*(y-.802),.735*(x-.167)+.68*(y-.802)),
                     float2(.006,.0076),.0049);
    if(z>.044){
        nail=thumb;
        facing=smoothstep(.059,.064,z);
    }
    float plate=facing*Coverage(nail);
    float cuticle=facing*Coverage(abs(nail-.00045)-.00051);
    // Knuckles and extensor tendons read on the back of a lean hand; the
    // tendons fan out from the wrist.
    float fan=0;
    [unroll] for(int k=0;k<4;k++){
        float root=k==0?.029:k==1?.005:k==2?-.015:-.03;
        float t=saturate((y-.80)/.075);
        fan+=Spot(float2(z-lerp(root,.004,t*t),y),float2(0,.835),float2(.0032,.032));
    }
    float h=.00052*vein+(.0013*cord+.0015*fan)*relief+.0033*joint*relief;
    h+=.00024*plate-.000051*cuticle-.00027*crease*size;
    h-=.00019*exp(-pow(abs(y-.848+.0016*cos(z*148)),2)*230000)*(1-dorsal);
    n=Relief(n,world,h);
    dye=lerp(skin,dye,.18)+skin*.014*dust;
    dye*=1+joint*dorsal*float3(.14,-.056,-.057);
    dye*=1-.15*crease*size-.14*cuticle;
    dye+=vein*float3(-.039,-.021,.006);
    float3 keratin=dye*float3(.79,.67,.72)+float3(.245,.222,.212);
    dye=lerp(dye,keratin,plate);
    dye+=plate*Coverage(f-.0031)*.065;
    gloss=lerp(gloss,.51,plate);
    cavity=lerp(cavity,1,.68)+.08*cord*relief-.11*crease*size-.15*cuticle;
}

// Follow the same sternal head as NeckSection over the coarser
// shoulder rows. Below the two mastoids the muscle splits around
// the supraclavicular fossa. Values are displacement in metres.
float NeckRelief(float3 q,float tone)
{
    float x=abs(q.x),y=q.y;
    float z=q.z-(_NeckProfile.y+_NeckProfile.z*(y-_NeckProfile.w));
    float front=smoothstep(.0,.031,z);
    float axis=max(.010,.013+.32*(y-1.45));
    float band=smoothstep(1.421,1.456,y)*smoothstep(1.539,1.512,y);
    float sternal=exp(-pow((x-axis)/.0095,2));
    float clavicular=exp(-pow((x-.038-.14*(y-1.45))/.012,2))*smoothstep(1.51,1.462,y);
    float notch=exp(-pow(x/.014,2)-pow((y-1.444)/.013,2));
    float throat=exp(-pow(x/.0115,2)-pow((y-1.507)/.012,2));
    float hollow=exp(-pow((x-axis-.031)/.021,2)-pow((y-1.47)/.017,2));
    float nape=.0026*exp(-pow((x-.016)/.014,2))-.0013*exp(-pow(x/.011,2));
    return tone*band*(front*(.0043*sternal+.0025*clavicular-.0038*notch
               +.0021*throat*(1-_Sex)-.0023*hollow)+smoothstep(-.017,-.049,z)*nape);
}

float4 BodyPores(float3 coord,float3 world,float3 n,float bump,out float3 bumped)
{
    float3 dx=ddx(coord),dy=ddy(coord);
    float3 area=cross(dx,dy);
    float3 w=area*area;
    w/=max(1e-20,w.x+w.y+w.z);
    w=max(0,w*w-.008);
    w/=max(.0001,w.x+w.y+w.z);
    float4 grain=0;
    float3 delta=0;
    UNITY_BRANCH if(w.x>0){
        float2 uv=coord.zy+.39;
        float4 t=tex2D(_SkinGrain,uv);
        grain+=t*w.x;delta+=(Bump(n,world,uv,(t.xy-.5)*bump)-n)*w.x;
    }
    UNITY_BRANCH if(w.y>0){
        float2 uv=coord.xz+1.72;
        float4 t=tex2D(_SkinGrain,uv);
        grain+=t*w.y;delta+=(Bump(n,world,uv,(t.xy-.5)*bump)-n)*w.y;
    }
    UNITY_BRANCH if(w.z>0){
        float2 uv=coord.xy;
        float4 t=tex2D(_SkinGrain,uv);
        grain+=t*w.z;delta+=(Bump(n,world,uv,(t.xy-.5)*bump)-n)*w.z;
    }
    bumped=normalize(n+delta);
    return grain;
}
