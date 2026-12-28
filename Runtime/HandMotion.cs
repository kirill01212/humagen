using UnityEngine;

namespace PapaNov.Humagen
{
    // A curve starts at the exact uncoupled pose, before lateral release
    // of the little finger and the index-pad correction. It is independent
    // of the clock and may be evaluated in either direction.
    internal sealed class HandCurve
    {
        internal readonly FingerPose[] fingers = new FingerPose[5];
        internal readonly float[] tilt = new float[5];
        internal Vector3 web;
        internal float separation, release;
        internal HandPosePreset from, to;
        internal bool source;

        internal void Begin(HandContact.Side model, HandPosePreset start, HandPosePreset end)
        {
            var pose = model.poses[Figure.PresetIndex(start)];
            for(int f=0; f<5; f++){
                fingers[f] = pose.fingers[f];
                tilt[f] = pose.tilt[f];
            }
            web = pose.web;
            separation = release = 0;
            from = start;
            to = end;
            source = true;
        }

        internal void Sample(HandContact.Side model, float t, HandContact.Gesture result,
            out float spread, out HandPosePreset path, out float thumbRelease)
        {
            var target = model.poses[Figure.PresetIndex(to)];
            float u = Figure.Smooth(.26f,.74f,t);
            for(int f=0; f<5; f++){
                result.fingers[f] = FingerPose.Lerp(fingers[f],target.fingers[f],u);
                result.tilt[f] = Mathf.Lerp(tilt[f],target.tilt[f],u);
            }
            var little = result.fingers[4];
            spread = Mathf.Max((1-u)*separation, Clearance(model,t,little.proximal));
            little.spread -= spread;
            result.fingers[4] = little;

            // Keep the actual thumb coordinate even for a mixed starting
            // pose. Only two compatible closed poses may share an approach.
            float peak = model.ReleasePeak(from,to);
            if(peak<1){
                for(int f=2; f<5; f++){
                    var a=fingers[f]; var b=target.fingers[f];
                    if(Mathf.Abs(a.proximal-b.proximal)>.01f || Mathf.Abs(a.intermediate-b.intermediate)>.01f ||
                        Mathf.Abs(a.distal-b.distal)>.01f){peak=1;break;}
                }
            }
            peak = Mathf.Max(release,peak);
            bool first = t<=.5f;
            path = first ? from : to;
            thumbRelease = first ? Mathf.Lerp(release,peak,Figure.Smooth(0,.5f,t)) : peak*Figure.Smooth(1,.5f,t);
            model.ThumbRoute(path,thumbRelease,out result.thumb[0],out result.thumb[1],out result.thumb[2]);

            float startWeight=web.x+web.y+web.z, endWeight=target.web.x+target.web.y+target.web.z;
            float w=u;
            if(endWeight>startWeight)w=Figure.Smooth(.18f,.90f,u);
            else if(endWeight<startWeight)w=1-Figure.Smooth(.18f,.90f,1-u);
            result.web=Vector3.Lerp(web,target.web,w);
        }

        static float Clearance(HandContact.Side model, float phase, float proximal) =>
            model.littleSeparation*Figure.Smooth(0,.02f,phase)*Figure.Smooth(1,.98f,phase)*
            (1-Figure.Smooth(28,65,proximal));

        internal static void ReleaseLittle(HandContact.Side model, float u, float initial,
            ref FingerPose little, ref float spread)
        {
            float required=Mathf.Max((1-u)*initial,Clearance(model,u,little.proximal));
            if(required<=spread)return;
            little.spread-=required-spread;
            spread=required;
        }
    }

    // The horizontal coordinate is geometric progress. The vertical
    // coordinate is travel time in units of a direct gesture's duration.
    internal sealed class HandTiming
    {
        internal const int Steps = 32;
        readonly float[] cost = new float[Steps+1];
        internal readonly float[] length = new float[5];
        readonly float[] padding = new float[Steps+1];
        bool fromInterior;
        int firstBlend, lastBlend;
        internal float Total => cost[Steps];

        internal void Measure(HandContact.Side model, HandCurve curve, float start, float end,
            float initial, float[] speed, HandContact.Gesture pose, Vector3[] previous, bool corner=false)
        {
            fromInterior=corner;
            lastBlend=0;
            for(int f=0; f<5; f++)length[f]=0;
            float highest=0;
            for(int i=0; i<=Steps; i++){
                float u=i/(float)Steps;
                curve.Sample(model,Mathf.Lerp(start,end,u),pose,out float spread,out _,out _);
                if(start>0 || end<1)HandCurve.ReleaseLittle(model,u,initial,ref pose.fingers[4],ref spread);
                float limit=0;
                for(int f=0; f<5; f++){
                    Vector3 tip=model.MotionTip(pose,f);
                    if(i>0){
                        float travel=Vector3.Distance(previous[f],tip);
                        length[f]+=travel;
                        limit=Mathf.Max(limit,travel/speed[f]);
                    }
                    previous[f]=tip;
                }
                cost[i]=limit;
                highest=Mathf.Max(highest,limit);
            }
            // Keep enough time on the approach to a turn, even when all
            // fingers nearly stop. An immobile curve has zero cost.
            float floor=.6f*highest;
            // The lateral pad release occupies just 2% of a leg. Its
            // movement can be nearly invisible to the average speed over
            // the first/last bin, yet it must reverse at the junction.
            // Reserve time proportional to sqrt(excursion) to bound the
            // acceleration, leaving the geometric envelope untouched.
            int turn=start==0 && end==1 ? 1 : Steps;
            float curl=turn==1 || end==0 ? curve.fingers[4].proximal :
                model.poses[Figure.PresetIndex(curve.to)].fingers[4].proximal;
            float excursion=model.littleSeparation*(1-Figure.Smooth(28,65,curl));
            cost[turn]=Mathf.Max(cost[turn],.024f*Mathf.Sqrt(excursion));
            for(int i=1; i<=Steps; i++){
                float time=Mathf.Max(cost[i],floor);
                // A reverse curve ends at rest. On resuming the parent
                // part-way through its stroke, give distance a quadratic
                // start (time proportional to the square root of distance).
                if(corner)time*=Mathf.Max(1,1.2f*Mathf.Sqrt(6)*(Mathf.Sqrt(i)-Mathf.Sqrt(i-1)));
                // Keep the release bins and a one-bin buffer at each
                // end of the central half of the stroke (finger flexion).
                // The quadratic start of a resumed stroke is protected too.
                int edge=Mathf.Min(i, Steps+1-i);
                float spare=edge>1 && edge<Steps/4 && !(corner && i<=6)
                    ? Mathf.Max(0, floor-cost[i]) : 0;
                padding[i]=padding[i-1]+spare;
                cost[i]=cost[i-1]+time;
            }
        }

        // Keep the launch and settling portions of a gesture on their
        // original clock. A cut can already be partway through launch.
        internal static int ProtectedSteps(float phase) =>
            Mathf.Max(1, Mathf.CeilToInt((.15f-phase)*Steps));

        // Move time from slow intervals to the whole stroke in proportion
        // to elapsed time. Only padding is transferable. Neither the cost
        // of the actual travel nor the reserve at the turn is reduced.
        internal HandTiming Rebalance(float stretch, int start, int end, HandTiming result)
        {
            float available=padding[end]-padding[start];
            float first=cost[start], span=cost[end]-first;
            if(available<=0 || span<=0)return this;

            // Retain at least 30% of the padding for changes of direction.
            float gain=Mathf.Min(.7f*available, stretch*span);
            result.firstBlend=fromInterior ? Mathf.Max(7,start) : start;
            result.lastBlend=end;
            result.fromInterior=fromInterior;
            if(result!=this)System.Array.Copy(cost,result.cost,cost.Length);
            for(int i=start+1;i<end;i++){
                float u=(cost[i]-first)/span;
                result.cost[i]=cost[i]+gain*u-gain*(padding[i]-padding[start])/available;
            }
            return result;
        }

        internal float Progress(float distance)
        {
            int lo=0, hi=Steps;
            while(hi-lo>1){
                int mid=(lo+hi)/2;
                if(cost[mid]<distance)lo=mid;
                else hi=mid;
            }
            float u=Mathf.InverseLerp(cost[lo],cost[hi],distance);
            if(fromInterior && lo==0)u*=u;
            if(lastBlend!=0){
                // Blend the phase velocities linearly around a knot.
                // The integral is a quadratic correction to the original
                // line on either side, zero at both ends of the blend.
                int knot=u<.5f ? lo : hi;
                if(knot>=firstBlend && knot<=lastBlend){
                    float a=cost[knot]-cost[knot-1], b=cost[knot+1]-cost[knot];
                    float width=.5f*Mathf.Min(a,b);
                    float remaining=width-Mathf.Abs(distance-cost[knot]);
                    if(remaining>0)u+=(1/b-1/a)*remaining*remaining/(4*width);
                }
            }
            return (lo+u)/Steps;
        }
    }

    // Built with the contact model, shared by the two mirrored hands.
    // No first-command warmup, and no writes to these tables during play.
    internal sealed class HandSpeed
    {
        internal readonly float[] peak = new float[5];
        readonly HandTiming[,] direct = new HandTiming[4,4];

        internal HandSpeed(HandContact.Side model)
        {
            var curve=new HandCurve();
            var pose=new HandContact.Gesture();
            var previous=new Vector3[5];
            // Opposite directions trace the same direct curve. The window
            // is one fortieth of a transition.
            const int count=40;
            for(int a=0; a<4; a++)for(int b=a+1; b<4; b++){
                curve.Begin(model,(HandPosePreset)a,(HandPosePreset)b);
                for(int i=0; i<=count; i++){
                    float t=i/(float)count;
                    curve.Sample(model,t*t*(3-2*t),pose,out _,out _,out _);
                    for(int f=0; f<5; f++){
                        var p=model.MotionTip(pose,f);
                        if(i>0)peak[f]=Mathf.Max(peak[f],Vector3.Distance(p,previous[f])*count);
                        previous[f]=p;
                    }
                }
            }
            for(int f=0; f<5; f++)peak[f]=Mathf.Max(peak[f],1e-8f);
            for(int a=0; a<4; a++)for(int b=0; b<4; b++){
                if(a==b)continue;
                curve.Begin(model,(HandPosePreset)a,(HandPosePreset)b);
                var timing=new HandTiming();
                timing.Measure(model,curve,0,1,0,peak,pose,previous);
                direct[a,b]=timing;
            }
        }

        internal HandTiming Direct(HandPosePreset a, HandPosePreset b) =>
            direct[Figure.PresetIndex(a),Figure.PresetIndex(b)];
    }

    public sealed partial class Figure
    {
        sealed class HandMotion
        {
            // One current curve and at most four interrupted ancestors.
            // Only departures into a new mixed curve push an entry.
            const int MaxHistory=4;
            sealed class Stroke
            {
                internal readonly HandCurve curve=new HandCurve();
                internal readonly HandTiming forward=new HandTiming();
                internal readonly HandTiming reverse=new HandTiming();
                internal float phase, separation;
            }

            readonly Stroke[] stack=new Stroke[MaxHistory+1];
            readonly Vector3[] previous=new Vector3[5];
            internal readonly HandContact.Gesture sample=new HandContact.Gesture();
            int depth, destination;
            bool reverse;
            float offset,total,ramp;
            internal bool active;
            internal float duration;
            internal HandPosePreset via,target;
            internal HandCurve curve=>stack[depth].curve;
            internal float Phase=>stack[depth].phase;
            internal float Separation=>stack[depth].separation;
            internal bool Backward=>depth>destination || reverse;
            internal HandTiming Current=>Backward ? stack[depth].reverse : stack[depth].forward;
            internal HandTiming last;
            readonly HandTiming pacedTail=new HandTiming();

            internal HandMotion()
            {
                for(int i=0;i<stack.Length;i++)stack[i]=new Stroke();
            }

            internal void Reset()
            {
                active=false;
                depth=0;
            }

            internal void Begin(bool mixed,float phase,float separation)
            {
                // An overflow drops the ancestry, never the new starting
                // pose. A mixed root cannot be traversed past its origin.
                if(!mixed || depth==MaxHistory){
                    Reset();
                    return;
                }
                stack[depth].phase=phase;
                stack[depth].separation=separation;
                depth++;
            }

            void Measure(HandContact.Side model,int i,bool back)
            {
                var stroke=stack[i];
                var time=back?stroke.reverse:stroke.forward;
                time.Measure(model,stroke.curve,stroke.phase,back?0:1,stroke.separation,
                    model.speed.peak,sample,previous,i!=depth && stroke.phase>0 && stroke.phase<1);
            }

            static float Tail(HandTiming timing)=>timing==null?0:timing.Total;

            void TryReturn(HandContact.Side model)
            {
                // Consider exiting through either endpoint of the original
                // stroke, or the destination of any intervening mixed one.
                float prefix=0,best=float.PositiveInfinity;
                int exit=depth;
                bool back=false;
                HandTiming tail=null;
                var endpoint=via;
                for(int i=depth;i>=0;i--){
                    var c=stack[i].curve;
                    if(i<depth){
                        Measure(model,i,false);
                        var next=model.speed.Direct(c.to,target);
                        float cost=prefix+stack[i].forward.Total+Tail(next);
                        if(cost<best){
                            best=cost;exit=i;back=false;tail=next;endpoint=c.to;
                        }
                    }
                    if(i==0 && !c.source)break;
                    Measure(model,i,true);
                    prefix+=stack[i].reverse.Total;
                    if(c.source){
                        var next=model.speed.Direct(c.from,target);
                        float cost=prefix+Tail(next);
                        if(cost<=best){
                            best=cost;exit=i;back=true;tail=next;endpoint=c.from;
                        }
                        break;
                    }
                }
                if(exit==depth)return;
                // A short thumb detour must never buy a longer finger path.
                for(int f=0;f<5;f++){
                    float original=stack[depth].forward.length[f]+last.length[f];
                    float proposed=0;
                    for(int i=depth;i>exit;i--)proposed+=stack[i].reverse.length[f];
                    proposed+=(back?stack[exit].reverse:stack[exit].forward).length[f];
                    if(tail!=null)proposed+=tail.length[f];
                    // Arc lengths use a polygonal approximation of the
                    // canonical tips. Require a margin of one average
                    // interval for every moving finger. Static tips can tie.
                    if(proposed>original-original/HandTiming.Steps)return;
                }
                destination=exit;
                reverse=back;
                via=endpoint;
                last=tail;
                total=best;
            }

            internal void Plan(HandContact.Side model,float start,float end,float initial,
                HandPosePreset through,HandPosePreset goal,float seconds)
            {
                target=goal;
                duration=seconds;
                offset=0;
                destination=depth;
                reverse=end==0;
                via=through;
                last=model.speed.Direct(via,goal);
                if(last==null)return;
                stack[depth].phase=start;
                stack[depth].separation=initial;
                Measure(model,depth,reverse);
                total=Current.Total+last.Total;
                if(depth>0 && !curve.source)TryReturn(model);
                const float minRamp=.06f;
                ramp=Mathf.Clamp(1-total,minRamp,.5f);
                // The lateral release reserve can be needed on both
                // sides of the turn. If the cruise speed would exceed
                // the direct envelope, reclaim padding on these legs
                // only after choosing and length-checking the route.
                if(last!=null && total>1.1f*(1-minRamp)){
                    var exit=stack[destination];
                    var incoming=reverse ? exit.reverse : exit.forward;
                    // The incoming leg is ours. Never write to the
                    // shared direct table used for the outgoing leg.
                    int startBin=HandTiming.ProtectedSteps(exit.phase);
                    int endBin=HandTiming.Steps-HandTiming.ProtectedSteps(0);
                    incoming.Rebalance(total-1,startBin,HandTiming.Steps-1,incoming);
                    last=last.Rebalance(total-1,1,endBin,pacedTail);
                }
                active=true;
            }

            internal float Distance(float t)
            {
                float v=1/(1-ramp);
                float u=t<ramp ? v*t*t/(2*ramp) :
                    t>1-ramp ? 1-v*(1-t)*(1-t)/(2*ramp) : v*(t-ramp/2);
                return u*total-offset;
            }

            internal bool Pop(ref float distance)
            {
                if(depth==destination)return false;
                offset+=Current.Total;
                distance-=Current.Total;
                depth--;
                return true;
            }

            internal void EnterLast(HandContact.Side model,ref float distance)
            {
                offset+=Current.Total;
                distance-=Current.Total;
                depth=0;
                curve.Begin(model,via,target);
            }
        }

        readonly HandMotion[] handMotion={new HandMotion(),new HandMotion()};

        void AdvanceCompound(int s,float dt)
        {
            var motion=handMotion[s];
            var model=Field.HandContact.hands[s];
            handTransT[s]+=dt/motion.duration;
            if(handTransT[s]>=1){
                handTransActive[s]=false;
                SetSolvedPose(s,model.poses[PresetIndex(motion.target)],motion.target);
                handPreset[s]=motion.target;
                return;
            }
            float distance=motion.Distance(handTransT[s]);
            if(handRoutePending[s]){
                while(distance>=motion.Current.Total && motion.Pop(ref distance)){}
                if(distance>=motion.Current.Total && motion.last!=null){
                    motion.EnterLast(model,ref distance);
                    handPreset[s]=motion.via;
                    handTransTarget[s]=motion.target;
                    handRoutePending[s]=false;
                    handRouteSegmentStart[s]=0;
                    handRouteSegmentEnd[s]=1;
                    handRouteSegmentSeparation[s]=0;
                }else{
                    handRouteSegmentStart[s]=motion.Phase;
                    handRouteSegmentEnd[s]=motion.Backward?0:1;
                    handRouteSegmentSeparation[s]=motion.Separation;
                }
                handRouteSourceEndpoint[s]=motion.curve.source;
                handRouteFrom[s]=motion.curve.from;
                handRouteTo[s]=motion.curve.to;
            }
            var timing=handRoutePending[s]?motion.Current:motion.last;
            SampleHandSegment(s,timing.Progress(distance));
        }
    }
}
