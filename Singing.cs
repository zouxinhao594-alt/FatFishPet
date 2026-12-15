using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;

partial class Pet {
    // A short-time loudness envelope and a beat grid. Neither audio capture nor a second player is needed.
    sealed class SongPulse {
        const int Hz=50;
        readonly float[] energy;
        public readonly double Period,Offset;
        public SongPulse(float[] values,double period,double offset){
            energy=values;Period=period;Offset=offset;
        }
        public double Level(double seconds){
            double index=Math.Max(0,seconds*Hz);
            if(index>=energy.Length-1)return .62;
            int i=(int)index;
            return energy[i]+(energy[i+1]-energy[i])*(index-i);
        }
        public static SongPulse Read(string path,CancellationToken token){
            try{
                using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,65536,FileOptions.SequentialScan))
                using(var br=new BinaryReader(stream)){
                    if(br.ReadUInt32()!=0x46464952)return null;
                    br.ReadUInt32();
                    if(br.ReadUInt32()!=0x45564157)return null;
                    int rate=0,channels=0;
                    while(stream.Position+8<=stream.Length){
                        token.ThrowIfCancellationRequested();
                        uint chunk=br.ReadUInt32(),bytes=br.ReadUInt32();
                        long end=stream.Position+bytes;
                        if(end>stream.Length)return null;
                        if(chunk==0x20746d66 && bytes>=16){
                            if(br.ReadUInt16()!=1)return null;
                            channels=br.ReadUInt16();rate=br.ReadInt32();
                            br.ReadUInt32();int align=br.ReadUInt16();
                            if(br.ReadUInt16()!=16 || align!=2*channels || channels<1 || channels>2 || rate<8000 || rate>96000)return null;
                        }else if(chunk==0x61746164 && rate!=0){
                            int count=(int)Math.Min(Hz*60*15,(long)bytes*Hz/(2*channels*rate));
                            if(count<Hz)return null;
                            var levels=new float[count];
                            var block=new byte[(rate/Hz+1)*2*channels];
                            for(int i=0;i<count;i++){
                                token.ThrowIfCancellationRequested();
                                int size=(int)(((long)(i+1)*rate/Hz-(long)i*rate/Hz)*2*channels);
                                int done=0;
                                while(done<size){
                                    int n=stream.Read(block,done,size-done);
                                    if(n==0)return null;
                                    done+=n;
                                }
                                double power=0;
                                for(int k=0;k<size;k+=2){
                                    int v=(short)(block[k]|block[k+1]<<8);
                                    power+=(double)v*v;
                                }
                                levels[i]=(float)Math.Sqrt(2*power/size);
                            }
                            return Analyze(levels,token);
                        }
                        stream.Position=end+(bytes&1);
                    }
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(OperationCanceledException){}
            return null;
        }
        static SongPulse Analyze(float[] values,CancellationToken token){
            float[] sorted=(float[])values.Clone();Array.Sort(sorted);
            double peak=Math.Max(64,sorted[(int)(sorted.Length*.95)]);
            double[] attack=new double[values.Length];
            double smoothed=0,last=0;
            for(int i=0;i<values.Length;i++){
                double v=Math.Min(1,values[i]/peak);
                attack[i]=Math.Max(0,v-last-.06);last=v;
                smoothed+=(v-smoothed)*(v>smoothed?.43:.14);
                values[i]=(float)smoothed;
            }
            int lag=25;
            double best=0;
            // Compare onsets across four beats, limiting movement to 79..150 BPM.
            for(int period=20;period<=38;period++){
                token.ThrowIfCancellationRequested();
                double score=0;
                for(int i=period;i<attack.Length;i++){
                    score+=attack[i]*attack[i-period];
                    if(i>=period*2)score+=.55*attack[i]*attack[i-period*2];
                    if(i>=period*4)score+=.28*attack[i]*attack[i-period*4];
                }
                if(score>best){best=score;lag=period;}
            }
            int start=0;best=0;
            for(int i=0;i<lag;i++){
                double score=0;
                for(int j=i;j<attack.Length;j+=lag)score+=attack[j];
                if(score>best){best=score;start=i;}
            }
            return new SongPulse(values,lag/(double)Hz,start/(double)Hz);
        }
    }

    struct SongStep {
        public int Pose;
        public double Lean,X,Y,Stretch,Angle,Time,Power;
    }
    // Normalized coordinates let the wardrobe and all three desktop sizes share one performance.
    static SongStep SingPose(string skin,double seconds,SongPulse pulse,double duration){
        double period=pulse==null?.5:pulse.Period;
        double beat=(seconds-(pulse==null?0:pulse.Offset))/period;
        double volume=pulse==null?.64:pulse.Level(seconds);
        double cycle=beat*2*Math.PI,side=Math.Sin(cycle*.25),bounce=.5+.5*Math.Cos(cycle);
        double strength=(.26+.74*volume)*Ramp(0,.38,seconds);
        if(duration>0)strength*=Ramp(0,.55,duration-seconds);
        int bar=(int)Math.Floor(Math.Max(0,beat))%16;
        int pose=2;
        if(seconds<.48 || (duration>0 && duration-seconds<.48) || volume<.045)pose=skin=="classic"?2:4;
        else if(bar==4 || bar==5 || bar>=14)pose=15;
        else if(bar==6 || bar==7 || bar==12 || bar==13)pose=7;
        double lift=pose==7?.055:pose==15?.038:.019;
        return new SongStep{Pose=pose,Time=seconds,Power=strength,
            X=.039*strength*side,Y=-strength*(lift*bounce+.006*Math.Sin(cycle*.5)),
            Lean=strength*(5.1*side+1.5*Math.Sin(cycle*.5-.35)),
            Stretch=.023*strength*Math.Sin(cycle+.2),
            Angle=strength*(4.5*Math.Sin(cycle*.5)+2.1*Math.Sin(cycle-.5))};
    }
    CancellationTokenSource pulseJob;
    SongPulse songPulse;
    bool singing;
    double songDuration;
    async void AnalyzeSong(MediaPlayer player,string path){
        var job=new CancellationTokenSource();
        pulseJob=job;
        var token=job.Token;
        try{
            var result=await Task.Run(()=>SongPulse.Read(path,token),token);
            if(!token.IsCancellationRequested && music==player)songPulse=result;
        }catch(OperationCanceledException){}
        finally{if(pulseJob==job)pulseJob=null;job.Dispose();}
    }
    void ClearPerformance(){
        if(pulseJob!=null){pulseJob.Cancel();pulseJob=null;}
        songPulse=null;singing=false;songDuration=0;pet.LowerMic();
    }
}
