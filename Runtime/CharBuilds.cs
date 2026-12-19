using System;
using UnityEngine;

namespace PapaNov.Humagen
{
    public enum Measure { Shoulders,Chest,Waist,Hips,LegFraction,ArmLength,LegGirth,ArmGirth,NeckLength,NeckWidth,Head,Hand,Foot }

    // A small enum-keyed map. JsonUtility serializes arrays, but not Dictionary.
    // Copy on write means editing a preset never mutates another Build.
    [Serializable]
    public struct Adjustments
    {
        [SerializeField] float[] values;
        public float this[Measure key]
        {
            get => values!=null && (int)key<values.Length?values[(int)key]:0;
            set
            {
                if(!(value>=-.2f && value<=.2f))throw new ArgumentOutOfRangeException(nameof(value));
                var copy=new float[(int)Measure.Foot+1];
                if(values!=null)Array.Copy(values,copy,Math.Min(values.Length,copy.Length));
                copy[(int)key]=value;
                values=copy;
            }
        }
    }

    [Serializable]
    public struct Build
    {
        public float Sex,Height,Mass,Muscle,Frame;
        public Adjustments Delta;
        public FaceSpec Face;
        public float BMI => Mass/(Height*Height);
        // Geometry follows body blend and mass. All other face fields and the
        // explicit seed survive a refit, including the extended face axes.
        internal FaceSpec FittedFace()
        {
            var face=Face;
            face.sex=Sex;
            face.bmi=Mathf.Clamp(BMI,17,36);
            return face.Validate();
        }
        public string Serialize() => JsonUtility.ToJson(this);
        public static Build Parse(string json)
        {
            var b=JsonUtility.FromJson<Build>(FaceSpec.UpgradeJson(json));
            Resolve(b);
            return b;
        }

        // The only conversion of sliders to physical dimensions. This model
        // describes the artwork.
        public static Dims Resolve(Build b)
        {
            void Range(float x,float lo,float hi,string field)
            {
                if(!(x>=lo && x<=hi))throw new ArgumentOutOfRangeException(field,x,"Outside the character pattern");
            }
            Range(b.Height,1.5f,1.95f,nameof(Height));Range(b.BMI,16.99999f,36.00001f,nameof(Mass));
            Range(b.Sex,0,1,nameof(Sex));Range(b.Muscle,0,1,nameof(Muscle));Range(b.Frame,0,1,nameof(Frame));
            for(var i=Measure.Shoulders;i<=Measure.Foot;i++)Range(b.Delta[i],-.2f,.2f,i.ToString());
            var f=b.FittedFace();

            float s=b.Sex,h=b.Height/1.78f-1,m=b.Muscle-.5f,w=b.Frame-.5f;
            float bmi=(b.BMI-80/(1.78f*1.78f))*.1f;
            float fat=Mathf.Max(0,bmi-.28f*m);
            float Size(Measure k,float value)=>value*(1+b.Delta[k]);
            // Vertex to chin, metres: 13 % of an average man and
            // woman, relatively larger on short and smaller on tall people.
            // The generated head is 0.218 m in its own frame.
            float headHeight=Mathf.Lerp(.227f,.216f,s)*Mathf.Pow(b.Height/Mathf.Lerp(1.76f,1.63f,s),.55f)*(1+.04f*w);
            return new Dims {
                Height=b.Height,Mass=b.Mass,Face=f,Sex=b.Sex,Muscle=b.Muscle,Frame=b.Frame,
                // The shoulder joints sit on the skeleton: their spread follows
                // height almost in proportion, unlike the soft girths below.
                // A short heavy body keeps a short body's girdle.
                Shoulders=Size(Measure.Shoulders,(.41f+.05f*w+.033f*m+.009f*bmi-.038f*s)*(1+.85f*h)),
                Chest=Size(Measure.Chest,(1+.058f*w+.09f*m+.135f*bmi-.048f*s)*(1+.5f*h)),
                Waist=Size(Measure.Waist,(.84f+.038f*w-.046f*m+.207f*bmi-.072f*s)*(1+.5f*h)),
                Hips=Size(Measure.Hips,(.98f+.066f*w+.022f*m+.112f*bmi+.051f*s)*(1+.5f*h)),
                LegFraction=Size(Measure.LegFraction,.52f+.096f*h-.014f*w-.008f*s),
                ArmLength=Size(Measure.ArmLength,1+.031f*w-.019f*s),
                // Breadths and girths scale with the square root of height at
                // a given BMI (equal mass per height squared), so short heavy
                // and tall heavy bodies keep human proportions.
                ArmGirth=Size(Measure.ArmGirth,(1+.11f*bmi+.15f*m+.05f*w-.076f*s)*(1+.6f*h)),
                LegGirth=Size(Measure.LegGirth,(1+.127f*bmi+.138f*m+.06f*w+.036f*s)*(1+.5f*h)),
                NeckLength=Size(Measure.NeckLength,1+.26f*h-.04f*bmi+.035f*s),
                NeckWidth=Size(Measure.NeckWidth,(1+.098f*bmi+.11f*m+.052f*w-.11f*s)*(1+.3f*h)),
                HeadSize=Size(Measure.Head,headHeight/.218f),
                Hand=Size(Measure.Hand,1+.38f*h+.077f*w-.056f*s),
                Foot=Size(Measure.Foot,1+.55f*h+.06f*w-.045f*s),
                Bust=s*(.045f+.017f*bmi),Belly=fat*(.055f-.014f*s),
                SeatPad=.011f*s+fat*(.008f+.015f*s),ShoulderSlope=s*.013f
            };
        }

        public static Build Random(int seed,float sexBias=.5f)
        {
            var rng=new System.Random(seed);
            float Normal()
            {
                double a=1-rng.NextDouble(),b=rng.NextDouble();
                return (float)(Math.Sqrt(-2*Math.Log(a))*Math.Cos(2*Math.PI*b));
            }
            float Unit(float mean)=>Mathf.Clamp01(mean+.21f*Normal());
            var b=CharBuilds.Get(1);
            b.Sex=Unit(sexBias);b.Frame=Unit(.5f);b.Muscle=Unit(.47f);
            b.Height=Mathf.Clamp(1.78f-.126f*b.Sex+.077f*Normal(),1.5f,1.95f);
            b.Mass=Mathf.Clamp(24+4*Normal()+3*(b.Frame+b.Muscle-1),17,36)*b.Height*b.Height;
            for(var i=Measure.Shoulders;i<=Measure.Foot;i++)b.Delta[i]=Mathf.Clamp(.033f*Normal(),-.2f,.2f);
            var f=CharBuilds.Get(1+rng.Next(4)).Face;
            float Feature()=>Mathf.Clamp(.46f*Normal(),-1,1);
            f.jaw=Feature();f.chin=Feature();f.cheekbones=Feature();f.nose=Feature();f.noseWidth=Feature();
            f.eyeSpacing=Feature();f.eyeSize=Feature();f.brows=Feature();f.lips=Feature();f.ears=Feature();
            f.forehead=Feature();f.eyeTilt=Feature();f.hair=(HairStyle)rng.Next(4);
            f.beard=rng.NextDouble()<b.Sex?BeardStyle.Shaved:(BeardStyle)rng.Next(4);
            f.seed=seed;
            b.Face=f;
            b.Face=b.FittedFace();
            return b;
        }
    }

    public struct Dims
    {
        public float Sex,Muscle,Frame;
        public float Height,Mass,Shoulders,Chest,Waist,Hips,LegFraction,ArmLength,ArmGirth,LegGirth;
        public float NeckLength,NeckWidth,HeadSize,Hand,Foot,Bust,Belly,SeatPad,ShoulderSlope;
        public FaceSpec Face;
    }

    public static class CharBuilds
    {
        public static Build Get(int number)
        {
            var b=new Build{Height=1.78f,Mass=80,Muscle=.5f,Frame=.5f,Face=FaceSpec.Preset(number)};
            void Tailor(float shoulders,float chest,float waist,float hips,float legs,float arm,float thigh,
                        float biceps,float neck,float neckWidth,float head)
            {
                var d=Build.Resolve(b);
                // Girths of short or tall presets may meet the slider limit.
                float Girth(float target,float now)=>Mathf.Clamp(target/now-1,-.2f,.2f);
                b.Delta[Measure.Shoulders]=shoulders/d.Shoulders-1;
                b.Delta[Measure.Chest]=chest/d.Chest-1;
                b.Delta[Measure.Waist]=waist/d.Waist-1;
                b.Delta[Measure.Hips]=hips/d.Hips-1;
                b.Delta[Measure.LegFraction]=legs/d.LegFraction-1;
                b.Delta[Measure.ArmLength]=arm/d.ArmLength-1;
                b.Delta[Measure.LegGirth]=Girth(thigh,d.LegGirth);
                b.Delta[Measure.ArmGirth]=Girth(biceps,d.ArmGirth);
                b.Delta[Measure.NeckLength]=neck/d.NeckLength-1;
                b.Delta[Measure.NeckWidth]=Girth(neckWidth,d.NeckWidth);
                // Relative to the anatomical head size of the build.
                b.Delta[Measure.Head]=head-1;
            }
            switch(number)
            {
                case 1:break;
                case 2:
                    b.Height=1.94f;b.Mass=70;b.Frame=.36f;b.Muscle=.44f;
                    Tailor(.42f,.92f,.76f,.90f,.54f,1.05f,.86f,.85f,1.10f,.92f,.99f);
                    break;
                case 3:
                    b.Sex=1;b.Height=1.56f;b.Mass=82;b.Frame=.71f;b.Muscle=.42f;
                    Tailor(.38f,1.08f,1,1.16f,.47f,1,1.2f,1.2f,.8f,.96f,1.02f);
                    break;
                case 4:
                    b.Sex=1;b.Height=1.64f;b.Mass=58;b.Frame=.35f;
                    Tailor(.36f,.88f,.68f,.97f,.51f,1,.82f,.93f,1.2f,.85f,.96f);
                    break;
                default:throw new ArgumentOutOfRangeException(nameof(number));
            }
            b.Face=b.FittedFace();
            return b;
        }
    }
}
