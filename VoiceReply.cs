using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Media;

partial class Pet {
    static readonly string voiceFolder=Environment.GetEnvironmentVariable("FATFISH_VOICE_DIR")
        ?? System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"songs");
    // The console starts IndexTTS on demand. A cold start can take several minutes.
    static readonly HttpClient speechHttp=new HttpClient(new HttpClientHandler{
        UseProxy=false,AllowAutoRedirect=false
    }){Timeout=TimeSpan.FromMinutes(11),MaxResponseContentBufferSize=65536};
    sealed class VoicePreview {
        public bool ok {get;set;}
        public string url {get;set;}
        public string text {get;set;}
    }
    CancellationTokenSource voiceRequest;
    double voiceStarted;
    MediaPlayer voicePlayer;

    void UpdateVoiceWait(double t){
        if(voiceRequest==null || t-voiceStarted<10 || talkBadge.Text=="等语音")return;
        talkBadge.Text="等语音";
        talkBadge.ToolTip="语音引擎首次启动可能需要几分钟，点“取消”可以停止等待。";
        listenBtn.ToolTip=talkBadge.ToolTip;
    }

    void SetVoiceReplies(bool enabled){
        prefs.voiceReplies=enabled;
        if(!enabled)StopVoiceReply();
        Save();
    }

    void UpdateVoiceUi(){
        var label=(TextBlock)listenBtn.Child;
        talkBadge.ToolTip=null;
        if(mic!=null){
            label.Text="结束";
            listenBtn.ToolTip="结束录音并识别";
        }else if(decoding || voiceChat!=null || voiceRequest!=null){
            label.Text="取消";
            listenBtn.ToolTip="取消本轮语音，或按住中键重新说";
        }else if(voicePlayer!=null){
            label.Text="停播";
            listenBtn.ToolTip="停止播放这句回复";
        }else{
            label.Text="说话";
            listenBtn.ToolTip="说完后停顿一下，也可以说“跳个舞”“打开衣橱”“回小窝”";
        }
        if(voiceRequest!=null)talkBadge.Text="合成中";
        else if(voicePlayer!=null)talkBadge.Text="播放中";
        else if(voiceChat!=null)talkBadge.Text="思考中";
        else talkBadge.Text="✦";
    }

    void StopVoiceReply(){
        var pending=voiceRequest;
        voiceRequest=null;
        if(pending!=null)pending.Cancel();
        var playingReply=voicePlayer;
        voicePlayer=null;
        if(playingReply!=null)playingReply.Close();
        UpdateVoiceUi();
    }

    static async Task<string> SynthesizeReply(string text,string style,CancellationToken token){
        // Use the local preview route. The response must name a generated WAV in the bot's voice folder.
        var serializer=new System.Web.Script.Serialization.JavaScriptSerializer();
        var payload=new System.Collections.Generic.Dictionary<string,string>{{"text",text}};
        if(style=="gentle" || style=="upbeat")payload["style"]=style;
        using(var content=new StringContent(serializer.Serialize(payload),Encoding.UTF8,"application/json"))
        using(var response=await speechHttp.PostAsync(console+"api/voices/test",content,token).ConfigureAwait(false)){
            response.EnsureSuccessStatusCode();
            string raw=await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            var preview=serializer.Deserialize<VoicePreview>(raw);
            if(preview==null || !preview.ok || preview.text!=text)throw new IOException("语音合成未完成");
            var match=Regex.Match(preview.url??"",@"\A/api/voices/file\?dir=tts&name=([a-f0-9-]{36}\.wav)\z");
            if(!match.Success)throw new IOException("语音文件名称无效");
            string file=System.IO.Path.Combine(voiceFolder,match.Groups[1].Value);
            if(!File.Exists(file))throw new FileNotFoundException();
            return file;
        }
    }

    void ShowVoiceFailure(){
        StopVoiceReply();
        talkBadge.Text="仅文字";
        talkBadge.ToolTip="语音暂时不可用，请检查本机控制台的音色服务";
    }

    async void PlayVoiceReply(string text,string style){
        if(text.Length>120 || !prefs.voiceReplies || !editor.IsVisible)return;
        var player=new MediaPlayer();
        voicePlayer=player;
        using(var request=new CancellationTokenSource()){
            voiceRequest=request;
            voiceStarted=Now;
            UpdateVoiceUi();
            try{
                string file=await SynthesizeReply(text,style,request.Token);
                if(request.IsCancellationRequested || voiceRequest!=request)return;
                voiceRequest=null;
                player.MediaEnded+=delegate{if(voicePlayer==player)StopVoiceReply();};
                player.MediaFailed+=delegate{if(voicePlayer==player)ShowVoiceFailure();};
                player.Open(new Uri(file));
                player.Play();
                UpdateVoiceUi();
            }catch(Exception){
                if(!request.IsCancellationRequested)ShowVoiceFailure();
            }
        }
    }
}
