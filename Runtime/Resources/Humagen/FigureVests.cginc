// Both atlases are linear data. RGB in the dye map stores unlit
// pigment in the same colour coordinates as the other tailor dyes.
sampler2D _FieldNormal, _FieldDye;

void CarrierSurface(float4 chart,float wall,float material,float3 rest,float3 world,float3 view,
    inout float3 albedo,inout float3 n,inout float gloss,inout float ao,
    inout float fabric)
{
    float4 surface=tex2D(_FieldNormal,chart.zw);
    float4 pigment=tex2D(_FieldDye,chart.zw);
    float2 xy=surface.xy*2-1;
    float z=sqrt(max(.18,1-dot(xy,xy)));
    // Bump takes height slopes, not a unit normal. Its dual basis comes
    // from the deformed triangle, with UV3.xy in metres in the flat cut.
    float3 raised=Bump(n,world,chart.xy,xy/z);
    // The return shares both edge UVs with the front, so sampling it
    // directly stretches single texels through the thickness of a pocket.
    // Use a wider pigment footprint and a separate crosswise gusset grain.
    float rim=1-smoothstep(.01,.38,abs(wall-.5));
    float side=step(.0001,wall)*step(wall,.9999);
    float gusset=side*(1-step(.5,material));
    float2 cut=float2(chart.x+chart.y,wall*.031);
    float2 grain=float2(rest.x+rest.y,rest.z);
    float fold=wall-.50-.048*sin(cut.x*164);
    float flute=exp(-74*fold*fold);
    float thread=Thread(abs(wall-.5)*.031-.011,cut.x);
    float seam=abs(wall-.5)-.35;
    float seamShade=exp(-800*seam*seam);
    float3 folded=Bump(n,world,cut,float2(0,-.58*flute*fold*10));
    float face=(1-side)*saturate(1-2*wall)*smoothstep(.055,.29,dot(n,view));
    if(dot(n,raised)>.38)n=normalize(lerp(n,raised,face));
    n=normalize(lerp(n,folded,gusset));
    float4 trim=tex2Dlod(_FieldDye,float4(chart.zw,0,3.3));
    pigment=lerp(pigment,trim,side*.91);
    pigment.rgb*=1+gusset*(.28*thread-.11*seamShade-.16*flute+.15*(MaterialNoise(grain*475)-.5));
    surface.b=lerp(surface.b,.86-.24*wall-.16*flute,side*.89);
    float metal=step(7.5,material);
    float resin=step(6.5,material)-metal;
    fabric=1-step(6.5,material);
    float wear=saturate(2*surface.a-1);
    albedo=pigment.rgb*(1-.40*wall-.16*rim);
    // A broad lobe on moulded resin, tighter on exposed fasteners.
    // Retain rough cloth even at the worn edge of a binding.
    float polish=1-pigment.a;
    gloss=lerp(.075,.64,polish);
    // The stamped metal edges can be smaller than a pixel. Keep
    // their broad reflection with the part as the normal mips flatten.
    gloss=lerp(gloss,.21+.37*polish,resin);
    gloss=lerp(gloss,.435+.42*polish+.058*wear,metal);
    ao*=saturate(surface.b*(1-.39*rim));
}

// UV3 is metric, so bartack pitch, thread spacing and the zipper chain
// stay constant across the grade. UV1.w indexes OffshoreCut.Finish.
void Equipment(float4 chart,float4 detail,float3 rest,float3 world,float3 view,
    inout float3 albedo,inout float3 n,inout float gloss,inout float ao,
    inout float fabric)
{
    float k=round(detail.w);
    if(k>=17){
        CarrierSurface(chart,detail.y,k-17,rest,world,view,albedo,n,gloss,ao,fabric);
        return;
    }
    float2 uv=chart.xy;
    float2 edge=chart.zw;
    float e=min(edge.x,edge.y);
    float2 screen=fwidth(uv);
    float pixel=clamp(max(screen.x,screen.y),.00015,.01);
    float grainFade=saturate(1-pixel*370);
    float noise=MaterialNoise(uv*315)-.5;
    float cloud=MaterialNoise(uv*36)-.5;
    float thread=cos(uv.x*4070)*sin(uv.y*3550)*grainFade;
    float rim=1-smoothstep(.05,.4,abs(detail.y-.5));
    float stitchAlong=edge.x<edge.y?uv.y:uv.x;
    float inset=k==1 || k==12?.010:k==0?.006:.003;
    float band=1-smoothstep(inset-.001,inset+.0006,e);
    float seamLine=1-smoothstep(.0005,.0014+pixel,abs(e-inset));
    float ridge=1-smoothstep(.0001,.0014+pixel,abs(e-inset+.0016));
    float dash=lerp(.6,.5+.5*sin(1640*stitchAlong),saturate(1-pixel*475));
    float crease=cos((uv.x*3+uv.y)*133+cloud*4)*exp(-e*105);
    float2 relief=float2(noise,thread)*.070;
    ao*=1-.26*rim-.13*detail.y;
    fabric=1;
    gloss=.145;

    if(k==3 || k==10 || k==11 || k==14 || k==15){
        // Moulded acetal, signal whistle and softer rubber tabs.
        fabric=0;
        gloss=k==3?.41:k==10?.49:k==15?.58:.26;
        float lip=1-smoothstep(0,.002,e);
        albedo*=1+.11*lip+.055*noise;
        ao*=1-.17*lip;
        relief*=.24;
        if(k==10){
            float window=Coverage(max(.0024-edge.x,abs(uv.y-.031)-.003));
            float ridgeMask=Coverage(abs(uv.x-.008)-.0009);
            albedo=lerp(albedo,float3(.12,.12,.08),window*(1-ridgeMask));
            relief.x+=ridgeMask*.18;
        }
        if(k==14){
            float ribs=Coverage(abs(frac(uv.x/.009)-.5)*.009-.0013)*saturate(1-pixel*105);
            relief.x+=.18*ribs;
            albedo*=1-.24*ribs;
        }
    }else if(k==4 || k==16){
        // SOLAS reflective bead array. Fade the 2.2 mm print before it aliases.
        float2 beadUV=float2(uv.x+uv.y*.5,uv.y*.866)/.0022;
        float2 bead=abs(frac(beadUV)-.5);
        float grid=smoothstep(.15,.47,bead.x+bead.y);
        float cosine=saturate(dot(view,normalize(KeyDirection())));
        float response=pow(cosine,14)*saturate(dot(view,n));
        fabric=0;gloss=.42;
        albedo*=1+.055*noise-.19*grid*saturate(1-pixel*435)+.8*response;
        albedo*=1-.61*Coverage(e-.0014);
        albedo=lerp(albedo,float3(.87,.46,.16),.72*Thread(e-.0035,stitchAlong));
        relief*=.37;
    }else if(k==8){
        float tooth=step(.47,frac(uv.y*188+step(.007,uv.x)*.5));
        float chain=smoothstep(.002,.003,edge.x)*lerp(.66,tooth,saturate(1-355*pixel));
        albedo+=float3(.18,.19,.2)*chain;
        gloss=.19+.24*chain;relief.x+=.075*chain;
    }else{
        float2 toEdge=edge.x<edge.y?float2(1,0):float2(0,1);
        float pad=k==1 || k==0 || k==9 || k==12;
        float lip=1-smoothstep(.001,.006,e);
        albedo*=1+.19*noise+.086*cloud+.076*thread+pad*.075*crease;
        relief+=toEdge*(.107*seamLine-.049*ridge);
        ao*=1-.24*seamLine-.08*lip;
        if(k==2){
            // Raised webbing ribs, two selvedges and box stitches.
            float rib=sin((uv.x+uv.y*.6)*5712)*saturate(1-pixel*820);
            float arrest=Coverage(abs(frac(uv.x/.038+.5)-.5)*.038-.0018);
            float longitudinal=1-smoothstep(.015,.020,edge.y);
            albedo*=1+.10*rib;
            albedo*=1-(.29+.088*thread)*arrest*longitudinal;
            albedo+=.096*Thread(e-.0025,stitchAlong);
            relief.x+=.063*rib;
            gloss=.186;
        }
        if(k==0 || k==9){
            albedo*=1-.24*band;
            float puckers=sin(uv.y*144+uv.x*76+2*cloud)*exp(-edge.x*70);
            relief.x+=.093*puckers;
        }
        if(k==1 || k==12){
            // Fold a 20 mm black edge tape over the cut. Across the back
            // channel, two seams sit either side of the compressed foam.
            float tape=max(rim,Coverage(e-.010));
            float topstitch=Thread(e-.0072,stitchAlong)*(1-rim);
            albedo=lerp(albedo,float3(.071,.087,.107)*(1+.1*noise),tape);
            albedo+=float3(.107,.113,.124)*topstitch;
            if(k==12){
                float channel=abs(frac(uv.y/.046+.5)-.5)*.046;
                float creaseAO=1-smoothstep(.0008,.010,channel);
                float threadLine=Thread(channel-.0045,uv.x);
                ao*=1-.25*creaseAO*(1-tape);
                albedo=lerp(albedo,float3(.63,.18,.067),threadLine*(1-tape)*.63);
                relief.y+=.17*sin(uv.y*136.59)*creaseAO;
            }
            gloss=.206;
            relief.y+=.042*crease;
        }
        if(k==5 || k==7){
            float mesh=sin(uv.x*1760+uv.y*1440)*cos(uv.y*1470-uv.x*1760);
            albedo*=.93+.21*mesh*grainFade+.26*noise;
            gloss=.116;
            if(k==7){
                // A coarse loop field and an overlocked perimeter.
                float pile=(MaterialNoise(uv*630)-.5)*saturate(1-pixel*530);
                albedo*=.93+.4*pile;
                albedo+=.21*Thread(e-.0036,stitchAlong);
                relief+=pile*.20;
                gloss=.062;
            }
        }
        if(k==13){
            float braid=sin((uv.x+uv.y)*2100)*saturate(1-pixel*400);
            albedo*=1+.21*braid;
            gloss=.21;
        }
        if(k==6){
            // A stitched crest with two broken wave bars, centred on the
            // patch via the two edge-distance channels.
            float2 q=float2(edge.x,edge.y);
            float mark=abs(q.y-.006-.44*abs(q.x-.013));
            float mask=(1-smoothstep(.0014,.0021,mark))*smoothstep(.003,.005,e);
            albedo=lerp(albedo,float3(.87,.82,.65),mask);
        }
        albedo+=ridge*dash*float3(.118,.107,.090)*saturate(.003/pixel);
    }
    // At the grazing silhouette of a narrow side band a quad can span
    // unrelated UV islands. Retain the geometric normal at these edges.
    float3 surfaceNormal=Bump(n,world,uv,relief);
    if(k!=2 && rim<.1 && dot(n,view)>.09 && dot(surfaceNormal,n)>.75)n=surfaceNormal;
    albedo=clamp(albedo,.008,1.23);
    ao=saturate(ao);
}
