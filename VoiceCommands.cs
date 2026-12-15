using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

partial class Pet {
    // Only final microphone transcripts enter this table. Chat replies are never commands.
    static readonly Dictionary<string,string> voiceMoves=new Dictionary<string,string>{
        {"跳舞","dance"},{"跳个舞","dance"},{"跳支舞","dance"},{"星光跳跳舞","dance"},
        {"鲸尾摆摆舞","swing"},{"挥挥手","wave"},{"打个招呼","wave"},
        {"伸个懒腰","stretch"},{"看书","read"},{"吃甜甜圈","snack"},
        {"追蝴蝶","butterfly"},{"追一下蝴蝶","butterfly"},{"踩拍子","toeTap"},
        {"看书打盹","bookNod"},{"跳两下","doubleHop"},{"跳2下","doubleHop"},
        {"歪歪头","listen"},{"踮脚张望","lookOver"},{"找平衡","balance"},{"鞠个躬","bow"}
    };

    static string VoiceWords(string value){
        return Regex.Replace(value,@"[\s\p{P}·]+","").ToLowerInvariant();
    }

    void HandleVoiceText(string transcript){
        if(!String.IsNullOrWhiteSpace(input.Text)){
            input.Text=(input.Text+" "+transcript).Trim();
            input.CaretIndex=input.Text.Length;
            Say("已加到草稿里，确认后按发送。",8);
            return;
        }
        string command=VoiceWords(transcript);
        command=Regex.Replace(command,@"^(?:大[肥飞]鱼|小肥鱼|小鱼)?(?:请你|请|给我|帮我|给爸爸)?","");
        command=Regex.Replace(command,@"[吧呀啦哦啊]$","");
        if(TryVoiceCommand(command))return;
        input.Text=transcript;
        SendChat(true);
    }

    bool TryVoiceCommand(string command){
        string move;
        if(voiceMoves.TryGetValue(command,out move)){
            BeginMove(move,false);
            return true;
        }
        switch(command){
            case "散步":case "散个步":case "走两步":case "出去走走":
                if(!walking)ManualStroll();return true;
            case "随机小动作":case "做个动作":case "来个动作":
                PerformRandomIdle();return true;
            case "打开衣橱":case "打开衣柜":
                CloseChat();OpenWardrobe();return true;
            case "换件衣服":case "换套衣服":case "换一套衣服":
                int index=Array.IndexOf(outfits,FindOutfit(prefs.skin));
                int offset=random.Next(1,outfits.Length);
                CloseChat();SetSkin(outfits[(index+offset)%outfits.Length].Id,true);
                return true;
            case "回小窝":case "回窝":case "回你的小窝":
                if(!prefs.life || prefs.nestLevel==0)Say("先在右键菜单里开启桌面生活、搭好小窝吧。",6);
                else{CloseChat();CallPetHome();}
                return true;
            case "睡觉":case "去睡觉":case "睡一会儿":
                Sleep(true);return true;
            case "停止播放":case "停止唱歌":case "安静一下":
                StopSong();CloseChat();return true;
            case "你会什么口令":case "语音帮助":
                Say("试试“追蝴蝶”“跳个舞”“换上冬日雪绒”“回小窝”或“唱光年之外”。",15);
                return true;
        }
        var change=Regex.Match(command,@"^换(?:上|成)(.+)$");
        if(change.Success){
            string name=change.Groups[1].Value;
            foreach(var outfit in outfits){
                string title=VoiceWords(outfit.Title);
                if(title!=name && !(outfit.Id=="classic" && name=="海蓝") &&
                    !(outfit.Id=="claude" && (name=="暖陶橙" || name=="claude")))continue;
                CloseChat();
                SetSkin(outfit.Id,true);
                return true;
            }
        }
        var sing=Regex.Match(command,@"^(?:唱(?:一首|首|一下)?|播放|点歌)(.+)$");
        if(sing.Success){
            string name=sing.Groups[1].Value;
            var songs=ScanSongs();
            if(name=="歌" || name=="一首歌"){
                if(songs.Count==0)Say("本机还没有可以播放的翻唱。",6);
                else{
                    var song=songs[random.Next(songs.Count)];
                    Sing(song.Value,song.Key);
                }
                return true;
            }
            foreach(var song in songs){
                if(VoiceWords(song.Key)!=name)continue;
                Sing(song.Value,song.Key);
                return true;
            }
        }
        return false;
    }
}
