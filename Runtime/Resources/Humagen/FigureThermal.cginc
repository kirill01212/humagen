// Graphite stretch jersey. The chart belongs to this shell, not to skin.
float ThermalStitch(float d,float width) {
    float aa=max(.0001,.55*fwidth(d));
    return 1-smoothstep(width-aa,width+aa,abs(d));
}
void Thermal(float4 q,float lining,float3 world,inout float3 base,inout float3 n,inout float gloss,inout float ao)
{
    float x=abs(q.x),y=q.y,z=q.z,s=q.w;
    float leg=y-.153;
    float sleeve=.229-s;
    float neck=1.501-y-.006*smoothstep(-.016,.059,z);
    float margin=min(min(leg,sleeve),neck);
    float border=min(min(leg-.018,sleeve-.022),neck-.014);
    float arm=smoothstep(-.04,.03,s);
    float rise=smoothstep(.74,1.085,y);
    float calf=1-smoothstep(.32,.66,y);
    float side=abs(z-.011+.028*calf)-.058+.027*rise-.022*smoothstep(1.12,1.31,y)+.038*calf;
    float underarm=smoothstep(.083,.142,x);
    float raglan=s+.065+.53*(y-1.36)-.033*smoothstep(.024,.103,z);
    float belt=y-.898-.36*x;
    float band=1-smoothstep(-.001,.001,border);
    float contour=ThermalStitch(border-.001,.0011)+ThermalStitch(border+.004,.00072);
    float panel=underarm*(1-smoothstep(.0,.002,side))*(1-arm);
    float front=1-smoothstep(-.003,.001,raglan);
    float shin=y-.424+.60*z+.21*x;
    float seam=min(abs(shin),min(abs(raglan),abs(belt)));
    float joint=max(ThermalStitch(side,.0017)*underarm*(1-arm),ThermalStitch(seam,.0016));
    float2 uv=float2(q.x+.68*z,y+.33*z);
    float grain=MaterialNoise(uv*372)-.5;
    float3 cloth=lerp(float3(.137,.181,.214),float3(.096,.132,.171),front);
    cloth=lerp(cloth,float3(.047,.074,.107),panel);
    cloth=lerp(cloth,float3(.126,.162,.183),1-smoothstep(-.002,.002,shin));
    float tape=ThermalStitch(shin+.009,.0032)*smoothstep(.085,.134,x);
    cloth=lerp(cloth,float3(.39,.52,.54),tape);
    cloth=lerp(cloth,float3(.045,.065,.085),band);
    cloth=lerp(cloth,float3(.242,.302,.331),.58*saturate(contour));
    cloth*=1-.38*joint;
    // Reflective knit on the top of the left sleeve only.
    float bar=max(ThermalStitch(s+.34*z-.189,.0024),ThermalStitch(s+.34*z-.198,.0024));
    bar*=smoothstep(.16,.21,q.x)*smoothstep(1.394,1.415,y)*(1-smoothstep(.012,.014,abs(z-.014)));
    cloth=lerp(cloth,float3(.63,.718,.72),bar);
    float stretch=length(cross(ddx(world),ddy(world)))/max(1e-12,length(cross(ddx(q.xyz),ddy(q.xyz))));
    float compress=1-smoothstep(.45,.94,stretch);
    float hip=exp2(-268*(y-.842)*(y-.842))*smoothstep(.012,.11,z);
    float pit=exp2(-189*(y-1.28)*(y-1.28)-232*(s+.009)*(s+.009));
    float waist=exp2(-194*(y-1.063)*(y-1.063));
    float hock=exp2(-550*(y-.496)*(y-.496))*(1-smoothstep(-.025,.033,z));
    float fold=hock*sin(225*y+50*x+28*z)+waist*sin(174*y+15*z+1.75*sin(29*q.x-32*z))
        +hip*sin(185*y-81*x+2.06*cos(36*x+8*y))
        +pit*sin(212*y+75*s+1.82*cos(45*s-18*z));
    float amount=(.20+.73*compress)*(1-band)*(1-lining);
    base=cloth*(1+.055*grain+.118*amount*fold)*lerp(1,.55,lining);
    n=normalize(lerp(n,Relief(n,world,.00137*fold),amount));
    ao*=.986-.12*ThermalStitch(margin,.002)-.22*joint;
    gloss=.18+.055*band+.025*grain;
}
