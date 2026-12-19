using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace PapaNov.Humagen
{
    public enum HairStyle { Crop, Quiff, Curls, Ponytail }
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

        public FaceSpec Validate()
        {
            if(version!=Version)throw new NotSupportedException("Face version "+version);
            void Range(float x,float lo,float hi,string name){
                if(!(x>=lo && x<=hi))throw new ArgumentOutOfRangeException(name,x,"Face domain");
            }
            Range(sex,0,1,nameof(sex));Range(bmi,17,36,nameof(bmi));
            Range(european,0,1,nameof(european));Range(african,0,1,nameof(african));Range(eastAsian,0,1,nameof(eastAsian));
            if(Math.Abs(european+african+eastAsian-1)>1e-6f)throw new ArgumentException("Base weights must sum to one");
            Range(age,0,1,nameof(age));Range(square,0,1,nameof(square));
            Range(rectangular,0,1,nameof(rectangular));Range(diamond,0,1,nameof(diamond));
            if((uint)hair>3 || (uint)beard>3)throw new ArgumentOutOfRangeException("Hair or beard ID");
            if((uint)skinRGB>0xffffff || (uint)hairRGB>0xffffff || (uint)irisRGB>0xffffff)
                throw new ArgumentOutOfRangeException("RGB");
            for(int i=0;i<28;i++)Range(Axis(i),-1,1,Axes[i]);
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
        // including sub-millimetre edits. Missing, unknown and duplicate keys fail.
        public string Serialize()
        {
            object boxed=Validate();
            var s=new StringBuilder(1024).Append('{');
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
                skinRGB=Mix(0xf3be97,0x673727,tone),hairRGB=Mix(0x1d1517,0xa2653a,U()*(1-.62f*tone)),
                irisRGB=Mix(0x527783,0x4c281a,Mathf.Clamp01(U()+tone*.45f))
            };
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
                    diamond=0,age=0.46f,hair=HairStyle.Crop,beard=BeardStyle.Stubble,skinRGB=0xd08860,
                    hairRGB=0x35211d,irisRGB=0x25413c,
                },
                2=>new FaceSpec {
                    version=1,seed=2,sex=0,bmi=18.599213518971197f,european=1,african=0,eastAsian=0,
                    jaw=-0.14f,chin=0.19f,cheekbones=0.35f,nose=0.62f,noseWidth=-0.29f,eyeSpacing=-0.38f,
                    eyeSize=-0.18f,brows=0.26f,lips=-0.34f,ears=0.51f,forehead=0.23f,eyeTilt=-0.28f,
                    jawAngle=0.11f,jawDrop=0.07f,projection=0.28f,underbite=-0.035f,cleft=0,cheekHollow=-0.19f,
                    cheekVolume=-0.17f,cheekHeight=0.09f,temple=-0.09f,fullness=-0.15f,mouthDepth=-0.13f,
                    mouthWidth=-0.17f,corners=0.09f,browDepth=0.16f,eyeBag=0.55f,lidFold=-0.19f,square=0.085f,
                    rectangular=0.22f,diamond=0,age=0.69f,hair=HairStyle.Quiff,beard=BeardStyle.Full,
                    skinRGB=0xe3a47c,hairRGB=0x8c4829,irisRGB=0x315f7b,
                },
                3=>new FaceSpec {
                    version=1,seed=3,sex=1,bmi=33.694937541091385f,european=1,african=0,eastAsian=0,
                    jaw=0.14f,chin=-0.055f,cheekbones=0.25f,nose=-0.11f,noseWidth=0.6f,eyeSpacing=0.54f,
                    eyeSize=0.045f,brows=-0.25f,lips=0.26f,ears=-0.3f,forehead=0.51f,eyeTilt=0.23f,
                    jawAngle=0.09f,jawDrop=0.085f,projection=0.41f,underbite=-0.04f,cleft=0.055f,
                    cheekHollow=-0.08f,cheekVolume=0.04f,cheekHeight=0.03f,temple=0,fullness=0.015f,
                    mouthDepth=-0.35f,mouthWidth=0.25f,corners=0.2f,browDepth=0.12f,eyeBag=0.21f,
                    lidFold=-0.3f,square=0.17f,rectangular=0,diamond=0,age=0.31f,hair=HairStyle.Curls,
                    beard=BeardStyle.Shaved,skinRGB=0x985a40,hairRGB=0x261919,irisRGB=0x563321,
                },
                4=>new FaceSpec {
                    version=1,seed=4,sex=1,bmi=21.564544913741823f,european=1,african=0,eastAsian=0,
                    jaw=-0.16f,chin=0.06f,cheekbones=0.28f,nose=-0.31f,noseWidth=-0.43f,eyeSpacing=0.29f,
                    eyeSize=0.27f,brows=0.5f,lips=0.09f,ears=-0.5f,forehead=-0.19f,eyeTilt=0.59f,
                    jawAngle=0.06f,jawDrop=0.055f,projection=0.35f,underbite=-0.03f,cleft=0,cheekHollow=-0.13f,
                    cheekVolume=-0.11f,cheekHeight=0.08f,temple=0.05f,fullness=-0.067f,mouthDepth=-0.36f,
                    mouthWidth=-0.1f,corners=0.07f,browDepth=0.074f,eyeBag=0.08f,lidFold=0.08f,square=0,
                    rectangular=0.05f,diamond=0.14f,age=0.12f,hair=HairStyle.Ponytail,beard=BeardStyle.Shaved,
                    skinRGB=0xc37b50,hairRGB=0x271c22,irisRGB=0x657037,
                },
                _=>throw new ArgumentOutOfRangeException(nameof(id))
            };
            return spec.Validate();
        }
    }
}
