using System;
using UnityEngine;

namespace Coast
{
    // Procedural four-pulse engine loop. Crossfade the induction harmonics with throttle.
    public sealed class EngineSound : MonoBehaviour
    {
        volatile float frequency,load,skid,level;
        int rate;
        double phase;
        float f,g,s,amp,wind;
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
            skid=(float)Math.Min(1,Math.Abs(car.slip)*2.7+car.impact*4);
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
                float value=amp*((float)tone*(.42f+.48f*g)+wind*(.42f+f*.003f)+s*(noise*.48f+(float)Math.Sin(phase*14)*.32f));
                for(int n=0;n<channels;n++) samples[i+n]=value;
            }
        }
    }
}
