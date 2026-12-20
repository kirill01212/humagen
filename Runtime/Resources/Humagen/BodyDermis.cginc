// Pigment and relief are evaluated in head and palm space. These coordinates
// precede the bone transforms so the details stay fixed during a stroke.
// (Spot and _PalmFat are declared in Figure.shader before FigureTorso.)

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

// Landmarks are in the registered hand, before finger flexion.
// The little finger ends well before the other three.
// finger (i.cloth, skin only): s along the finger (MCP 0, PIP .40, DIP .72,
// tip 1, palm/wrist < 0), w across the finger (-1..1, 0 = axis),
// d dorsovolar (+1 nail side, -1 pad, 0 side wall), fm finger mask
// (0 palm/wrist, 1 fingers). Zero finger disables every finger effect.
// No Relief/Coverage/fwidth call sits behind any branch: the caller feeds
// k (wrist mask) and this function blends by it, so ddx()/ddy() never
// split across the 2x2 quad at the wrist/palm boundary.
void Palm(float3 q,float4 finger,float3 world,float dust,float3 skin,float k,
          inout float3 dye,inout float3 n,inout float gloss,inout float cavity)
{
    float3 dye0=dye;
    float gloss0=gloss,cavity0=cavity;
    float x=abs(q.x),y=q.y,z=q.z;
    float s=finger.x,w=finger.y,d=finger.z,fm=finger.w;
    float dorsal=smoothstep(.195,.21,x);
    // Finger-space distance fades: s is ~10x finer than world y was, so
    // PIP/DIP folds and nail borders survive at 4 m while fine wrinkles
    // (cuticle, stroke detail) still fade before they alias.
    float fwS=fwidth(s);
    float fineFade=1-smoothstep(.045,.14,fwS);
    float macroFade=1-smoothstep(.08,.25,fwS);
    float fineKeep=max(fineFade,.25);
    float macroKeep=max(macroFade,.45);
    float2 p=float2(z,y);
    float joint=0,cord=0;
    [unroll] for(int i=0;i<4;i++){
        float root=i==0?.029:i==1?.005:i==2?-.015:-.03;
        float base=i==3?.803:.792;
        float z0=lerp(root,.55*root-.003,smoothstep(base,.878,y));
        float2 dd=p-float2(z0,base);
        joint+=Spot(dd,0,float2(.007,.008));
        cord+=Spot(dd,float2(0,.034),float2(.0029,.031));
    }
    float relief=(1-.62*_PalmFat)*(1-.26*_Sex)*dorsal;
    float vein=Spot(p,float2(-.01+.004*sin(172*y),.836),float2(.0019,.027))*relief;
    // Knuckles and extensor tendons read on the back of a lean hand; the
    // tendons fan out from the wrist.
    float fan=0;
    [unroll] for(int j=0;j<4;j++){
        float root=j==0?.029:j==1?.005:j==2?-.015:-.03;
        float t=saturate((y-.80)/.075);
        fan+=Spot(float2(z-lerp(root,.004,t*t),y),float2(0,.835),float2(.0032,.032));
    }
    // Nails: plate on the distal phalanx, centre s0=.875, half-length .11,
    // half-width .66 (w units), rounded corners. Coverage() AA's the edge
    // at any distance; the plate itself is never distance-faded away.
    float nailFace=fm*smoothstep(.22,.52,d)*smoothstep(.68,.75,s);
    // Isotropic nail space: both axes in plate half-extents, so the corner
    // radius and cuticle band are even all round (same coverage in w and s).
    // Centre is slightly distal and the plate slightly shorter: natural,
    // not a long false nail.
    float2 nailUV=float2(w/.64,(s-.890)/.092);
    float nailDist=Rect(nailUV,float2(1.0,1.0),.40);
    float plate=nailFace*Coverage(nailDist);
    float cuticle=nailFace*Coverage(abs(nailDist-.03)-.065)*(1-smoothstep(.935,.955,s));
    float lunula=plate*(1-smoothstep(.38,.45,abs(w)))
        *smoothstep(.795,.815,s)*(1-smoothstep(.835,.850,s));
    float freeEdge=plate*smoothstep(.945,.955,s)*(1-smoothstep(.982,.990,s));
    // Dorsal joint wrinkling: PIP (s .36..44, 2-3 lines) and DIP (s .69..75,
    // 1-2 lines), noise-modulated along w and falling off to the sides.
    float dorsSide=smoothstep(.22,.52,d);
    float palmSide=smoothstep(.22,.52,-d);
    float sideFall=exp(-w*w*1.1);
    // fingerSafe gates every finger-space crease out of the palm->finger
    // boundary ring (fm in (0,1), e.g. the thumb base): s sweeps through 0
    // inside one triangle there, and un-gated s-peaks would zigzag Relief.
    float fingerSafe=smoothstep(.80,.98,fm);
    float noise1=MaterialNoise(float2(w*2.5+13.7,s*30));
    float noise2=MaterialNoise(float2(w*3.5+7.3,s*42));
    float pipEnv=smoothstep(.355,.375,s)*(1-smoothstep(.425,.445,s));
    float dipEnv=smoothstep(.685,.700,s)*(1-smoothstep(.740,.752,s));
    float pipLines=pipEnv*(.35+.65*(.5+.5*sin(6.283*(s-.36)/.03+noise1*1.4)))*sideFall;
    float dipLines=dipEnv*(.40+.60*(.5+.5*sin(6.283*(s-.69)/.045+noise2*1.2)))*sideFall;
    float dorsalLines=(pipLines+dipLines)*dorsSide*fingerSafe;
    // Proud joint volumes (soft blush, not the 1.2.0 red bumps). MCP comes
    // from the p-space knuckle spots (joint), not from s: no s-jump at the
    // palm/finger or thumb boundary ring.
    float mcpBump=joint*dorsal;
    float pipBump=exp(-pow((s-.40)/.03,2))*dorsSide*fingerSafe*sideFall;
    float dipBump=exp(-pow((s-.72)/.025,2))*dorsSide*fingerSafe*sideFall;
    // Palmar flexion folds: MCP single, PIP double, DIP single. Transverse
    // falloff keeps them off the side walls (no dark ring around fingers),
    // MCP is softened so no solid line forms at the palm/finger junction,
    // and dies toward +z (thumb side).
    float palmFall=exp(-w*w*.65);
    float mcpFold=exp(-pow((s-.02)/.014,2))*palmSide*fingerSafe*palmFall*.55
        *(1-smoothstep(.04,.055,z))*smoothstep(.825,.808,y);
    float pipFold=(exp(-pow((s-.392)/.012,2))+exp(-pow((s-.408)/.012,2)))*palmSide*fingerSafe*palmFall;
    float dipFold=exp(-pow((s-.72)/.014,2))*palmSide*fingerSafe*palmFall;
    float creaseFold=(mcpFold+pipFold+dipFold)*macroKeep;
    // Palm-only masks: palmar surface of the palm proper (fm < 1, not
    // dorsal) and the finger pads, and the transverse + thenar palm lines.
    float palmMask=(1-smoothstep(.35,.55,dorsal))*(1-fm);
    // A wide soft falloff over the palm: no semicircular tone boundary.
    float inPalm=(1-smoothstep(.79,.90,y))*palmMask;
    float padMask=palmSide*fingerSafe*(1-smoothstep(.55,.75,abs(w)))
        *smoothstep(-.05,.05,s)*(1-smoothstep(.30,.40,s));
    float transverse=exp(-pow(abs(y-.848+.0016*cos(z*148)),2)*230000)*palmMask;
    // Thenar crease: an arc around the thenar mound (centre z=.025, y=.840),
    // radius ~.024. The mound lies toward +z (thumb side), not abs(x).
    float thenar=exp(-pow((length(float2(z-.030,(y-.840)*.9))-.024)/.006,2))*palmMask*smoothstep(.042,.024,z)*smoothstep(.805,.825,y)*.55;
    float palmLines=(transverse+thenar)*macroKeep;
    // Side occlusion between fingers, strongest toward the webs.
    float sideOcc=smoothstep(.65,.85,abs(w))*smoothstep(-.05,.05,s)
        *(1-smoothstep(.25,.35,s))*fingerSafe*smoothstep(.044,.028,z);
    float hHand=.00052*vein+(.0013*cord+.0015*fan)*relief+.0033*joint*relief;
    hHand+=.00038*plate-.00022*cuticle*fineKeep;
    hHand-=.00030*dorsalLines*fineKeep+.00028*creaseFold;
    hHand+=.00040*mcpBump+.00055*pipBump+.00045*dipBump;
    hHand-=.00019*transverse*macroKeep+.00012*thenar*macroKeep;
    float h=(1-k)*JointRelief(q)+k*hHand;
    n=Relief(n,world,h);
    // Soft tonal alignment: warm, slightly lighter palm without a hard
    // k-line, then palmar warmth and pad lift. No sharp dye step.
    dye=lerp(skin,dye,.18)+skin*.014*dust;
    dye+=(inPalm*.6+padMask*.4)*float3(.012,.006,.002);
    dye*=1+mcpBump*float3(.055,-.025,-.025)
        +pipBump*float3(.040,-.018,-.018)+dipBump*float3(.032,-.014,-.014);
    dye*=1-.09*creaseFold-.10*dorsalLines*fineKeep-.08*palmLines;
    dye*=1-.15*cuticle*fineKeep;
    dye+=vein*float3(-.039,-.021,.006);
    float3 keratin=dye*float3(.96,.84,.84)+float3(.14,.11,.11);
    dye=lerp(dye,keratin,plate);
    dye+=lunula*float3(.07,.06,.05)+freeEdge*float3(.09,.08,.065);
    gloss=lerp(gloss,.58,plate);
    cavity=lerp(cavity,1,.65)+.08*cord*relief
        -.12*creaseFold-.14*cuticle*fineKeep-.10*dorsalLines*fineKeep;
    cavity*=1-.18*sideOcc;
    // Wrist fade: k=0 is pure JointRelief skin, k=1 is the full hand.
    dye=lerp(dye0,dye,k);
    gloss=lerp(gloss0,gloss,k);
    cavity=lerp(cavity0,cavity,k);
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
