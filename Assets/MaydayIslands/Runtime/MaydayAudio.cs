using UnityEngine;

namespace Mayday
{
    public class MaydayAudio : MonoBehaviour
    {
        static MaydayAudio instance;
        AudioSource music,engine,cues;
        AudioClip islandMusic,flightMusic;
        MaydaySession session;
        string previousNotice;
        void Start()
        {
            instance=this;session=GetComponent<MaydaySession>();
            music=gameObject.AddComponent<AudioSource>();music.loop=true;music.volume=.07f;
            engine=gameObject.AddComponent<AudioSource>();engine.loop=true;engine.volume=0;
            cues=gameObject.AddComponent<AudioSource>();cues.volume=.12f;
            islandMusic=Music(false);flightMusic=Music(true);music.clip=islandMusic;music.Play();
            const int rate=22050;var data=new float[rate];
            for(int i=0;i<data.Length;i++){float t=(float)i/rate;data[i]=Mathf.Sin(t*2*Mathf.PI*65)*.35f+Mathf.Sin(t*2*Mathf.PI*130)*.1f+Mathf.Sin(t*2*Mathf.PI*193)*.05f;}
            engine.clip=AudioClip.Create("Original propeller loop",rate,1,rate,false);engine.clip.SetData(data,0);engine.Play();
        }
        AudioClip Music(bool flight)
        {
            const int rate=22050;const int seconds=16;var data=new float[rate*seconds];int[] notes=flight?new[]{45,52,57,59,52,55,59,64}:new[]{48,55,60,64,55,62,67,64};
            for(int i=0;i<data.Length;i++)
            {
                float t=(float)i/rate;int n=(int)(t/2)%notes.Length;float phase=t%2,f=440*Mathf.Pow(2,(notes[n]-69)/12f);
                data[i]=Mathf.Sin(2*Mathf.PI*f*t)*Mathf.Exp(-phase*2.5f)*.22f+Mathf.Sin(2*Mathf.PI*f*.5f*t)*.045f;
            }
            var clip=AudioClip.Create(flight?"Original flight motif":"Original island motif",data.Length,1,rate,false);clip.SetData(data,0);return clip;
        }
        void Update()
        {
            if(!session)return;var a=session.State.aircraft;
            engine.volume=Mathf.Lerp(engine.volume,a.ignition&&!a.isolated[0]&&a.fuel>0?.10f+a.throttle*.07f:0,Time.deltaTime*3);
            engine.pitch=.65f+a.throttle*.85f;
            var desired=a.airborne?flightMusic:islandMusic;if(music.clip!=desired){music.clip=desired;music.Play();}
            if(session.Notice!=previousNotice){previousNotice=session.Notice;PlayCue(a.fire>0?260:660,.12f);}
        }
        public static void PlayCue(float frequency,float duration)
        {
            if(!instance||!instance.cues)return;const int rate=22050;var samples=new float[(int)(duration*rate)];
            for(int i=0;i<samples.Length;i++)samples[i]=Mathf.Sin(i*frequency*2*Mathf.PI/rate)*(1f-(float)i/samples.Length)*.25f;
            var clip=AudioClip.Create("Synthesized cue",samples.Length,1,rate,false);clip.SetData(samples,0);instance.cues.PlayOneShot(clip);Destroy(clip,duration+1);
        }
    }
}
