using System;
using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    internal sealed partial class BodySurface
    {
        // Fit the lower-resolution sewing charts to the registered body.
        // Integrate signed displacement to the local tangent planes, with
        // area weighting so a dense pole cannot pull the whole pattern in.
        // Smooth on the connected chart before constructing any layer.
        struct Facet
        {
            public Vector3 center,normal;
            public float area;
        }

        void FitCharts()
        {
            const float step=.064f;
            var grid=new Dictionary<Vector3Int,List<Facet>>();
            Vector3Int Cell(Vector3 p)=>Vector3Int.FloorToInt(p/step);
            foreach(var f in skin){
                var a=nodes[f.a].p;var b=nodes[f.b].p;var c=nodes[f.c].p;
                var normal=Vector3.Cross(b-a,c-a);
                float area=normal.magnitude;
                if(area<1e-8f)continue;
                var center=(a+b+c)/3;
                var index=Cell(center);
                if(!grid.TryGetValue(index,out var bucket))grid.Add(index,bucket=new List<Facet>());
                bucket.Add(new Facet{center=center,normal=normal/area,area=area});
            }

            var sum=new Vector3[handStart];
            var count=new int[handStart];
            var move=new Vector3[handStart];
            for(int i=0;i<handStart;i++){
                var v=nodes[i];
                float h=v.pattern.y;
                if(h<.52f)continue;
                bool arm=v.part==Region.ArmL || v.part==Region.ArmR;
                float contact=arm?Smooth(.96f,1.14f,h):
                    Smooth(.53f,.72f,h)*(1-Smooth(1.446f,1.52f,h));
                if(contact<=0)continue;
                var shift=Vector3.zero;
                float total=0;
                var cell=Cell(v.p);
                for(int z=-1;z<=1;z++)
                for(int y=-1;y<=1;y++)
                for(int x=-1;x<=1;x++){
                    if(!grid.TryGetValue(cell+new Vector3Int(x,y,z),out var list))continue;
                    foreach(var t in list){
                        var d=t.center-v.p;
                        float w=1-d.sqrMagnitude/(step*step);
                        if(w<=0)continue;
                        w=w*w*t.area;
                        shift+=t.normal*(Vector3.Dot(d,t.normal)*w);
                        total+=w;
                    }
                }
                if(total>1e-8f){
                    // Ease out the skin hollows while retaining the
                    // chest, shoulder slope and depth of the abdomen.
                    float amount=arm?.43f:Mathf.Lerp(.16f,.56f,Smooth(.88f,1.125f,h));
                    move[i]=Vector3.ClampMagnitude(shift/total,.033f)*(contact*amount);
                }
            }

            void Gather(int a,int b,int c){
                sum[a]+=move[b]+move[c];count[a]+=2;
            }
            for(int pass=0;pass<5;pass++){
                Array.Clear(count,0,count.Length);
                Array.Clear(sum,0,sum.Length);
                for(int i=0;i<trunkEnd;i++){
                    var f=panels[i];
                    Gather(f.a,f.b,f.c);Gather(f.b,f.c,f.a);Gather(f.c,f.a,f.b);
                }
                for(int i=0;i<handStart;i++)if(count[i]>0)
                    move[i]=Vector3.Lerp(move[i],sum[i]/count[i],.61f);
            }
            for(int i=0;i<handStart;i++){
                var v=nodes[i];
                float y=v.pattern.y;
                float x=Mathf.Abs(v.p.x);
                // Let the fly, armhole and zipper retain the clearance
                // required for a tight hip fold and the returning tape.
                bool arm=v.part==Region.ArmL || v.part==Region.ArmR;
                float pit=arm?Smooth(1.197f,1.285f,y):Smooth(.048f,.106f,x)*Smooth(1.18f,1.28f,y);
                float zip=(1-Smooth(.026f,.081f,x))*Smooth(1.30f,1.38f,y)*Smooth(.01f,.051f,v.p.z);
                float dart=Smooth(.056f,.106f,v.p.z)*Smooth(1.14f,1.235f,y)*Smooth(1.37f,1.265f,y);
                // The inside of a bent elbow needs the original dart
                // length across both edges of the sleeve.
                float flex=arm?Smooth(.191f,.222f,Mathf.Abs(v.pattern.x)):Smooth(.991f,1.089f,y);
                v.p+=move[i]*flex*(1-pit)*(1-zip)*(1-dart*d.Sex)*Smooth(1.405f,1.325f,y);
                nodes[i]=v;
            }
            BalanceTorso();
            LowerArmhole();
            FairSleeve();
            FairYoke();
        }

        // Horizontal support lines of the registered, undressed body.
        // The convex envelope bridges the spine and sternum. Blend across
        // stations before grading the pattern, to let cloth hang from the
        // chest and distribute volume to the front and back independently.
        void BalanceTorso()
        {
            const int directions=32,rows=25;
            var limits=new float[rows,directions];
            var axes=new Vector2[directions];
            for(int j=0;j<directions;j++){
                float angle=j*(2*Mathf.PI/directions);
                axes[j]=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
            }
            for(int i=0;i<rows;i++){
                float h=Torso(i,8).p.y;
                foreach(var f in skin){
                    var a=nodes[f.a];var b=nodes[f.b];var c=nodes[f.c];
                    if((a.p.y<h)==(b.p.y<h) && (b.p.y<h)==(c.p.y<h))continue;
                    void Edge(Node x,Node y)
                    {
                        if((x.p.y<h)==(y.p.y<h))return;
                        if(x.part==Region.ArmL || x.part==Region.ArmR ||
                            y.part==Region.ArmL || y.part==Region.ArmR)return;
                        var p=x.p+(y.p-x.p)*((h-x.p.y)/(y.p.y-x.p.y));
                        for(int j=0;j<directions;j++){
                            var u=axes[j];
                            limits[i,j]=Mathf.Max(limits[i,j],p.x*u.x+p.z*u.y);
                        }
                    }
                    Edge(a,b);Edge(b,c);Edge(c,a);
                }
            }
            var shifts=new Vector2[rows,directions];
            for(int i=0;i<rows;i++)
            for(int j=0;j<directions;j++){
                var v=Torso(i,j);
                var p=new Vector2(v.p.x,v.p.z);
                var axis=p.normalized;
                float distance=.08f;
                for(int l=0;l<directions;l++){
                    float projection=Vector2.Dot(axes[l],axis);
                    if(projection<.32f)continue;
                    float intercept=limits[i,l]-Vector2.Dot(axes[l],p);
                    distance=Mathf.Min(distance,intercept/projection);
                }
                float central=Smooth(.27f,.74f,Mathf.Abs(axis.y));
                float pit=Smooth(1.19f,1.35f,v.pattern.y)*(1-central);
                float neck=Smooth(1.481f,1.415f,v.pattern.y);
                float belt=Smooth(.90f,1.05f,v.pattern.y);
                float control=Mathf.Lerp(Smooth(.91f,1.06f,v.pattern.y),1,central);
                float ease=Mathf.Lerp(.006f,-.002f,central);
                shifts[i,j]=axis*(Mathf.Clamp(distance+ease,-.060f,.028f)
                    *neck*control*(1-pit)*Mathf.Lerp(.78f,.96f,belt));
            }
            for(int i=0;i<rows;i++)
            for(int j=0;j<directions;j++){
                Vector2 avg=default;
                float total=0;
                for(int u=Math.Max(0,i-2);u<=Math.Min(rows-1,i+2);u++)
                for(int v=-2;v<=2;v++){
                    float w=(3-Math.Abs(v))*(3-Math.Abs(i-u));
                    avg+=shifts[u,(j+v+32)%32]*w;total+=w;
                }
                var delta=Vector2.Lerp(shifts[i,j],avg/total,.72f)*Smooth(0,3,i);
                int index=TorsoIndex(i,j);
                var node=nodes[index];
                node.p+=new Vector3(delta.x,0,delta.y);
                nodes[index]=node;
            }
            // Shape the back panel around the blades. A short, shallow
            // dart removes length at the neck, not at the waist.
            for(int i=0;i<handStart;i++){
                var v=nodes[i];
                bool arm=v.part==Region.ArmL || v.part==Region.ArmR;
                if(v.part!=Region.Trunk && !arm)continue;
                float h=rig.PatternY(v.p.y);
                float x=Mathf.Abs(v.p.x)*.195f/rig.Bind[8].x;
                float z=v.p.z;
                float middle=Bell(x,.087f);
                float back=Smooth(-.008f,-.065f,z);
                float front=Smooth(.008f,.066f,z);
                float high=Smooth(1.254f,1.371f,h);
                float baseBand=Smooth(.948f,1.078f,h)*Smooth(1.532f,1.484f,h);
                float blade=Smooth(.084f,.155f,x)*Smooth(.41f,.303f,x)*Bell(h-1.414f,.088f);
                blade*=1-.58f*Smooth(1.03f,1.16f,rig.ArmGirth)*Smooth(.26f,.14f,x);
                v.p.z-=(.019f+.010f*Smooth(.19f,.274f,x))*blade*Smooth(.006f,-.043f,z);
                if(arm){
                    float depth=Smooth(.025f,-.026f,z);
                    float gusset=Smooth(.19f,.273f,x)*Smooth(.421f,.321f,x);
                    v.p.y-=.022f*depth*gusset*Smooth(1.492f,1.399f,h);
                }
                if(!arm){
                    float take=middle*baseBand;
                    v.p.z+=(.012f+.007f*high)*back*take;
                    v.p.z-=(.013f+.006f*d.Sex)*front*take*Smooth(1.10f,1.308f,h);
                    float side=Smooth(.061f,.15f,x)*Bell(h-1.249f,.110f);
                    v.p.x-=Mathf.Sign(v.p.x)*.018f*side;
                }
                nodes[i]=v;
            }
        }

        // Lower the side seam and carry the matching dart through
        // the inside of the sleeve. The crown stays on the acromion.
        void LowerArmhole()
        {
            for(int i=0;i<handStart;i++){
                var v=nodes[i];
                bool arm=v.part==Region.ArmL || v.part==Region.ArmR;
                if(v.part!=Region.Trunk && !arm)continue;
                var p=v.p;
                float y=rig.PatternY(p.y);
                float x=Mathf.Abs(p.x)*.195f/rig.Bind[8].x;
                float under=Smooth(1.156f,1.316f,y)*Smooth(1.445f,1.326f,y)
                    *Smooth(.082f,.142f,x)*Smooth(.405f,.222f,x)*Smooth(.080f,.019f,Mathf.Abs(p.z));
                v.p.y-=.026f*under;
                v.p.x+=Mathf.Sign(p.x)*.006f*under;
                nodes[i]=v;
            }
        }

        // Resolve sharp changes of direction between adjacent strips at
        // the shoulder. A crease over 80 degrees can bury the sleeve dart.
        void FairSleeve()
        {
            var ring=new Vector3[20];
            var follow=new float[20];
            for(int pass=0;pass<2;pass++)
            for(int s=0;s<2;s++)
            for(int i=12;i<=18;i++){
                if(i==18 && d.Shoulders<=.422f)continue;
                for(int j=0;j<20;j++){
                    var n=nodes[arms[s,i,j]];
                    ring[j]=n.p;
                    follow[j]=n.weight.boneIndex0==2?n.weight.weight1:n.weight.weight0;
                }
                for(int j=0;j<20;j++){
                    int k=arms[s,i,j];
                    var v=nodes[k];
                    var a=ring[(j+19)%20]-v.p;
                    var b=ring[(j+1)%20]-v.p;
                    float turn=Vector3.Dot(a.normalized,b.normalized);
                    float ridge=.28f*Smooth(-.26f,.04f,turn);
                    // On thin arms the deltoid dart narrows to a pair
                    // of acute triangles. Fair both sides of the ridge.
                    float slim=.256f*Smooth(.97f,.85f,rig.ArmGirth)*Smooth(12,15,i);
                    float broad=.256f*Smooth(.422f,.458f,d.Shoulders)*Smooth(12,15,i)
                        *Smooth(.002f,.031f,v.pattern.z)*Smooth(.183f,.207f,Mathf.Abs(v.pattern.x));
                    v.p+=(pass==0 && i<18?Mathf.Max(ridge,Mathf.Max(slim,broad)):broad)*(a+b);
                    if(broad>0 && i>=16){
                        float delta=follow[(j+19)%20]+follow[(j+1)%20]-2*follow[j];
                        v.weight=Pair(2,s==0?5:8,follow[j]+broad*delta);
                    }
                    nodes[k]=v;
                }
            }
        }

        // A slim arm can leave a hard ridge across the rear shoulder
        // seam. Ease the two rows between the cap and the back panel
        // before drafting the shirt and the vest over them.
        void FairYoke()
        {
            float ease=Smooth(.96f,.85f,rig.ArmGirth);
            if(ease<=0)return;
            var ring=new Vector3[20];
            for(int s=0;s<2;s++)
            for(int i=19;i<=20;i++){
                for(int j=0;j<20;j++)ring[j]=nodes[arms[s,i,j]].p;
                for(int j=0;j<20;j++){
                    int k=arms[s,i,j];
                    var v=nodes[k];
                    float rear=Smooth(.003f,-.022f,v.pattern.z)*Smooth(.218f,.244f,Mathf.Abs(v.pattern.x));
                    v.p+=.105f*ease*rear*(ring[(j+19)%20]+ring[(j+1)%20]-2*v.p);
                    nodes[k]=v;
                }
            }
        }
    }
}
