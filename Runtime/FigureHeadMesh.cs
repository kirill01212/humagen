using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        sealed partial class Tailor
        {
            static float Bell(float x,float width)
            {
                float t=x/width;
                return Mathf.Exp(-t*t);
            }

            void Cap(Vector3 origin)
            {
                var band=origin+new Vector3(0,.130f,-.008f);
                var crown=new (float y,float x,float depth,float z)[]{
                    (-.009f,.09f,.108f,0f),(.000f,.094f,.114f,0f),(.023f,.095f,.114f,0f),
                    (.052f,.091f,.108f,-.001f),(.071f,.081f,.097f,-.005f),(.087f,.062f,.074f,-.004f),
                    (.095f,.036f,.043f,-.004f),(.098f,.001f,.001f,-.005f)
                };
                Loft(band,Orange,crown,.96f,36,p=>{
                    p.y+=p.z*.15f;
                    return p;
                },p=>Color.Lerp(Poppy,Orange,Smooth(-.08f,.06f,p.z)));
                Loft(band,Navy,new[]{(-.010f,.093f,.111f,0f),(-.005f,.094f,.114f,0f),(.001f,.094f,.114f,0f)},
                     .96f,36,p=>p+Vector3.up*p.z*.15f);
                Vector3 Visor(float f,float x,float y)
                {
                    float a=x*x;
                    float root=.112f*Mathf.Sqrt(1-.69f*a);
                    return band+new Vector3(x*(.078f+.008f*f),.013f-.005f*f-.014f*a+y,Mathf.Lerp(root,.172f-.077f*a,f));
                }
                Grid(6,23,false,(i,j)=>Visor(i/5f,j/11f-1,0),Poppy);
                Grid(6,23,false,(i,j)=>Visor(i/5f,1-j/11f,-.0055f),Navy);
                Grid(2,23,false,(i,j)=>Visor(1,j/11f-1,-.0055f*i),Orange);
                Grid(2,23,false,(i,j)=>Visor(0,1-j/11f,-.0055f*i),Navy);
                for(int side=-1;side<=1;side+=2)
                    Grid(2,6,false,(i,j)=>Visor(j/5f,side,-.0055f*i),Poppy);
                Oval(band+new Vector3(0,.099f,0),new Vector3(.010f,.006f,.010f),Poppy);
                for(int i=0;i<6;i++)
                {
                    float a=i*Mathf.PI/3;
                    var seam=new Vector3[crown.Length-1];
                    for(int k=1;k<crown.Length;k++)
                    {
                        var r=crown[k];
                        float z=r.z+r.depth*Super(Mathf.Sin(a),.96f);
                        seam[k-1]=band+new Vector3(r.x*Super(Mathf.Cos(a),.96f),r.y+.15f*z,z);
                    }
                    Cord(Shade(Poppy,.91f),.00125f,seam);
                    if(i%3==0)
                        Oval(seam[2]+Vector3.right*(i==0?.001f:-.001f),new Vector3(.001f,.0035f,.0035f),Navy,default,8);
                }
                var tab=band+new Vector3(0,-.010f,-.115f);
                Block(tab,new Vector3(.072f,.020f,.009f),Navy);
                Block(tab+new Vector3(.018f,0,-.006f),new Vector3(.019f,.013f,.004f),White);
                Block(band+new Vector3(0,.051f,.111f),new Vector3(.061f,.039f,.009f),Navy);
                Mark(band+new Vector3(0,.051f,.117f),.60f);
            }
        }
    }
}
