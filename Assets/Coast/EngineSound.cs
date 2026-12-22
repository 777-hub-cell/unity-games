using System;
using UnityEngine;

namespace Coast
{
    // Procedural four-pulse engine loop. Crossfade the induction harmonics with throttle.
    public sealed class EngineSound : MonoBehaviour
    {
        volatile float frequency,load,skid,level,pace,rumble,hit,rail;
        int rate;
        double phase;
        float f,g,s,amp,wind,thump,road,air,hiss;
        double tyrePhase;
        uint state=2751;
        public void Init()
        {
            rate=Math.Max(8000,AudioSettings.outputSampleRate);
            var source=gameObject.AddComponent<AudioSource>();
            source.playOnAwake=false;source.spatialBlend=0;
            source.clip=AudioClip.Create("V8",rate,1,rate,false);
            source.loop=true;source.Play();
        }
        public void Set(Driver car,bool running){
            frequency=(float)car.rpm/60f;
            load=(float)car.throttle;
            level=running?.12f:0;
            pace=(float)Math.Min(1,car.speed/60);
            skid=(float)Math.Min(1,Math.Abs(car.slip)*2.6+Math.Max(0,car.tyreLoad-.82)*.64);
            double edge=Math.Abs(car.lane);
            rumble=edge>6.42&&edge<7.96?pace:0;
            hit=(float)Math.Pow(car.impact/.32,3);
            rail=car.scrape>0?pace:0;
        }
        void OnAudioFilterRead(float[] samples,int channels)
        {
            if(rate==0)return;
            for(int i=0;i<samples.Length;i+=channels){
                f+=(frequency-f)*.002f; g+=(load-g)*.002f; s+=(skid-s)*.002f; amp+=(level-amp)*.001f;
                phase+=f*2*Math.PI/rate; if(phase>Math.PI*2)phase-=Math.PI*2;
                state=unchecked(state*1664525+1013904223);
                float noise=(float)state/2147483648f-1;
                wind+=(noise-wind)*.18f;
                double tone=.44*Math.Sin(phase*2)+.82*Math.Sin(phase*4+.28*Math.Sin(phase))+.42*Math.Sin(phase*8)+.16*Math.Sin(phase*12);
                air+=(pace-air)*.0007f;
                road+=(rumble-road)*.003f;
                hiss+=(rail-hiss)*.004f;
                thump+=(wind-thump)*.034f;
                tyrePhase+=air*2*Math.PI*53/rate;
                if(tyrePhase>Math.PI*2)tyrePhase-=Math.PI*2;
                float tyres=s*(noise*.36f+(float)Math.Sin(phase*9)*.21f)
                    +road*(float)Math.Sin(tyrePhase)*.72f+hiss*(noise-wind)*.63f;
                float value=amp*((float)tone*(.42f+.48f*g)+wind*(.08f+air*air*1.6f)
                    +tyres+hit*thump*5.8f);
                for(int n=0;n<channels;n++) samples[i+n]=value;
            }
        }
    }
}
