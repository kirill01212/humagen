using System;

namespace PapaNov.Humagen
{
    public readonly struct Coverage
    {
        public readonly Region region;
        public readonly float from,to;
        public Coverage(Region region,float from=0,float to=1)
        {
            if(!(0<=from && from<to && to<=1))throw new ArgumentException("Coverage must be a non-empty interval in [0,1]");
            this.region=region;this.from=from;this.to=to;
        }
        public bool Contains(Region part,float t)=>part==region && t>=from && t<=to;
    }
}
