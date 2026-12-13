using UnityEngine;
public static class HouseSound
{
    public static AudioClip Step, Key, Switch, Hum;
    public static void Init()
    {
        if(Step) return;
        Step=Make("Floorboard",.19f,76,40,.26f);
        Key=Make("Brass tag",.53f,1120,640,.04f);
        Switch=Make("Switch",.09f,190,90,.5f);
        Hum=Make("Rain on roof",4,42,42,.09f,true);
    }
    static AudioClip Make(string name,float length,float start,float end,float noise,bool loop=false)
    {
        const int rate=22050;
        var data=new float[Mathf.RoundToInt(length*rate)];
        var rand=new System.Random(881);
        float phase=0, filtered=0;
        for(int i=0;i<data.Length;i++)
        {
            float fraction=(float)i/data.Length;
            phase+=2*Mathf.PI*Mathf.Lerp(start,end,fraction)/rate;
            filtered=Mathf.Lerp(filtered,(float)rand.NextDouble()*2-1,.11f);
            float envelope=loop?(.65f+.08f*Mathf.Cos(2*Mathf.PI*fraction)):Mathf.Exp(-fraction*6)*Mathf.Min(i/70f,1);
            data[i]=(Mathf.Sin(phase)*.29f+filtered*noise)*envelope;
        }
        var clip=AudioClip.Create(name,data.Length,1,rate,false);
        clip.SetData(data,0);
        return clip;
    }
    public static AudioSource Source(GameObject owner,float spatial)
    {
        var a=owner.AddComponent<AudioSource>();
        a.playOnAwake=false; a.spatialBlend=spatial; a.minDistance=1.4f; a.maxDistance=15;
        a.rolloffMode=AudioRolloffMode.Linear;
        return a;
    }
    public static void Play(AudioSource source,AudioClip clip,float volume)
    { source.PlayOneShot(clip,volume); }
}
