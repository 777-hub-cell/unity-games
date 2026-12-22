using System;
using UnityEngine;

namespace Coast
{
    public sealed class EngineSound : MonoBehaviour
    {
        volatile V8Mix mix;

        public void Init()
        {
            if(mix!=null)return;
            int rate=Math.Max(8000,AudioSettings.outputSampleRate);
            mix=new V8Mix(rate);
            var source=gameObject.AddComponent<AudioSource>();
            source.playOnAwake=false;
            source.spatialBlend=0;
            source.clip=AudioClip.Create("Apex Coast V8 carrier",rate,1,rate,false);
            source.loop=true;
            source.Play();
        }

        public void Set(Driver car,bool running)
        {
            var m=mix;
            if(m==null)return;
            double edge=Math.Abs(car.lane);
            m.Set((float)car.rpm,(float)car.throttle,(float)car.speed,
                (float)(Math.Abs(car.slip)*2.4+Math.Max(0,car.tyreLoad-.78)*.8),
                edge>6.42&&edge<7.96,car.scrape>0,(float)(car.impact/.32),car.gear,running);
        }

        void OnAudioFilterRead(float[] samples,int channels)
        {
            var m=mix;
            if(m!=null)m.Render(samples,channels);
        }
    }

    // Original procedural audio. The callback owns all filter and oscillator state.
    internal sealed class V8Mix
    {
        const int TableSize=2048;
        readonly float[] coast=new float[TableSize],loaded=new float[TableSize],tread=new float[TableSize];
        readonly float invRate,fast,medium,slow,subCut,lowCut,midCut,highCut;
        volatile float rpmTarget=1100,gasTarget,speedTarget,skidTarget,kerbTarget,railTarget,impactTarget;
        volatile int gearTarget=1;
        volatile bool running;
        float rpm=1100,gas,speed,skid,kerb,rail,master;
        float impact,seenImpact,shift,shiftSmoothed,phase,treadPhase,idleVariance,low,mid,high,sub;
        int gear=1;
        bool wasRunning;
        uint rng=0xBA7C91u;

        public V8Mix(int sampleRate)
        {
            invRate=1f/Math.Max(8000,sampleRate);
            fast=Response(120);medium=Response(48);slow=Response(20);
            subCut=Response(2*Math.PI*36);lowCut=Response(2*Math.PI*180);
            midCut=Response(2*Math.PI*760);highCut=Response(2*Math.PI*2900);
            for(int i=0;i<TableSize;i++){
                // Table period is two crank revolutions: eighth harmonic gives four firings per revolution.
                double x=i*2*Math.PI/TableSize;
                tread[i]=(float)Math.Sin(x);
                coast[i]=(float)(.21*Math.Sin(2*x+.35)+.12*Math.Sin(4*x)+.54*Math.Sin(8*x)
                    +.19*Math.Sin(16*x+.42)+.08*Math.Sin(24*x+1.2)+.035*Math.Sin(32*x));
                loaded[i]=(float)(.14*Math.Sin(2*x)+.11*Math.Sin(6*x+.7)+.59*Math.Sin(8*x)
                    +.33*Math.Sin(16*x+.90)+.17*Math.Sin(24*x+1.37)+.09*Math.Sin(32*x+1.63)
                    +.055*Math.Sin(40*x+1.9)+.025*Math.Sin(48*x+2.3));
            }
        }
        float Response(double hz)=>1f-(float)Math.Exp(-hz*invRate);
        static float Unit(float x)=>Math.Max(0f,Math.Min(1f,x));
        static float Read(float[] wave,float cycle){
            float x=cycle*TableSize;
            int i=(int)x;
            float a=wave[i&(TableSize-1)];
            return a+(wave[(i+1)&(TableSize-1)]-a)*(x-i);
        }
        public void Set(float revs,float accelerator,float metresPerSecond,float slip,
            bool onKerb,bool onRail,float collision,int selectedGear,bool playing)
        {
            rpmTarget=Math.Max(950f,Math.Min(9400f,revs));gasTarget=Unit(accelerator);
            speedTarget=Math.Max(0f,Math.Min(90f,metresPerSecond));skidTarget=Unit(slip);
            kerbTarget=onKerb?Unit(metresPerSecond/19f):0;
            railTarget=onRail?Unit(metresPerSecond/25f):0;
            impactTarget=Unit(collision);gearTarget=selectedGear;running=playing;
        }
        public void Render(float[] samples,int channels)
        {
            if(channels<=0)return;
            bool active=running;
            int nextGear=gearTarget;
            float r=rpmTarget,g=gasTarget,s=speedTarget,k=skidTarget,b=kerbTarget,l=railTarget,h=impactTarget;
            if(active&&wasRunning){
                if(nextGear>gear&&g>.2f)shift=1;
                if(h>seenImpact+.035f)impact=Math.Max(impact,h);
            }else{
                shift=0;
                if(!active)impact=0;
            }
            seenImpact=h;gear=nextGear;wasRunning=active;
            if(!active&&master<.0001f){Array.Clear(samples,0,samples.Length);return;}

            float volume=active?1f:0f;
            int end=samples.Length-samples.Length%channels;
            for(int i=0;i<end;i+=channels){
                rpm+=(r-rpm)*medium;gas+=(g-gas)*medium;speed+=(s-speed)*slow;
                skid+=(k-skid)*medium;kerb+=(b-kerb)*fast;rail+=(l-rail)*fast;
                master+=(volume-master)*medium;
                rng^=rng<<13;rng^=rng>>17;rng^=rng<<5;
                float n=(rng>>8)*(1f/8388608f)-1f;
                sub+=(n-sub)*subCut;low+=(n-low)*lowCut;mid+=(n-mid)*midCut;high+=(n-high)*highCut;
                idleVariance+=(sub-idleVariance)*slow;
                float motion=Unit(speed/68f),idle=1f-Unit((rpm-1050f)/1250f);
                phase+=(rpm+idle*idleVariance*125f)*(invRate/120f);
                if(phase>=1)phase-=1;
                treadPhase+=(15f+speed*2.5f)*invRate;
                if(treadPhase>=1)treadPhase-=1;
                shiftSmoothed+=(shift-shiftSmoothed)*fast;
                float lift=shiftSmoothed*shiftSmoothed, blend=gas*(1f-.85f*lift);
                float quiet=Read(coast,phase);
                float engine=(quiet+(Read(loaded,phase)-quiet)*blend)
                    *(.125f+.21f*blend+.04f*motion)*(1f-.48f*lift)
                    +(mid-low)*(.02f+.055f*blend)+sub*idle*.18f;
                float wind=(mid-sub)*motion*motion*.48f;
                float road=(low*.22f+(mid-low)*.16f)*motion;
                float tires=(high-low)*.28f*skid;
                float strip=kerb*(Read(tread,treadPhase)*.09f+(mid-sub)*.24f);
                float scrape=(high-mid)*rail*.31f;
                float bump=impact*(low*.92f+(high-mid)*impact*.23f);
                impact*=1f-slow;shift=Math.Max(0f,shift-invRate*6.25f);
                float value=master*(engine+wind+road+tires+strip+scrape+bump);
                float magnitude=Math.Abs(value);
                if(magnitude>.66f)value=(value<0?-1f:1f)*(.66f+.27f*(magnitude-.66f)/(magnitude-.39f));
                for(int c=0;c<channels;c++)samples[i+c]=value;
            }
            for(int i=end;i<samples.Length;i++)samples[i]=0;
        }
    }
}
