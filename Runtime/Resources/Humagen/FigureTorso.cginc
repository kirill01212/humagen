// A rounded bony prominence: flatter top and a firmer rim than Spot.
float Knob(float2 p,float2 centre,float2 width)
{
    float2 q=(p-centre)/width;
    float r=dot(q,q);
    return exp(-r*sqrt(r));
}

// Bones and tendons under thin skin: knee, ankle, elbow, wrist
// and collarbone on the cutting chart. Fat covers them more slowly than it
// covers muscle relief, so the scale follows the fat index, not the tone.
float JointRelief(float3 q)
{
    float x=abs(q.x),y=q.y,z=q.z;
    float2 p=float2(x,y);
    float lean=1-.55*_PalmFat;
    float front=smoothstep(0,.035,z),back=smoothstep(0,.035,-z);
    // Knee: patella over the joint, its ligament down to the tibial
    // tuberosity with soft hollows beside it, vastus medialis above inside.
    float knee=.0064*Knob(p,float2(.098,.478),float2(.021,.023))
        +.0026*Spot(p,float2(.098,.443),float2(.0075,.017))
        +.0022*Spot(p,float2(.098,.417),float2(.011,.010))
        -.0024*Spot(p,float2(.121,.452),float2(.008,.018))
        -.0018*Spot(p,float2(.075,.452),float2(.008,.018))
        +.0040*Spot(p,float2(.073,.512),float2(.017,.032));
    // Behind the knee the hamstring tendons frame the popliteal hollow.
    float hollow=.0016*Spot(p,float2(.071,.47),float2(.007,.04))
        +.0016*Spot(p,float2(.124,.47),float2(.007,.04));
    // Ankle: lateral malleolus lower and further back than the medial one,
    // the Achilles tendon between hollows at the back.
    float ankle=.0060*Knob(p,float2(.128,.079),float2(.010,.013))*exp(-pow((z+.012)/.018,2))
        +.0054*Knob(p,float2(.064,.091),float2(.010,.013))*exp(-pow(z/.02,2))
        +.0030*Spot(p,float2(.095,.13),float2(.008,.045))*smoothstep(.02,.045,-z)
        -.0016*Spot(p,float2(.073,.12),float2(.008,.03))*back
        -.0016*Spot(p,float2(.117,.12),float2(.008,.03))*back;
    // Elbow on the hanging arm: olecranon behind the joint, the medial
    // epicondyle inside, a faint lateral one outside.
    float elbow=.0058*Knob(p,float2(.207,1.132),float2(.013,.016))*smoothstep(.005,.03,-z)
        +.0032*Knob(p,float2(.171,1.150),float2(.009,.011))*exp(-pow(z/.022,2))
        +.0013*Spot(p,float2(.242,1.150),float2(.008,.012))*exp(-pow(z/.022,2));
    // Wrist: head of the ulna on the back, little finger side.
    float wrist=.0032*Knob(p,float2(.226,.902),float2(.008,.009))*exp(-pow((z+.013)/.012,2));
    // Collarbone: a rounded shaft over the existing arch of BodyRelief and
    // a shallow hollow under it. Fat fills both sooner than the joints.
    float arch=1.443+.17*x-.012*exp(-pow(x*23,2));
    float collar=(.0019*Spot(p,float2(.075,arch+.002),float2(.058,.012))
        -.0006*Spot(p,float2(.085,arch-.019),float2(.04,.016)))*smoothstep(.01,.04,z)
        *(1-.45*_PalmFat);
    float legs=step(x,.16)*step(y,.70);
    return lean*((knee*front+hollow*back+ankle)*legs+(elbow+wrist)*step(.15,x)*step(.86,y)
        +collar*step(x,.15)*step(1.3,y));
}

// Gaussian of a scaled offset; safe for negative arguments.
float Bell1(float u){return exp(-u*u);}

// Deltoid on the hanging arm's chart: anterior, lateral and
// posterior heads over the shoulder with shallow grooves between them, a
// V whose border meets the biceps in front and the triceps behind, and a
// dimple at its insertion on the humerus. The angle is taken about the
// joint axis: 0 lateral, +90 in front. Matches BodySurface.ShapeArm.
float DeltoidRelief(float3 q)
{
    float y=q.y;
    if(y<1.27 || y>1.47)return 0;
    float t=degrees(atan2(q.z,abs(q.x)-.195));
    float a=abs(t);
    float f=saturate((y-1.305)/.125);
    float border=lerp(12,100,pow(f,.8));
    float inside=smoothstep(border+18,border-6,a);
    float heads=Bell1((t-60)/26)*Bell1((y-1.392)/.032)
        +Bell1(t/24)*Bell1((y-1.366)/.046)
        +Bell1((t+60)/26)*Bell1((y-1.392)/.032);
    float grooves=Bell1((a-31)/7)*smoothstep(1.335,1.37,y)*(1-smoothstep(1.41,1.44,y));
    float edge=Bell1((a-border-6)/13)*smoothstep(1.30,1.325,y)*(1-smoothstep(1.405,1.44,y));
    float insertion=Bell1(t/16)*Bell1((y-1.302)/.012);
    return .0020*heads*inside-.0008*grooves-.0012*edge-.0011*insertion;
}

// Bony landmarks of the trunk: the costal margin from the
// xiphoid down to the tenth rib, the anterior superior iliac spine with
// the crest running back from it, the inguinal line from the spine to
// the pubic tubercle (it fades before the pubis, which stays smooth),
// and behind, the posterior spines that show as dimples over the sacrum
// and the medial border and lower angle of each shoulder blade. Fat
// hides bone more slowly than muscle, so the scale is leanness.
float TrunkLandmarks(float2 p,float z,float tone,float lean)
{
    float x=p.x,y=p.y;
    float front=smoothstep(.0,.05,z),rear=smoothstep(.0,.05,-z);
    float margin=1.25-.45*x-2.7*x*x;
    float costal=(.0012*Bell1((y-margin-.006)/.019)-.0007*Bell1((y-margin+.022)/.025))
        *tone*smoothstep(.012,.03,x)*(1-smoothstep(.11,.15,x));
    float spine=.0021*Knob(p,float2(.118,.99),float2(.015,.019));
    float crest=.0008*Spot(p,float2(.121,.997),float2(.017,.015))*front;
    // Inguinal line: distance to the segment from the pubic tubercle
    // (.03,.905) to the spine (.118,.99).
    float2 d=float2(.088,.085);
    float u=saturate(dot(p-float2(.03,.905),d)/dot(d,d));
    float gap=length(p-float2(.03,.905)-u*d);
    float inguinal=-.0009*Bell1(gap/.015)*smoothstep(.25,.5,u)*smoothstep(1,.84,u)*tone;
    float sacrum=-.0060*Spot(p,float2(.044,.998+.036*_Sex),float2(.021,.019))*(.4+.6*lean);
    float edge=.0013*Bell1((x-.068-.12*(1.43-y))/.008)-.0012*Bell1((x-.052-.12*(1.43-y))/.012);
    float blade=(edge*smoothstep(1.28,1.31,y)*(1-smoothstep(1.41,1.44,y))
        +.0010*Spot(p,float2(.087,1.285),float2(.020,.016)))*(.5+.5*tone);
    return lean*(front*(costal+spine+inguinal)+crest+rear*blade)+rear*sacrum;
}

// Height in metres on the unposed cutting chart. Convert its derivatives
// in the posed surface basis so the map follows the clavicle and arm.
void BodyRelief(float3 q,float3 world,float tone,float limb,float fold,inout float3 n)
{
    float x=abs(q.x),y=q.y,z=q.z;
    float2 p=float2(x,y);
    float front=smoothstep(.014,.060,z);
    float rear=smoothstep(.014,.060,-z);
    // limb: the arm's share of the skinning. The arm's chart holds above
    // one half, the trunk's below; each relief fades out before the seam.
    float arm=smoothstep(.5,.8,limb),body=smoothstep(.5,.2,limb);
    float soft=_PalmFat;
    float male=1-_Sex;
    float arch=1.443+.17*x-.012*exp(-pow(x*23,2));
    float breast=1.305-.016*soft;
    float rib=1.236-.58*x;

    // Clavicle ridge and supraclavicular hollow.
    float h=.0036*Spot(p,float2(.073,arch),float2(.062,.011))
           -.0026*Spot(p,float2(.075,arch+.020),float2(.056,.022))
           -.0021*Spot(p,float2(0,1.335),float2(.014,.085))*(.4+.6*male);

    // Male pectoralis major: arched lower border curving up toward the axilla
    // and terminating cleanly away from the sternum (no horizontal step on lean
    // male builds, no dark under-breast groove on female builds).
    float pecCurve=breast-.042+.028*smoothstep(.065,.138,x)+.008*smoothstep(.055,.018,x);
    float pecSpan=smoothstep(.018,.052,x)*(1-smoothstep(.132,.162,x));
    h+=male*(+.0038*Spot(p,float2(.072,breast+.004),float2(.054,.044))*smoothstep(.010,.038,x)
            -.0022*Spot(p,float2(.080,pecCurve),float2(.052,.024))*pecSpan);

    // Abdominal relief: broad soft musculature on athletic lean builds,
    // faded out on low-muscle / higher-fat builds so soft builds have no incised lines.
    float absGain=smoothstep(.40,.84,tone)*(1-soft)*(1-.74*_Sex);
    float core=-.0014*Spot(p,float2(0,1.145),float2(.015,.088))*smoothstep(1.088,1.125,y)
           +.0030*Spot(p,float2(.038,1.148),float2(.028,.098))
           -.0012*Spot(p,float2(.072+.008*sin(19*y),1.141),float2(.014,.076))
           +.0010*Spot(p,float2(.082,rib),float2(.048,.026))
           -.0011*Spot(p,float2(.042,1.152+.08*x),float2(.036,.017))
           -.0009*Spot(p,float2(.040,1.094+.10*x),float2(.035,.017));
    h=front*(h+core*absGain);

    // Spine: the furrow between the erectors is deep over the
    // loin, 55-62% of stature, shallow over the thorax and on a woman nearly
    // gone above the waist. The erector columns stand out over the loin.
    float blade=1.401-.65*(.105-x);
    float loin=Bell1((y-1.05-.02*_Sex)/.075);
    float thorax=smoothstep(1.10,1.18,y)*smoothstep(1.46,1.36,y)*(1-.8*_Sex);
    h+=rear*(-(.0055*loin+.0010*thorax)*Bell1(x/(.010+.008*loin))
        +.0036*Spot(p,float2(.036,1.07+.02*_Sex),float2(.020,.12))
        +.0050*Spot(p,float2(.088,blade),float2(.044,.041))
        -.0016*Spot(p,float2(.089,blade-.055),float2(.035,.020))
        +.0036*Spot(p,float2(.053,1.48-.91*x),float2(.04,.036)));
    h*=body;
    float tendons=.0022*Spot(p,float2(.214,1.245),float2(.029,.063))*front
        -.0022*Spot(p,float2(.209,1.146),float2(.031,.014))*front
        +.0029*Spot(p,float2(.223,1.202),float2(.035,.058))*rear
        +.0021*Spot(p,float2(.228-.11*(y-1),1.015),float2(.009,.080));
    float leg=.0024*Spot(p,float2(.112,.636),float2(.026,.092))*front
        +.0031*Spot(p,float2(.079,.350),float2(.029,.077))*rear
        -.0027*Spot(p,float2(.102,.439),float2(.035,.017))*rear;
    float lean=saturate(1.25-1.3*_PalmFat);
    float trunk=body*TrunkLandmarks(p,z,tone,lean*(1-fold));
    n=Relief(n,world,tone*(h+(tendons+DeltoidRelief(q))*arm+leg*body)+trunk+(arm+body)*JointRelief(q));
}
