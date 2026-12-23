using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("PapaNov.Humagen.Editor")]

namespace PapaNov.Humagen
{
    public enum HairStyle : int
    {
        Crop=0, Quiff=1, Curls=2, Ponytail=3,
        BuzzCut=4, Receding=5, SidePart=6, Pixie=7,
        Bob=8, LongWaves=9, CurlyShag=10, TightCoils=11,
        TopBun=12, TwinBraids=13
    }
    public enum BeardStyle { Shaved, Stubble, Moustache, Full }

    // Value type. A slider can edit a copy without changing the saved character.
    [Serializable]
    public struct FaceSpec
    {
        public const int Version=1;
        public int version,seed;
        public float sex,bmi;
        // Shares of the three MakeHuman base face shapes; they sum to one.
        // Version 1.0.0 called the first and third caucasian and asian.
        [UnityEngine.Serialization.FormerlySerializedAs("caucasian")] public float european;
        public float african;
        [UnityEngine.Serialization.FormerlySerializedAs("asian")] public float eastAsian;
        public float jaw,chin,cheekbones,nose,noseWidth,eyeSpacing,eyeSize,brows,lips,ears,forehead,eyeTilt;
        public float jawAngle,jawDrop,projection,underbite,cleft,cheekHollow,cheekVolume,cheekHeight;
        public float temple,fullness,mouthDepth,mouthWidth,corners,browDepth,eyeBag,lidFold;
        public float square,rectangular,diamond,age;
        public HairStyle hair;
        public BeardStyle beard;
        public int skinRGB,hairRGB,irisRGB;


        // Optional JSON extension. Keep this tail in sync with native FaceSpec.
        /// <summary>Narrower to broader midface, preserving eye spacing. −1 to +1, neutral 0.</summary>
        public float faceBreadth;
        /// <summary>Shorter to longer distance from the orbits to the upper jaw. −1 to +1, neutral 0.</summary>
        public float midfaceHeight;
        /// <summary>Broad lower face to broad temples and a narrow lower face. −1 to +1, neutral 0.</summary>
        public float faceTaper;
        /// <summary>Receding to upright forehead above the brow. −1 to +1, neutral 0.</summary>
        public float foreheadSlope;
        /// <summary>Narrower to wider forehead and temples above the outer brows. −1 to +1, neutral 0.</summary>
        public float foreheadWidth;
        /// <summary>Outer brow lower to higher relative to the inner end. −1 to +1, neutral 0.</summary>
        public float browAngle;
        /// <summary>Flatter to more arched brows with fixed ends. −1 to +1, neutral 0.</summary>
        public float browArch;
        /// <summary>Recessed to forward eye sockets and lids. −1 to +1, neutral 0.</summary>
        public float eyeDepth;
        /// <summary>Lower to higher eye sockets. −1 to +1, neutral 0.</summary>
        public float eyeLevel;
        /// <summary>Narrower to wider opening between eye corners. −1 to +1, neutral 0.</summary>
        public float eyeWidth;
        /// <summary>Less to more exposed eye between the lids. −1 to +1, neutral 0.</summary>
        public float lidOpening;
        /// <summary>Light to hooded upper lid fold. −1 to +1, neutral 0.</summary>
        public float lidHood;
        /// <summary>Shorter to longer nose below a fixed root. −1 to +1, neutral 0.</summary>
        public float noseLength;
        /// <summary>Less to more forward projection of the nose. −1 to +1, neutral 0.</summary>
        public float noseProjection;
        /// <summary>Narrower to wider nasal bridge. −1 to +1, neutral 0.</summary>
        public float bridgeWidth;
        /// <summary>Recessed to raised nasal root in profile. −1 to +1, neutral 0.</summary>
        public float bridgeHeight;
        /// <summary>Scooped to convex ridge above the tip. −1 to +1, neutral 0.</summary>
        public float noseHump;
        /// <summary>Downturned to upturned tip. −1 to +1, neutral 0.</summary>
        public float tipAngle;
        /// <summary>Pointed to broad tip. −1 to +1, neutral 0.</summary>
        public float tipWidth;
        /// <summary>Tucked to flared nostril wings. Strong flare also lowers the outer rim. −1 to +1, neutral 0.</summary>
        public float nostrilFlare;
        /// <summary>Flatter to more prominent cheekbones in profile. −1 to +1, neutral 0.</summary>
        public float cheekProjection;
        /// <summary>Compact to broad cheek pads. −1 to +1, neutral 0.</summary>
        public float cheekPadWidth;
        /// <summary>Thinner to taller upper lip. −1 to +1, neutral 0.</summary>
        public float upperLipHeight;
        /// <summary>Thinner to taller lower lip. −1 to +1, neutral 0.</summary>
        public float lowerLipHeight;
        /// <summary>Flatter to more defined peaks on the upper lip. −1 to +1, neutral 0.</summary>
        public float cupidsBow;
        /// <summary>Lower to higher mouth. −1 to +1, neutral 0.</summary>
        public float mouthLevel;
        /// <summary>Shallow to deeper groove above the upper lip. −1 to +1, neutral 0.</summary>
        public float philtrumDepth;
        /// <summary>Broad to tapered lower chin. −1 to +1, neutral 0.</summary>
        public float chinTaper;
        /// <summary>Flat to rounded pad below the lower lip. −1 to +1, neutral 0.</summary>
        public float chinPad;
        /// <summary>Narrower to wider rear jaw. −1 to +1, neutral 0.</summary>
        public float jawWidth;
        /// <summary>Jaw angle closer to the ear to farther forward towards the chin. −1 to +1, neutral 0.</summary>
        public float jawCornerDepth;
        /// <summary>Concave to convex lower jawline between chin and angle. −1 to +1, neutral 0.</summary>
        public float jawLineCurve;
        /// <summary>Shorter to taller ears. −1 to +1, neutral 0.</summary>
        public float earHeight;
        /// <summary>Ears closer to the head to more prominent ears. −1 to +1, neutral 0.</summary>
        public float earSpread;
        /// <summary>Shorter to longer earlobes. −1 to +1, neutral 0.</summary>
        public float earLobe;
        /// <summary>Taut to fuller contour under the chin. −1 to +1, neutral 0.</summary>
        public float submentalFullness;
        /// <summary>Nasal tip towards local −X to local +X. −1 to +1, neutral 0.</summary>
        public float noseOffset;
        /// <summary>Higher mouth corner on the −X side to higher on the +X side. −1 to +1, neutral 0.</summary>
        public float cornerSkew;
        /// <summary>Taut to fuller, lower jowls. −1 to +1, neutral 0.</summary>
        public float jowlFullness;
        /// <summary>Smoother to deeper folds from nose to mouth. −1 to +1, neutral 0.</summary>
        public float nasolabialDepth;

        /// <summary>Styling profile (0 or 1). Both use the same protected HM08 shape.</summary>
        public int shapeProfile;

        // Manual controls. Append to the ABI even when their panels occur earlier.
        /// <summary>Fine to bold brow hairs and shading. −1 to +1, neutral 0.</summary>
        public float browWeight;
        /// <summary>Light to strong lash line and lashes. −1 to +1, neutral 0.</summary>
        public float lashWeight;
        /// <summary>Vermilion colour. −1 muted, +1 redder.</summary>
        public float lipTint;
        /// <summary>Relaxed to pressed lips. −1 to +1, neutral 0.</summary>
        public float lipPress;
        /// <summary>High to low nasal base and mouth, keeping the chin in place. −1 to +1, neutral 0.</summary>
        public float lowerMidfaceHeight;
        /// <summary>Exposed to hooded inner eye corner. −1 to +1, neutral 0.</summary>
        public float innerEyeFold;
        /// <summary>Slender to square lower face from the cheeks to the chin. −1 to +1, neutral 0.</summary>
        public float jawSquareness;
        /// <summary>Higher to lower central tissue between the nostrils. −1 to +1, neutral 0.</summary>
        public float columella;

        /// <summary>Lower to higher front hairline. −1 to +1, neutral 0.</summary>
        public float hairline;
        /// <summary>Filled to receding temples. −1 to +1, neutral 0.</summary>
        public float templeRecession;
        /// <summary>Flatten to lift the hair over the crown. −1 to +1, neutral 0.</summary>
        public float hairVolume;

        /// <summary>Thinner to fuller eyebrow band width. −1 to +1, neutral 0.</summary>
        public float browThickness;
        /// <summary>Central rounded arch to lateral angular brow peak. −1 to +1, neutral 0.</summary>
        public float browPeak;
        /// <summary>Left-right asymmetry of upper lid opening, hood and brow. −1 to +1, neutral 0.</summary>
        public float lidSkew;

        // Both IMGUI panels and the generator use the same order, bounds and accessors.
        internal delegate ref float ReadAxis(ref FaceSpec face);
        internal readonly struct Control
        {
            internal readonly string key, label;
            internal readonly float spread;
            internal readonly ReadAxis read;
            internal Control(string key, string label, float spread, ReadAxis read)
            {
                this.key=key; this.label=label; this.spread=spread; this.read=read;
            }
        }

        internal readonly struct Group
        {
            internal readonly string title;
            internal readonly Control[] controls;
            internal Group(string title, params Control[] controls)
            {
                this.title=title; this.controls=controls;
            }
        }

        internal static readonly Group[] Groups={
            new("Head shape",
                new Control(nameof(faceBreadth), "Face breadth", .85f, (ref FaceSpec f) => ref f.faceBreadth),
                new Control(nameof(midfaceHeight), "Midface height", .80f, (ref FaceSpec f) => ref f.midfaceHeight),
                new Control(nameof(lowerMidfaceHeight), "Lower midface height", 0, (ref FaceSpec f) => ref f.lowerMidfaceHeight),
                new Control(nameof(faceTaper), "Face taper", .80f, (ref FaceSpec f) => ref f.faceTaper)),
            new("Forehead",
                new Control(nameof(foreheadSlope), "Forehead slope", .72f, (ref FaceSpec f) => ref f.foreheadSlope),
                new Control(nameof(foreheadWidth), "Forehead width", .72f, (ref FaceSpec f) => ref f.foreheadWidth)),
            new("Brows",
                new Control(nameof(browAngle), "Brow angle", .68f, (ref FaceSpec f) => ref f.browAngle),
                new Control(nameof(browArch), "Brow arch", .62f, (ref FaceSpec f) => ref f.browArch),
                new Control(nameof(browWeight), "Brow weight", 0, (ref FaceSpec f) => ref f.browWeight),
                new Control(nameof(browThickness), "Brow thickness", 0, (ref FaceSpec f) => ref f.browThickness),
                new Control(nameof(browPeak), "Brow peak", 0, (ref FaceSpec f) => ref f.browPeak)),
            new("Eyes and lids",
                new Control(nameof(eyeDepth), "Eye depth", .75f, (ref FaceSpec f) => ref f.eyeDepth),
                new Control(nameof(eyeLevel), "Eye level", .67f, (ref FaceSpec f) => ref f.eyeLevel),
                new Control(nameof(eyeWidth), "Eye width", .66f, (ref FaceSpec f) => ref f.eyeWidth),
                new Control(nameof(lidOpening), "Lid opening", .60f, (ref FaceSpec f) => ref f.lidOpening),
                new Control(nameof(lidHood), "Lid hood", .55f, (ref FaceSpec f) => ref f.lidHood),
                new Control(nameof(innerEyeFold), "Inner eye fold", 0, (ref FaceSpec f) => ref f.innerEyeFold),
                new Control(nameof(lashWeight), "Lash weight", 0, (ref FaceSpec f) => ref f.lashWeight)),
            new("Nose",
                new Control(nameof(noseLength), "Nose length", .75f, (ref FaceSpec f) => ref f.noseLength),
                new Control(nameof(noseProjection), "Nose projection", .80f, (ref FaceSpec f) => ref f.noseProjection),
                new Control(nameof(bridgeWidth), "Bridge width", .70f, (ref FaceSpec f) => ref f.bridgeWidth),
                new Control(nameof(bridgeHeight), "Bridge height", .70f, (ref FaceSpec f) => ref f.bridgeHeight),
                new Control(nameof(noseHump), "Nose hump", .65f, (ref FaceSpec f) => ref f.noseHump),
                new Control(nameof(tipAngle), "Tip angle", .68f, (ref FaceSpec f) => ref f.tipAngle),
                new Control(nameof(tipWidth), "Tip width", .68f, (ref FaceSpec f) => ref f.tipWidth),
                new Control(nameof(nostrilFlare), "Nostril flare", .65f, (ref FaceSpec f) => ref f.nostrilFlare),
                new Control(nameof(columella), "Columella drop", 0, (ref FaceSpec f) => ref f.columella)),
            new("Cheeks",
                new Control(nameof(cheekProjection), "Cheek projection", .80f, (ref FaceSpec f) => ref f.cheekProjection),
                new Control(nameof(cheekPadWidth), "Cheek pad width", .70f, (ref FaceSpec f) => ref f.cheekPadWidth)),
            new("Mouth and lips",
                new Control(nameof(upperLipHeight), "Upper lip height", .63f, (ref FaceSpec f) => ref f.upperLipHeight),
                new Control(nameof(lowerLipHeight), "Lower lip height", .63f, (ref FaceSpec f) => ref f.lowerLipHeight),
                new Control(nameof(cupidsBow), "Cupid's bow", .60f, (ref FaceSpec f) => ref f.cupidsBow),
                new Control(nameof(mouthLevel), "Mouth level", .72f, (ref FaceSpec f) => ref f.mouthLevel),
                new Control(nameof(philtrumDepth), "Philtrum depth", .55f, (ref FaceSpec f) => ref f.philtrumDepth),
                new Control(nameof(lipTint), "Lip tint", 0, (ref FaceSpec f) => ref f.lipTint),
                new Control(nameof(lipPress), "Lip press", 0, (ref FaceSpec f) => ref f.lipPress)),
            new("Chin",
                new Control(nameof(chinTaper), "Chin taper", .68f, (ref FaceSpec f) => ref f.chinTaper),
                new Control(nameof(chinPad), "Chin pad", .68f, (ref FaceSpec f) => ref f.chinPad)),
            new("Jaw",
                new Control(nameof(jawSquareness), "Jaw squareness", 0, (ref FaceSpec f) => ref f.jawSquareness),
                new Control(nameof(jawWidth), "Rear jaw width", .85f, (ref FaceSpec f) => ref f.jawWidth),
                new Control(nameof(jawCornerDepth), "Jaw corner depth", .75f, (ref FaceSpec f) => ref f.jawCornerDepth),
                new Control(nameof(jawLineCurve), "Jawline curve", .68f, (ref FaceSpec f) => ref f.jawLineCurve)),
            new("Ears",
                new Control(nameof(earHeight), "Ear height", .70f, (ref FaceSpec f) => ref f.earHeight),
                new Control(nameof(earSpread), "Ear spread", .65f, (ref FaceSpec f) => ref f.earSpread),
                new Control(nameof(earLobe), "Earlobe length", .60f, (ref FaceSpec f) => ref f.earLobe)),
            new("Under the chin",
                new Control(nameof(submentalFullness), "Under-chin fullness", .62f, (ref FaceSpec f) => ref f.submentalFullness)),
            new("Asymmetry",
                new Control(nameof(noseOffset), "Nose offset", .52f, (ref FaceSpec f) => ref f.noseOffset),
                new Control(nameof(cornerSkew), "Corner skew", .47f, (ref FaceSpec f) => ref f.cornerSkew),
                new Control(nameof(lidSkew), "Lid asymmetry", 0, (ref FaceSpec f) => ref f.lidSkew)),
            new("Soft tissue",
                new Control(nameof(jowlFullness), "Jowl fullness", .65f, (ref FaceSpec f) => ref f.jowlFullness),
                new Control(nameof(nasolabialDepth), "Nasolabial depth", .56f, (ref FaceSpec f) => ref f.nasolabialDepth)),
            new("Hair",
                new Control(nameof(hairline), "Hairline height", 0, (ref FaceSpec f) => ref f.hairline),
                new Control(nameof(templeRecession), "Temple recession", 0, (ref FaceSpec f) => ref f.templeRecession),
                new Control(nameof(hairVolume), "Crown volume", 0, (ref FaceSpec f) => ref f.hairVolume)),
        };

        public FaceSpec Validate()
        {
            if(version!=Version)throw new NotSupportedException("Face version "+version);
            void Range(float x,float lo,float hi,string name){
                if(!(x>=lo && x<=hi))throw new ArgumentOutOfRangeException(name,x,"Face domain");
            }
            Range(shapeProfile,0,1,nameof(shapeProfile));
            Range(sex,0,1,nameof(sex));Range(bmi,17,36,nameof(bmi));
            Range(european,0,1,nameof(european));Range(african,0,1,nameof(african));Range(eastAsian,0,1,nameof(eastAsian));
            if(Math.Abs(european+african+eastAsian-1)>1e-6f)throw new ArgumentException("Base weights must sum to one");
            Range(age,0,1,nameof(age));Range(square,0,1,nameof(square));
            Range(rectangular,0,1,nameof(rectangular));Range(diamond,0,1,nameof(diamond));
            if((uint)hair>13 || (uint)beard>3)throw new ArgumentOutOfRangeException("Hair or beard ID");
            if((uint)skinRGB>0xffffff || (uint)hairRGB>0xffffff || (uint)irisRGB>0xffffff)
                throw new ArgumentOutOfRangeException("RGB");
            for(int i=0;i<28;i++)Range(Axis(i),-1,1,Axes[i]);
            foreach(var group in Groups)
                foreach(var axis in group.controls)
                    Range(axis.read(ref this),-1,1,axis.key);
            return this;
        }

        // Packed HM08 order includes age before the three head silhouettes.
        internal static readonly string[] Axes={
            "jaw","chin","cheekbones","nose","noseWidth","eyeSpacing","eyeSize","brows","lips","ears","forehead","eyeTilt",
            "jawAngle","jawDrop","projection","underbite","cleft","cheekHollow","cheekVolume","cheekHeight",
            "temple","fullness","mouthDepth","mouthWidth","corners","browDepth","eyeBag","lidFold",
            "age","square","rectangular","diamond"};
        internal float Axis(int i)=>i switch {
            0=>jaw,1=>chin,2=>cheekbones,3=>nose,4=>noseWidth,5=>eyeSpacing,6=>eyeSize,7=>brows,
            8=>lips,9=>ears,10=>forehead,11=>eyeTilt,12=>jawAngle,13=>jawDrop,14=>projection,
            15=>underbite,16=>cleft,17=>cheekHollow,18=>cheekVolume,19=>cheekHeight,20=>temple,
            21=>fullness,22=>mouthDepth,23=>mouthWidth,24=>corners,25=>browDepth,26=>eyeBag,
            27=>lidFold,28=>age,29=>square,30=>rectangular,31=>diamond,
            _=>throw new ArgumentOutOfRangeException(nameof(i))
        };

        static readonly CultureInfo Culture=CultureInfo.InvariantCulture;
        static readonly FieldInfo[] Fields=typeof(FaceSpec).GetFields(BindingFlags.Instance|BindingFlags.Public);
        // The schema is flat and numeric. Round-trip decimal preserves binary32,
        // including sub-millimetre edits. All original keys are mandatory.
        public string Serialize()
        {
            object boxed=Validate();
            var s=new StringBuilder(2048).Append('{');
            foreach(var field in Fields){
                if(s.Length>1)s.Append(',');
                object v=field.GetValue(boxed);
                s.Append('"').Append(field.Name).Append("\":")
                    .Append(v is float f?f.ToString("R",Culture):Convert.ToInt32(v).ToString(Culture));
            }
            return s.Append('}').ToString();
        }

        // Face keys renamed in 1.0.1. Old presets and saved faces still load.
        internal static string LegacyKey(string key)=>key switch {
            "caucasian"=>nameof(european),
            "asian"=>nameof(eastAsian),
            _=>key
        };

        // Rewrites the renamed keys of every JSON object stored under a "Face"
        // key before JsonUtility reads it. Other keys, values and layout are kept.
        internal static string UpgradeJson(string json)
        {
            if(json==null || (json.IndexOf("\"caucasian\"",StringComparison.Ordinal)<0 &&
                              json.IndexOf("\"asian\"",StringComparison.Ordinal)<0))return json;
            var s=new StringBuilder(json.Length+16);
            // Depth of each open object that is a face, -1 when outside one.
            int depth=0,face=-1,i=0;
            string lastKey=null;
            while(i<json.Length){
                char c=json[i];
                if(c=='"'){
                    int end=i+1;
                    while(end<json.Length && json[end]!='"')end+=json[end]=='\\'?2:1;
                    if(end>=json.Length)return json;  // Malformed: let JsonUtility report it.
                    string text=json.Substring(i+1,end-i-1);
                    int next=end+1;
                    while(next<json.Length && char.IsWhiteSpace(json[next]))next++;
                    bool isKey=next<json.Length && json[next]==':';
                    if(isKey){
                        lastKey=text;
                        if(face==depth){
                            string renamed=LegacyKey(text);
                            if(renamed!=text){
                                if(HasKey(json,i,renamed))throw new FormatException("Face has both "+text+" and "+renamed);
                                text=renamed;
                            }
                        }
                    }
                    s.Append('"').Append(text).Append('"');
                    i=end+1;
                    continue;
                }
                if(c=='{'){
                    depth++;
                    if(face<0 && lastKey=="Face")face=depth;
                    lastKey=null;
                }
                else if(c=='}'){
                    if(face==depth)face=-1;
                    depth--;
                }
                else if(c==',' || c=='[')lastKey=null;
                s.Append(c);
                i++;
            }
            return s.ToString();
        }

        // True if the face object around position at also has the key name.
        static bool HasKey(string json,int at,string name)
        {
            int open=json.LastIndexOf('{',at),close=json.IndexOf('}',at);
            return open>=0 && close>open &&
                json.IndexOf("\""+name+"\"",open,close-open,StringComparison.Ordinal)>=0;
        }

        public static FaceSpec Load(string json)
        {
            string s=json.Trim();
            if(!s.StartsWith("{") || !s.EndsWith("}"))throw new FormatException("Expected face object");
            var seen=new HashSet<string>();
            object boxed=new FaceSpec();
            foreach(string item in s.Substring(1,s.Length-2).Split(',')){
                var pair=item.Split(':');
                string k=pair[0].Trim();
                if(pair.Length!=2 || k.Length<3 || k[0]!='"' || k[k.Length-1]!='"')throw new FormatException(k);
                string name=LegacyKey(k.Substring(1,k.Length-2));
                var field=typeof(FaceSpec).GetField(name,BindingFlags.Instance|BindingFlags.Public);
                if(field==null || !seen.Add(name))throw new FormatException(k);
                var type=field.FieldType;
                string val=pair[1].Trim();
                if(type==typeof(float))field.SetValue(boxed,float.Parse(val,NumberStyles.Float,Culture));
                else{
                    int x=int.Parse(val,NumberStyles.Integer,Culture);
                    field.SetValue(boxed,type.IsEnum?Enum.ToObject(type,x):(object)x);
                }
            }
            // Missing additions stay zero, even if the saved seed is non-zero.
            foreach(var group in Groups)
                foreach(var axis in group.controls)seen.Add(axis.key);
            seen.Add(nameof(shapeProfile));
            if(seen.Count!=Fields.Length)throw new FormatException("Incomplete face");
            return ((FaceSpec)boxed).Validate();
        }

        public static FaceSpec Generate(int version,int seed)
        {
            if(version!=Version)throw new NotSupportedException("Face version "+version);
            // Fixed integer mixer. No Unity random state, rejection or retries.
            uint cursor=unchecked((uint)seed);
            float U(){
                uint x=unchecked(cursor+=0x9e3779b9u);
                x=unchecked((x^(x>>16))*0x85ebca6bu);
                x=unchecked((x^(x>>13))*0xc2b2ae35u);
                return ((x^(x>>16))>>8)*(1f/16777216);
            }
            float Signed()=>2*U()-1;
            int Mix(int a,int b,float t){
                int Channel(int shift)=>Mathf.RoundToInt(Mathf.Lerp((a>>shift)&255,(b>>shift)&255,t))<<shift;
                return Channel(16)|Channel(8)|Channel(0);
            }
            float sex=U()<.5f?.18f*U():1-.18f*U();
            float h=U(),k=U(),a=Math.Min(h,k),b=Math.Max(h,k)-a;
            float tone=Mathf.Clamp01(.06f+.42f*a+.17f*b+.42f*U());
            var f=new FaceSpec {
                version=version,seed=seed,sex=sex,bmi=18+16*U(),age=.05f+.91f*U(),
                european=1-Math.Max(h,k),african=a,eastAsian=b,
                jaw=.49f*Signed(),chin=.12f+.26f*Signed(),cheekbones=.16f+.53f*Signed(),
                nose=.80f*Signed(),noseWidth=.83f*Signed(),eyeSpacing=.87f*Signed(),eyeSize=.51f*Signed(),
                brows=.54f*Signed(),lips=.51f*Signed(),ears=.49f*Signed(),forehead=.42f*Signed(),eyeTilt=.51f*Signed(),
                jawAngle=.11f+.2f*Signed(),jawDrop=.24f*Signed(),projection=.26f+.33f*Signed(),
                underbite=.13f*Signed(),cleft=.32f*Signed(),cheekHollow=.24f*Signed(),
                cheekVolume=.34f*Signed(),cheekHeight=.24f*Signed(),temple=.22f*Signed(),fullness=.36f*Signed(),
                mouthDepth=-.15f+.31f*Signed(),mouthWidth=.80f*Signed(),corners=.23f*Signed(),
                browDepth=.10f+.16f*Signed(),eyeBag=.42f*Signed(),lidFold=.38f*Signed(),
                square=U()*.37f,rectangular=U()*.23f,diamond=U()*.23f,
                hair=(HairStyle)(int)(4*U()),beard=sex>.5f?BeardStyle.Shaved:(BeardStyle)(int)(4*U()),
                skinRGB=Mix(0xe1b99c,0x865d46,tone),hairRGB=Mix(0x211918,0x865d40,U()*(1-.62f*tone)),
                irisRGB=Mix(0x4a5e6b,0x3a261c,Mathf.Clamp01(U()+tone*.45f))
            };
            // An independent stream leaves the version 1 base recipe and styling intact.
            cursor=unchecked((uint)seed ^ 0x748ab2d3u);
            foreach(var group in Groups)
                foreach(var axis in group.controls){
                    if(axis.spread==0)continue; // Manual edits never consume a random draw.
                    float sample=Signed();
                    // Bias subtle details towards neutral, retain full silhouette variation.
                    if(axis.spread<.65f)sample*=.48f+.52f*Mathf.Abs(sample);
                    axis.read(ref f)=sample*axis.spread;
                }
            // Taper changes both temples and jaw. Keep the independent draw
            // but avoid exaggerating a contrast already present in the outline.
            float contrast = Mathf.Max(0, f.faceTaper*f.faceBreadth)
                           + Mathf.Max(0, -f.faceTaper*f.jawWidth) * .85f;
            f.faceTaper *= Mathf.Lerp(1, .42f, Mathf.InverseLerp(.06f, .48f, contrast));
            return f.Validate();
        }

        public static FaceSpec Preset(int id)
        {
            // Fixed face values of the four example presets.
            FaceSpec spec=id switch {
                1=>new FaceSpec {
                    version=1,seed=1,sex=0,bmi=25.24933720489837f,european=1,african=0,eastAsian=0,jaw=0.27f,
                    chin=0.035f,cheekbones=0.36f,nose=0.16f,noseWidth=0.21f,eyeSpacing=0,eyeSize=-0.13f,
                    brows=-0.23f,lips=-0.25f,ears=0,forehead=0,eyeTilt=0,jawAngle=0.26f,jawDrop=0.18f,
                    projection=0.3f,underbite=0,cleft=0.32f,cheekHollow=-0.27f,cheekVolume=-0.23f,
                    cheekHeight=0.08f,temple=0.05f,fullness=-0.12f,mouthDepth=-0.11f,mouthWidth=0.32f,
                    corners=-0.13f,browDepth=0.27f,eyeBag=0.34f,lidFold=-0.33f,square=0.4f,rectangular=0.08f,
                    diamond=0,age=0.46f,hair=HairStyle.Crop,beard=BeardStyle.Stubble,skinRGB=0xd8b193,
                    hairRGB=0x382822,irisRGB=0x474f46,
                },
                2=>new FaceSpec {
                    version=1,seed=2,sex=0,bmi=18.599213518971197f,european=1,african=0,eastAsian=0,
                    jaw=-0.14f,chin=0.19f,cheekbones=0.35f,nose=0.62f,noseWidth=-0.29f,eyeSpacing=-0.38f,
                    eyeSize=-0.18f,brows=0.26f,lips=-0.34f,ears=0.51f,forehead=0.23f,eyeTilt=-0.28f,
                    jawAngle=0.11f,jawDrop=0.07f,projection=0.28f,underbite=-0.035f,cleft=0,cheekHollow=-0.19f,
                    cheekVolume=-0.17f,cheekHeight=0.09f,temple=-0.09f,fullness=-0.15f,mouthDepth=-0.13f,
                    mouthWidth=-0.17f,corners=0.09f,browDepth=0.16f,eyeBag=0.55f,lidFold=-0.19f,square=0.085f,
                    rectangular=0.22f,diamond=0,age=0.69f,hair=HairStyle.Quiff,beard=BeardStyle.Full,
                    skinRGB=0xdfb699,hairRGB=0x7a5036,irisRGB=0x455866,
                },
                3=>new FaceSpec {
                    version=1,seed=3,sex=1,bmi=33.694937541091385f,european=1,african=0,eastAsian=0,
                    jaw=0.14f,chin=-0.055f,cheekbones=0.25f,nose=-0.11f,noseWidth=0.6f,eyeSpacing=0.54f,
                    eyeSize=0.045f,brows=-0.25f,lips=0.26f,ears=-0.3f,forehead=0.51f,eyeTilt=0.23f,
                    jawAngle=0.09f,jawDrop=0.085f,projection=0.41f,underbite=-0.04f,cleft=0.055f,
                    cheekHollow=-0.08f,cheekVolume=0.04f,cheekHeight=0.03f,temple=0,fullness=0.015f,
                    mouthDepth=-0.35f,mouthWidth=0.25f,corners=0.2f,browDepth=0.12f,eyeBag=0.21f,
                    lidFold=-0.3f,square=0.17f,rectangular=0,diamond=0,age=0.31f,hair=HairStyle.Curls,
                    beard=BeardStyle.Shaved,skinRGB=0x8d634b,hairRGB=0x201818,irisRGB=0x35241b,
                },
                4=>new FaceSpec {
                    version=1,seed=4,sex=1,bmi=21.564544913741823f,european=1,african=0,eastAsian=0,
                    jaw=-0.16f,chin=0.06f,cheekbones=0.28f,nose=-0.31f,noseWidth=-0.43f,eyeSpacing=0.29f,
                    eyeSize=0.27f,brows=0.5f,lips=0.09f,ears=-0.5f,forehead=-0.19f,eyeTilt=0.59f,
                    jawAngle=0.06f,jawDrop=0.055f,projection=0.35f,underbite=-0.03f,cleft=0,cheekHollow=-0.13f,
                    cheekVolume=-0.11f,cheekHeight=0.08f,temple=0.05f,fullness=-0.067f,mouthDepth=-0.36f,
                    mouthWidth=-0.1f,corners=0.07f,browDepth=0.074f,eyeBag=0.08f,lidFold=0.08f,square=0,
                    rectangular=0.05f,diamond=0.14f,age=0.12f,hair=HairStyle.Ponytail,beard=BeardStyle.Shaved,
                    skinRGB=0xc59a7a,hairRGB=0x281e1d,irisRGB=0x443123,
                },
                _=>throw new ArgumentOutOfRangeException(nameof(id))
            };
            return spec.Validate();
        }
    }
}
