using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// One request at a time on private pipes. Each utterance uses a fresh recognizer stream.
static class VoiceRecognizer {
    const int idleMs=90000;
    static readonly object gate=new object();
    static readonly Stopwatch idle=new Stopwatch();
    static readonly Timer expiry=new Timer(Expire,null,Timeout.Infinite,Timeout.Infinite);
    static Process worker;

    static void Expire(object state){
        lock(gate){
            if(worker!=null && idle.ElapsedMilliseconds>=idleMs)CloseWorker();
        }
    }
    static void ResetExpiry(){
        idle.Restart();
        expiry.Change(idleMs+100,Timeout.Infinite);
    }
    static void CloseWorker(){
        if(worker==null)return;
        using(var old=worker){
            worker=null;
            try{old.StandardInput.Close();}catch(IOException){}
            if(!old.WaitForExit(1200)){
                try{old.Kill();}catch(InvalidOperationException){}
            }
        }
    }
    public static void Release(){
        lock(gate)CloseWorker();
    }
    static void EnsureWorker(){
        if(worker!=null && !worker.HasExited)return;
        CloseWorker();
        string py=Environment.GetEnvironmentVariable("FATFISH_ASR_PYTHON");
        if(String.IsNullOrWhiteSpace(py))py="python.exe";
        var info=new ProcessStartInfo(py,"-I -B asr/listen.py --worker"){
            WorkingDirectory=Path.GetDirectoryName(typeof(VoiceRecognizer).Assembly.Location),
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
            RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8,RedirectStandardError=true
        };
        worker=Process.Start(info);
        worker.BeginErrorReadLine();
    }
    public static void WarmUp(){
        lock(gate){
            try{EnsureWorker();ResetExpiry();}
            catch(Exception){CloseWorker();} // Decode retries and reports any persistent startup error.
        }
    }
    static string Exchange(Process process,byte[] pcm){
        var pipe=process.StandardInput.BaseStream;
        byte[] header=BitConverter.GetBytes(pcm.Length);
        pipe.Write(header,0,header.Length);
        pipe.Write(pcm,0,pcm.Length);
        pipe.Flush();
        string line=process.StandardOutput.ReadLine();
        if(line==null)throw new EndOfStreamException();
        return line.Trim();
    }
    public static string Decode(byte[] pcm){
        if(pcm.Length<8000 || pcm.Length>960000 || pcm.Length%2!=0)return "";
        lock(gate){
            for(int attempt=0;;attempt++){
                try{
                    EnsureWorker();
                    var active=worker;
                    var result=Task.Run(()=>Exchange(active,pcm));
                    if(Task.WhenAny(result,Task.Delay(35000)).GetAwaiter().GetResult()!=result){
                        try{active.Kill();}catch(InvalidOperationException){}
                        throw new TimeoutException();
                    }
                    string text=result.GetAwaiter().GetResult();
                    ResetExpiry();
                    return text;
                }catch(IOException){
                    CloseWorker();
                    if(attempt!=0)throw;
                }catch{
                    CloseWorker();
                    throw;
                }
            }
        }
    }
}
