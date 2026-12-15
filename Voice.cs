using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

// The microphone supplies 50 ms frames. Require sustained sound before arming
// the end-of-sentence timer so a single bump doesn't submit an empty turn.
sealed class SpeechActivity {
    readonly double[] recent=new double[24];
    int frames,hits;
    double floor;
    public int LastSpeechMs {get;private set;}
    public int PauseMs {get;private set;}
    public SpeechActivity(){LastSpeechMs=-1;PauseMs=900;}

    public void Observe(double level,int elapsed){
        recent[frames%recent.Length]=level;
        frames++;
        double lowest=level,highest=level;
        for(int i=0;i<Math.Min(frames,recent.Length);i++){
            lowest=Math.Min(lowest,recent[i]);
            highest=Math.Max(highest,recent[i]);
        }
        if(LastSpeechMs<0)floor=lowest;
        // Follow a steady fan or microphone gain change, not an isolated loud syllable.
        if(frames>=recent.Length && highest<lowest*1.35)floor=lowest;
        double threshold=Math.Max(.0026,floor*(LastSpeechMs<0?2.1:1.65));
        if(level<threshold){
            hits=Math.Max(0,hits-1);
            return;
        }
        hits=Math.Min(3,hits+1);
        if(hits>=(LastSpeechMs>=0?2:3)){
            if(LastSpeechMs>=0 && elapsed-LastSpeechMs>=450)PauseMs=1250;
            LastSpeechMs=elapsed;
        }
    }
    public bool AtEnd(int elapsed){
        return LastSpeechMs>=0 && elapsed-LastSpeechMs>=PauseMs;
    }
}

// Short-lived input on the system default recording device. All PCM stays in memory.
sealed class MicInput : IDisposable {
    [StructLayout(LayoutKind.Sequential,Pack=2)] struct Format { public ushort tag,channels; public uint rate,bytesPerSec;public ushort align,bits,extra; }
    [StructLayout(LayoutKind.Sequential)] struct Header {public IntPtr data;public uint length,recorded;public IntPtr user;public uint flags,loops;public IntPtr next,reserved;}
    [DllImport("winmm.dll")] static extern uint waveInOpen(out IntPtr h,uint dev,ref Format fmt,IntPtr cb,IntPtr instance,uint flags);
    [DllImport("winmm.dll")] static extern uint waveInPrepareHeader(IntPtr h,IntPtr hdr,int size);
    [DllImport("winmm.dll")] static extern uint waveInUnprepareHeader(IntPtr h,IntPtr hdr,int size);
    [DllImport("winmm.dll")] static extern uint waveInAddBuffer(IntPtr h,IntPtr hdr,int size);
    [DllImport("winmm.dll")] static extern uint waveInStart(IntPtr h);
    [DllImport("winmm.dll")] static extern uint waveInReset(IntPtr h);
    [DllImport("winmm.dll")] static extern uint waveInClose(IntPtr h);
    static readonly int hs=Marshal.SizeOf(typeof(Header));
    const int n=16,block=1600;
    readonly IntPtr[] headers=new IntPtr[n],data=new IntPtr[n]; readonly bool[] prepared=new bool[n];
    readonly MemoryStream pcm=new MemoryStream(); readonly byte[] chunk=new byte[block];
    IntPtr h;int cursor;bool disposed;
    public double Level;
    public readonly SpeechActivity Speech=new SpeechActivity();
    static void Ok(uint rc){if(rc!=0)throw new IOException("录音设备错误 "+rc);}
    public MicInput(){
        try{
            var f=new Format{tag=1,channels=1,rate=16000,bytesPerSec=32000,align=2,bits=16};
            Ok(waveInOpen(out h,0xffffffff,ref f,IntPtr.Zero,IntPtr.Zero,0));
            for(int i=0;i<n;i++){
                headers[i]=Marshal.AllocHGlobal(hs);data[i]=Marshal.AllocHGlobal(block);
                var a=new Header{data=data[i],length=block};Marshal.StructureToPtr(a,headers[i],false);
                Ok(waveInPrepareHeader(h,headers[i],hs));prepared[i]=true;Ok(waveInAddBuffer(h,headers[i],hs));
            }
            Ok(waveInStart(h));
        }catch{Dispose();throw;}
    }
    void Drain(bool requeue){
        for(int i=0;i<n;i++){
            if(headers[cursor]==IntPtr.Zero)return;
            var a=(Header)Marshal.PtrToStructure(headers[cursor],typeof(Header));if((a.flags&1)==0)return;
            int count=Math.Min(block,(int)a.recorded)&~1;
            if(count>0 && pcm.Length<672000){
                Marshal.Copy(data[cursor],chunk,0,count);
                pcm.Write(chunk,0,count);
                double sum=0,squares=0;
                for(int j=0;j<count;j+=2){
                    double v=(short)(chunk[j]|(chunk[j+1]<<8))/32768.0;
                    sum+=v;
                    squares+=v*v;
                }
                double mean=sum/(count/2);
                Level=Math.Sqrt(Math.Max(0,squares/(count/2)-mean*mean));
                Speech.Observe(Level,(int)pcm.Length/32);
            }
            int k=cursor;cursor=(cursor+1)%n;
            if(requeue)Ok(waveInAddBuffer(h,headers[k],hs));
        }
    }
    public int Poll(){Drain(true);return (int)pcm.Length/32;}
    public byte[] Finish(){try{Ok(waveInReset(h));Drain(false);return pcm.ToArray();}finally{Dispose();}}
    public void Dispose(){if(disposed)return;disposed=true;
        if(h!=IntPtr.Zero)waveInReset(h);
        for(int i=0;i<n;i++){
            // Never free a header if the device still owns it.
            if(prepared[i] && waveInUnprepareHeader(h,headers[i],hs)!=0)continue;
            if(headers[i]!=IntPtr.Zero)Marshal.FreeHGlobal(headers[i]);if(data[i]!=IntPtr.Zero)Marshal.FreeHGlobal(data[i]);
        }
        if(h!=IntPtr.Zero)waveInClose(h);h=IntPtr.Zero;pcm.Dispose();
    }
}

partial class Pet {
    MicInput mic; long micEpoch; bool decoding,pressHold;
    double micAt,lastMeter;
    readonly DispatcherTimer meter=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(50)};
    void SetupVoice(){
        Closed+=delegate{Task.Run((Action)VoiceRecognizer.Release);};
        meter.Tick+=delegate{MeterTick();};
        pet.PreviewMouseDown+=delegate(object s,MouseButtonEventArgs e){
            if(e.ChangedButton!=MouseButton.Middle)return;e.Handled=true;StartMic(true);
        };
        pet.PreviewMouseUp+=delegate(object s,MouseButtonEventArgs e){if(e.ChangedButton==MouseButton.Middle && pressHold){e.Handled=true;FinishMic();}};
        pet.LostMouseCapture+=delegate{if(pressHold&&mic!=null)CancelMic();};
        Deactivated+=delegate{if(pressHold && mic!=null)CancelMic();};
    }
    void OpenVoiceChat(){
        ClosePetMenu();
        if(!IsVisible)Restore();
        StartMic(false);
    }
    void ToggleMic(){
        if(mic!=null){FinishMic();return;}
        if(voiceRequest!=null || voicePlayer!=null){StopVoiceReply();return;}
        if(decoding || voiceChat!=null){CancelMic();Say("已取消。",3);Pose(4,.3);return;}
        StartMic(false);
    }
    void StartMic(bool hold){
        if((busy && voiceChat==null) || mic!=null || drag)return;
        CancelMic();
        tap.Stop();StopSong();if(!editor.IsVisible)Chat();
        try{mic=new MicInput();}catch{Say("麦克风打不开。请检查 Windows 的麦克风权限和默认输入设备。",8);return;}
        pressHold=hold;micEpoch++;micAt=Now;lastMeter=-1;
        if(hold&&!pet.CaptureMouse()){CancelMic();Say("请点聊天框里的“说话”再试。",6);return;}
        Task.Run((Action)VoiceRecognizer.WarmUp);
        UpdateVoiceUi();
        Say(hold?"正在听，松开中键结束 · Esc 取消":"正在听，说完停顿一下 · Esc 取消",22);meter.Start();
    }
    void MeterTick(){
        if(mic==null)return;
        try{
            int elapsed=mic.Poll();double age=Now-micAt;
            if(age>=20 || (!pressHold && mic.Speech.AtEnd(elapsed))){FinishMic();return;}
            if(!pressHold && mic.Speech.LastSpeechMs<0 && age>=6){CancelMic();Say("没听清，可以按住中键再说一次。",6);return;}
            if(age-lastMeter>.20){lastMeter=age;int bars=Math.Min(6,(int)(Math.Sqrt(mic.Level)*20));words.Text="正在听 "+new string('▮',bars)+new string('·',6-bars)+"  "+(20-(int)age)+" 秒  ·  "+(pressHold?"松开结束":"再点结束");}
        }catch{CancelMic();Say("麦克风已断开，重新连接后可以再试。",6);}
    }
    void CancelMic(){
        micEpoch++;meter.Stop();var m=mic;mic=null;
        bool release=pressHold;pressHold=false;if(release && pet.IsMouseCaptured)pet.ReleaseMouseCapture();
        if(m!=null)m.Dispose();decoding=false;
        CancelVoiceChat();
        StopVoiceReply();
    }
    static string DecodeVoice(byte[] bytes){
        return VoiceRecognizer.Decode(bytes);
    }
    async void FinishMic(){
        var recording=mic;if(recording==null)return;
        long epoch=micEpoch;mic=null;meter.Stop();bool release=pressHold;pressHold=false;
        if(release && pet.IsMouseCaptured)pet.ReleaseMouseCapture();
        try{
            byte[] bytes=recording.Finish();
            if(bytes.Length<8000){Say("这句有点短，再说一次吧。",6);return;}
            decoding=true;UpdateVoiceUi();Say("正在本机识别…",40);
            string result=await Task.Run(()=>DecodeVoice(bytes));
            if(epoch!=micEpoch||!editor.IsVisible||!IsVisible)return;
            if(result.Length==0){Say("没听清，再说一次吧。",6);return;}
            decoding=false;
            UpdateVoiceUi();
            HandleVoiceText(result);
        }catch{if(epoch==micEpoch)Say("本机识别暂时不可用，仍可以打字聊天。",8);}
        finally{if(epoch==micEpoch){decoding=false;UpdateVoiceUi();}}
    }
}
