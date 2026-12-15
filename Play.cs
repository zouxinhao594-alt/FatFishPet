using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;

partial class Pet {
    enum HitZone { HeadTop, EarLeft, EarRight, Face, Hair, Belly, Tail, Feet }

    readonly RotateTransform lean=new RotateTransform();
    readonly RotateTransform dangle=new RotateTransform();
    readonly Canvas fx=new Canvas{IsHitTestVisible=false};
    readonly Canvas targets=new Canvas();
    readonly int[] dance={8,9,10,9,11,9,7,15,11,9,10,9,8,7,10,2};
    readonly int[] swing={8,4,11,4,8,9,11,15,8,11,8,11,9,10,7,2};
    readonly Dictionary<string,int> lastPick=new Dictionary<string,int>();

    // Lines per hit zone and physics reaction.
    static readonly string[] headLines={
        "嘿嘿，摸摸头最舒服啦~",
        "呆毛被戳弯啦！再帮我顺顺嘛~",
        "爸爸的手暖暖的，想一直被摸头！",
        "呜哇，蕾丝发箍要歪掉啦嘿嘿~"
    };
    static readonly string[] earRightLines={
        "哎呀！蓝蝴蝶结是我精心系好的呢~",
        "右边的小耳鳍好痒呀，别捏啦！",
        "碰蝴蝶结会被大肥鱼记住的哦~"
    };
    static readonly string[] earLeftLines={
        "唔…鲸鱼耳鳍很敏感的嘛！",
        "戳耳朵能听到海浪声哦，哗啦哗啦~",
        "耳鳍动一下，雷达锁定爸爸啦！"
    };
    static readonly string[] faceLines={
        "噗——脸蛋被戳扁啦！",
        "哼哼，再捏腮红要收小鱼干当门票哦！",
        "干嘛一直戳人家脸呀，软乎乎的吧~",
        "呜喵！被偷袭脸蛋了！"
    };
    static readonly string[] hairLines={
        "海浪卷发是不是超顺滑的呀~",
        "不许偷偷拿我的蓝头发打结哦！",
        "哗啦~ 像不像深海里的水波纹？"
    };
    static readonly string[] bellyLines={
        "哈哈哈哈好痒呀！别挠肚子啦~",
        "咕噜噜…一戳肚子好像想吃甜甜圈了！",
        "你看围裙上的小鲸鱼，是不是超可爱？",
        "不许说我胖！这叫圆润的海洋流线型！"
    };
    static readonly string[] tailLines={
        "呀啊——尾巴不能随便捏啦！！",
        "呜哇！抓到尾巴了，大肥鱼要扑腾啦！",
        "尾巴是最怕痒的地方，快松手嘛~",
        "啪嗒啪嗒！再抓尾巴要甩你一脸水花咯！"
    };
    static readonly string[] feetLines={
        "跳起来！差点踩到爸爸鼠标啦~",
        "踢踏踢踏，要不要看我跳一支鲸尾舞？",
        "哎呀脚底板好痒，要踮起脚尖啦！"
    };
    static readonly string[] comboLines={
        "哇哇哇戳不停啦！大肥鱼投降求抱抱~",
        "连击太快啦！再戳要变身弹弹鱼咯！",
        "好啦好啦知道爸爸最喜欢逗我玩啦~"
    };
    static readonly string[] dizzyLines={
        "呀啊！晃得头晕晕的啦~",
        "停停停！大肥鱼要变成海洋奶昔啦~",
        "呜哇天旋地转，快把我放下来嘛！"
    };
    static readonly string[] flingLines={
        "哇呀——飞起来啦！！",
        "咻——大肥鱼起飞咯！",
        "冲鸭！像在海浪里滑翔一样！"
    };
    static readonly string[] bonkLines={
        "咚！撞到屏幕边边啦~",
        "哇呀，Duang一下弹回来啦！",
        "好险好险，圆润的肚子帮我缓冲了！"
    };

    string activity="";
    int beat=-1,score;
    double nextBlink,blinkEnd,lastStroke,stroke,lastHeart,gameEnd,spawnAt,nextEffect;
    Point lastPoint;
    bool playing,automatic;
    MediaPlayer music;
    string songTitle;

    // Physics state (60 FPS spring-damper + inertia glide + wall bounce).
    double lastTick;
    double dangleAngle,dangleVel;
    double tiltAngle,tiltVel;
    double squash,squashVel;
    double hopY,hopVy;
    double nudgeX,nudgeVx;
    double dragVx,dragVy,prevIvx;
    double lastDragTime,dragTrailAt;
    Point lastDragScreen;
    int shakeDir,shakeCount;
    double lastShakeFlip;
    bool dizzyTriggered;
    bool gliding;
    double winVx,winVy,lastBonkAt;

    // Hit zone combo tracking.
    HitZone lastZone=HitZone.Face;
    double lastZoneTime;
    int zoneCombo;

    readonly System.Media.SoundPlayer drop=MakeTone(520,850,125);
    readonly System.Media.SoundPlayer chime=MakeTone(780,1180,160);
    readonly System.Media.SoundPlayer pop=MakeTone(1080,395,92);

    static double ClampVal(double v,double min,double max){
        return v<min?min:(v>max?max:v);
    }

    string Pick(string key,string[] lines){
        if(lines.Length<=1)return lines.Length==1?lines[0]:"";
        int prev=-1;
        lastPick.TryGetValue(key,out prev);
        int idx=random.Next(lines.Length);
        if(idx==prev)idx=(idx+1+random.Next(lines.Length-1))%lines.Length;
        lastPick[key]=idx;
        return lines[idx];
    }

    // 预生成三段短促的水滴声，按下时无需读取文件或等待双击计时器。
    static System.Media.SoundPlayer MakeTone(double from,double to,int milliseconds){
        const int rate=44100;
        int count=rate*milliseconds/1000;
        var stream=new MemoryStream(44+2*count);
        using(var writer=new BinaryWriter(stream,System.Text.Encoding.ASCII,true)){
            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36+2*count);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);writer.Write((short)1);writer.Write((short)1);
            writer.Write(rate);writer.Write(2*rate);writer.Write((short)2);writer.Write((short)16);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));writer.Write(2*count);
            double phase=0;
            for(int i=0;i<count;i++){
                double u=(double)i/count;
                double hz=to+(from-to)*Math.Exp(-7*u);
                phase+=2*Math.PI*hz/rate;
                double envelope=Math.Min(1,i/(rate*.004))*Math.Exp(-4.7*u)*Math.Min(1,(count-1-i)/(rate*.012));
                writer.Write((short)(5100*envelope*(Math.Sin(phase)+.09*Math.Sin(2*phase))));
            }
        }
        stream.Position=0;
        var player=new System.Media.SoundPlayer(stream);
        player.Load();
        return player;
    }
    void ClickTone(System.Media.SoundPlayer tone){
        if(!prefs.clickSounds)return;
        try{tone.Play();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
    }

    // --- Drag & Release Physics Hooks ---
    void OnGrabStart(Point screen){
        CancelLife();
        InterruptIdle();
        StopOutfitMotion();
        gliding=false;winVx=0;winVy=0;
        dragVx=0;dragVy=0;prevIvx=0;
        lastDragScreen=screen;
        lastDragTime=Now;
        // Immediate tactile squish on mouse down.
        squashVel-=2.4;
    }

    void OnDragBegin(Point screen){
        lastDragScreen=screen;
        lastDragTime=Now;
        dragTrailAt=Now;
        shakeDir=0;shakeCount=0;dizzyTriggered=false;
        // Plushie pickup stretch & tiny lift pop.
        squashVel+=3.8;
        hopVy-=75;
        Burst(Width*0.5,Height-prefs.size*0.55,"○",3);
    }

    void OnDragMove(Point screen){
        double t=Now;
        double dt=t-lastDragTime;
        if(dt<0.004)return;
        var src=PresentationSource.FromVisual(this);
        Vector d=screen-lastDragScreen;
        if(src!=null && src.CompositionTarget!=null){
            d=src.CompositionTarget.TransformFromDevice.Transform(d);
        }
        double ivx=ClampVal(d.X/dt,-2600,2600);
        double ivy=ClampVal(d.Y/dt,-2600,2600);
        dragVx=dragVx*0.62+ivx*0.38;
        dragVy=dragVy*0.62+ivy*0.38;

        // Acceleration torque makes her swing naturally on sudden starts/reversals.
        double accelX=ivx-prevIvx;
        dangleVel+=ClampVal(accelX*0.22,-340,340);
        // Fast vertical jerks add elastic squash/stretch.
        squashVel+=ClampVal(-ivy*0.0014,-2.0,2.2);
        prevIvx=ivx;
        lastDragScreen=screen;
        lastDragTime=t;

        // Detect playful rapid left-right shaking.
        if(Math.Abs(dragVx)>460){
            int dir=dragVx>0?1:-1;
            if(shakeDir!=0 && dir!=shakeDir){
                if(t-lastShakeFlip<0.46)shakeCount++;
                else shakeCount=1;
                lastShakeFlip=t;
                if(shakeCount>=4 && !dizzyTriggered && !sleep && !busy && !editor.IsVisible){
                    dizzyTriggered=true;
                    shakeCount=0;
                    ClickTone(chime);
                    Burst(Width*0.5,Height-prefs.size*0.78,"✦",7);
                    Burst(Width*0.5,Height-prefs.size*0.68,"○",4);
                    Say(Pick("dizzy",dizzyLines),3.0);
                }
            }
            shakeDir=dir;
        }

        // Trailing sparkles/bubbles during brisk drags.
        double speed=Math.Sqrt(dragVx*dragVx+dragVy*dragVy);
        if(speed>340 && t>=dragTrailAt){
            dragTrailAt=t+0.085;
            Burst(Width*0.5-ClampVal(dragVx*0.025,-28,28),Height-prefs.size*0.48,random.Next(2)==0?"○":"✦",1);
        }
    }

    void OnDragRelease(){
        double t=Now;
        // If user paused holding her still right before releasing, zero out stale velocity.
        if(t-lastDragTime>0.09){dragVx=0;dragVy=0;}
        if(TrySnapToNestOnRelease(dragVx,dragVy)){
            dragVx=0;dragVy=0;
            return;
        }
        double speed=Math.Sqrt(dragVx*dragVx+dragVy*dragVy);
        if(speed>260){
            gliding=true;
            glideStartedAt=t;
            dockedInNest=false;
            winVx=ClampVal(dragVx*0.80,-1450,1450);
            winVy=ClampVal(dragVy*0.80,-1350,1350);
            dangleVel+=ClampVal(winVx*0.22,-320,320);
            squashVel+=2.0;
            if(!sleep && !busy && !editor.IsVisible){
                Pose(10,0.75);
                if(speed>680 && !dizzyTriggered){
                    Say(Pick("fling",flingLines),2.3);
                }
            }
        }else{
            Clamp();Save();
            // Soft plush landing cushion right where placed.
            squashVel-=4.2;
            hopVy=40;
            dangleVel*=0.65;
            if(!sleep && !busy && !editor.IsVisible){
                Pose(9,0.52);
                Burst(Width*0.5,Height-30,"✦",6);
            }
        }
        dragVx=0;dragVy=0;
    }

    void OnWallBonk(int nx,int ny,double impact){
        if(impact<95)return;
        double t=Now;
        if(nx!=0){
            squashVel+=ClampVal(impact*0.0085,1.5,4.8);
            tiltVel+=-nx*ClampVal(impact*0.48,85,250);
            nudgeVx+=-nx*95;
        }
        if(ny!=0){
            squashVel-=ClampVal(impact*0.0095,1.8,5.2);
            if(ny>0)hopVy=-Math.Min(110,impact*0.18);
        }
        if(t-lastBonkAt>0.18){
            lastBonkAt=t;
            ClickTone(pop);
            double bx=Width*0.5+nx*prefs.size*0.36;
            double by=Height-prefs.size*0.55+ny*prefs.size*0.32;
            Burst(bx,by,"✦",6);
            if(!sleep && !busy && !editor.IsVisible && impact>220){
                Pose(9,0.72);
                Say(Pick("bonk",bonkLines),2.4);
            }
        }
    }

    // --- Multi-Zone Click Interaction ---
    HitZone ClassifyHit(Point p){
        double sz=Math.Max(1.0,prefs.size);
        double nx=p.X/sz;
        double ny=p.Y/sz;
        if(ny>=0.70 && ((shown!=11 && nx>=0.58) || (shown==11 && nx<=0.42)))return HitZone.Tail;
        if(ny<0.25 && nx>=0.20 && nx<=0.80)return HitZone.HeadTop;
        if(ny>=0.20 && ny<=0.46 && nx>0.72)return HitZone.EarRight;
        if(ny>=0.20 && ny<=0.46 && nx<0.28)return HitZone.EarLeft;
        if(ny>=0.25 && ny<0.54 && nx>=0.26 && nx<=0.74)return HitZone.Face;
        if(ny>=0.84 && nx>=0.28 && nx<=0.72)return HitZone.Feet;
        if(ny>=0.44 && ny<=0.80 && (nx<0.28 || nx>0.72))return HitZone.Hair;
        return HitZone.Belly;
    }

    void TouchAt(Point localPos){
        if(busy||editor.IsVisible||playing)return;
        CancelLife();
        if(sleep){ClickTone(drop);Sleep(false);return;}

        double t=Now;
        HitZone zone=ClassifyHit(localPos);
        if(t-lastZoneTime<2.3){
            zoneCombo++;
        }else{
            zoneCombo=1;
        }
        lastZone=zone;
        lastZoneTime=t;

        Point burstPt;
        try{burstPt=pet.TranslatePoint(localPos,this);}
        catch{burstPt=new Point(Width*0.5,Height-prefs.size*0.6);}

        // Combo easter egg when poked rapidly 5+ times.
        if(zoneCombo>=5){
            zoneCombo=0;
            ClickTone(chime);
            hopVy=-240;
            squashVel+=4.0;
            tiltVel+=(random.Next(2)==0?1:-1)*220;
            Pose(7,2.4);
            Burst(burstPt.X,burstPt.Y,"♥",7);
            Burst(Width*0.5,Height-prefs.size*0.72,"✦",7);
            Say(Pick("combo",comboLines),2.8);
            return;
        }

        double nx=localPos.X/Math.Max(1.0,prefs.size);
        switch(zone){
            case HitZone.HeadTop:
                ClickTone(drop);
                squashVel-=3.4;
                tiltVel+=(nx<0.5?-120:120);
                Pose(random.Next(2)==0?2:5,2.2);
                Burst(burstPt.X,burstPt.Y,"♥",8);
                Say(Pick("head",headLines),2.7);
                break;

            case HitZone.EarRight:
                ClickTone(chime);
                tiltVel-=250;
                nudgeVx-=75;
                squashVel+=1.6;
                Pose(random.Next(2)==0?9:11,2.1);
                Burst(burstPt.X,burstPt.Y,"✦",7);
                Say(Pick("earR",earRightLines),2.7);
                break;

            case HitZone.EarLeft:
                ClickTone(chime);
                tiltVel+=250;
                nudgeVx+=75;
                squashVel+=1.6;
                Pose(random.Next(2)==0?9:1,2.1);
                Burst(burstPt.X,burstPt.Y,"✦",7);
                Say(Pick("earL",earLeftLines),2.7);
                break;

            case HitZone.Face:
                ClickTone(pop);
                squashVel-=2.6;
                nudgeVx+=(nx<0.5?85:-85);
                tiltVel+=(nx<0.5?140:-140);
                Pose(random.Next(3)==0?15:(random.Next(2)==0?1:9),2.2);
                Burst(burstPt.X,burstPt.Y,"♥",5);
                Burst(burstPt.X,burstPt.Y,"✦",4);
                Say(Pick("face",faceLines),2.7);
                break;

            case HitZone.Hair:
                ClickTone(drop);
                tiltVel+=(nx<0.5?-190:190);
                hopVy-=65;
                Pose(random.Next(2)==0?8:1,2.1);
                Burst(burstPt.X,burstPt.Y,"○",6);
                Burst(burstPt.X,burstPt.Y,"♪",3);
                Say(Pick("hair",hairLines),2.7);
                break;

            case HitZone.Tail:
                ClickTone(chime);
                hopVy=-275;
                squashVel+=4.2;
                tiltVel+=(shown==11?260:-260);
                Pose(random.Next(2)==0?10:7,2.2);
                Burst(burstPt.X,burstPt.Y,"✦",8);
                Burst(burstPt.X,burstPt.Y,"○",4);
                Say(Pick("tail",tailLines),2.8);
                break;

            case HitZone.Feet:
                ClickTone(drop);
                hopVy=-210;
                squashVel+=2.8;
                tiltVel+=(nx<0.5?160:-160);
                Pose(random.Next(2)==0?10:8,2.0);
                Burst(burstPt.X,burstPt.Y,"♪",7);
                Say(Pick("feet",feetLines),2.6);
                break;

            default: // Belly / Apron
                ClickTone(pop);
                squashVel-=4.5;
                hopVy=-85;
                int bellyPose=random.Next(3);
                Pose(bellyPose==0?7:(bellyPose==1?14:15),2.3);
                Burst(burstPt.X,burstPt.Y,"♪",5);
                Burst(burstPt.X,burstPt.Y,"♥",4);
                Say(Pick("belly",bellyLines),2.8);
                break;
        }
    }

    void SetupPlay(){
        var sheet=new BitmapImage();
        using(var stream=Asset("moves.png")){
            sheet.BeginInit();sheet.CacheOption=BitmapCacheOption.OnLoad;sheet.StreamSource=stream;sheet.EndInit();
        }
        int w=sheet.PixelWidth/4,h=sheet.PixelHeight/3;
        for(int i=0;i<12;i++){
            sprites[4+i]=new CroppedBitmap(sheet,new Int32Rect(i%4*w,i/4*h,w,h));
            sprites[4+i].Freeze();
        }
        var stage=new Grid{ClipToBounds=true};
        stage.Children.Add(panel);
        stage.Children.Add(idleButterfly);
        stage.Children.Add(fx);
        stage.Children.Add(targets);
        Content=stage;
        pet.MouseWheel+=delegate(object sender,MouseWheelEventArgs e){
            if(playing||busy||editor.IsVisible||drag)return;
            BeginMove(e.Delta>0?"dance":"swing",false);e.Handled=true;
        };
        pet.MouseEnter+=delegate{
            if(automatic && activity!="" && !sleep && music==null)Pose(1,1.2);
            lastPoint=Mouse.GetPosition(pet);stroke=0;
        };
        pet.MouseMove+=delegate(object sender,MouseEventArgs e){
            if(sleep||drag||busy||playing||editor.IsVisible||pet.IsMouseCaptured)return;
            Point p=e.GetPosition(pet);
            if(p.Y>prefs.size*.48 || Now-lastStroke>.5)stroke=0;
            else stroke+=Math.Min(25,(p-lastPoint).Length);
            lastPoint=p;lastStroke=Now;
            if(stroke<prefs.size*.55 || Now-lastHeart<1.4)return;
            stroke=0;lastHeart=Now;
            squashVel-=2.4;
            tiltVel+=(p.X<prefs.size*0.5?-110:110);
            Pose(2,1.25);
            var tip=e.GetPosition(this);Burst(tip.X,tip.Y,"♥",7);
        };
        pet.LostMouseCapture+=delegate{
            if(drag){drag=false;OnDragRelease();}
        };
    }
    void BeginMove(string name,bool auto){
        if(busy)return;
        if(!auto){
            if(!IsVisible)Restore();
            CancelLife();CancelMic();StopPlay();editor.Visibility=Visibility.Collapsed;HideTalkImmediate();sleep=false;
        }
        activity=name;automatic=auto;started=Now;beat=-1;
        double duration;
        if(gestures.TryGetValue(name,out gesture)){
            gestureRate=.93+random.NextDouble()*.14;
            duration=gesture[gesture.Length-1].Time/gestureRate;
        }else{
            switch(name){
                case "stretch": duration=3.6;break;
                case "nap": duration=11;break;
                case "wave": duration=2.7;break;
                case "snack": duration=4.6;break;
                case "dance":case "swing": duration=auto?5.6:12.8;break;
                default: duration=8;break;
            }
        }
        until=started+duration;nextIdle=until+random.Next(5,11);
    }
    void StopPlay(){
        StopOutfitMotion();
        idleButterfly.Visibility=Visibility.Collapsed;
        activity="";playing=false;targets.Children.Clear();fx.Children.Clear();
        until=0;nextIdle=Now+7;tap.Stop();
        if(!editor.IsVisible)HideTalkImmediate();
    }

    void StepPhysics(double dt,double t,double targetTilt){
        if(drag){
            if(t-lastDragTime>0.035){
                double decay=Math.Exp(-14*dt);
                dragVx*=decay;
                dragVy*=decay;
            }
            double swayIdle=Math.Abs(dragVx)<35?3.2*Math.Sin(t*6.4):0;
            double targetDangle=ClampVal(dragVx*0.030,-26,26)+swayIdle;
            dangleVel+=((targetDangle-dangleAngle)*175-dangleVel*11.2)*dt;
            dangleAngle=ClampVal(dangleAngle+dangleVel*dt,-34,34);

            double targetSquash=0.045+ClampVal(-dragVy*0.00007,-0.05,0.08);
            squashVel+=((targetSquash-squash)*210-squashVel*12.5)*dt;
            squash=ClampVal(squash+squashVel*dt,-0.22,0.24);
        }else{
            if(gliding){
                double speed=Math.Sqrt(winVx*winVx+winVy*winVy);
                double grav=520*Math.Min(1.0,speed/300.0);
                winVy+=grav*dt;
                double air=Math.Exp(-3.3*dt);
                winVx*=air;
                winVy*=air;
                Left+=winVx*dt;
                Top+=winVy*dt;

                Rect a=SystemParameters.WorkArea;
                if(Left<a.Left){
                    double imp=Math.Abs(winVx);
                    Left=a.Left;winVx=imp*0.60;
                    OnWallBonk(-1,0,imp);
                }else if(Left>a.Right-Width){
                    double imp=Math.Abs(winVx);
                    Left=a.Right-Width;winVx=-imp*0.60;
                    OnWallBonk(1,0,imp);
                }
                if(Top<a.Top){
                    double imp=Math.Abs(winVy);
                    Top=a.Top;winVy=imp*0.56;
                    OnWallBonk(0,-1,imp);
                }else if(Top>a.Bottom-Height){
                    double imp=Math.Abs(winVy);
                    Top=a.Bottom-Height;winVy=-imp*0.58;winVx*=0.82;
                    OnWallBonk(0,1,imp);
                }

                double targetDangle=ClampVal(winVx*0.024,-24,24);
                dangleVel+=((targetDangle-dangleAngle)*140-dangleVel*10.5)*dt;
                dangleAngle=ClampVal(dangleAngle+dangleVel*dt,-32,32);

                if(Math.Sqrt(winVx*winVx+winVy*winVy)<28){
                    gliding=false;winVx=0;winVy=0;
                    SetNestMagnetHighlight(false);
                    if(TrySnapToNestOnRelease(0,0))return;
                    Clamp();Save();
                    squashVel-=2.4;
                }else{
                    CheckGlideNestCapture(dt);
                }
            }else{
                dangleVel+=((-dangleAngle)*155-dangleVel*11.0)*dt;
                dangleAngle=ClampVal(dangleAngle+dangleVel*dt,-30,30);
                if(Math.Abs(dangleAngle)<0.04 && Math.Abs(dangleVel)<0.08){dangleAngle=0;dangleVel=0;}
            }

            squashVel+=((-squash)*225-squashVel*13.2)*dt;
            squash=ClampVal(squash+squashVel*dt,-0.22,0.24);
            if(Math.Abs(squash)<0.0008 && Math.Abs(squashVel)<0.004){squash=0;squashVel=0;}
        }

        // Grounded tilt, vertical hop bounce, and horizontal poke recoil springs.
        tiltVel+=((targetTilt-tiltAngle)*145-tiltVel*11.5)*dt;
        tiltAngle=ClampVal(tiltAngle+tiltVel*dt,-24,24);
        if(Math.Abs(tiltAngle-targetTilt)<0.04 && Math.Abs(tiltVel)<0.08){tiltAngle=targetTilt;tiltVel=0;}

        hopVy+=((-hopY)*245-hopVy*13.5)*dt;
        hopY+=hopVy*dt;
        if(hopY>4){
            if(hopVy>55)squashVel-=Math.Min(3.2,hopVy*0.014);
            hopY=4;hopVy*=-0.35;
        }
        if(Math.Abs(hopY)<0.08 && Math.Abs(hopVy)<0.3){hopY=0;hopVy=0;}

        nudgeVx+=((-nudgeX)*185-nudgeVx*12.5)*dt;
        nudgeX=ClampVal(nudgeX+nudgeVx*dt,-32,32);
        if(Math.Abs(nudgeX)<0.08 && Math.Abs(nudgeVx)<0.3){nudgeX=0;nudgeVx=0;}
    }

    int Frame(double t){
        stridePose=new WalkPose();
        double dt=Math.Max(0.001,Math.Min(0.045,t-lastTick));
        lastTick=t;

        if(playing)GameTick(t);
        if(activity!="" && t>=until)activity="";
        DressStep outfitPose;
        bool showingOutfit=SampleOutfitMotion(t,out outfitPose);
        bool free=!busy&&!sleep&&!playing&&!editor.IsVisible&&!drag&&!gliding&&!showingOutfit;
        bool available=free && IsVisible && !walking && !snappingToNest && !nestDragging && lifeMode=="" && !pet.IsMouseCaptured;
        bool onStage=singing && music!=null && available && t>=until && activity=="";
        if(!onStage)pet.LowerMic();
        if(music==null && available && t>=until && activity==""){
            if(prefs.idle && t>=nextIdle && (!pet.IsMouseOver || t-lastStroke>4)){
                BeginMove(NextIdleMove(),true);
            }
        }

        double age=Math.Max(0,t-started);
        bool flying=false;
        double pulse=Math.Sin(t*(sleep?1.55:2.15));
        double animSquash=0,animLiftX=0,animLiftY=0,animLean=0,targetTilt=0;
        int spriteId=4;

        if(showingOutfit){
            spriteId=outfitPose.Pose;
            animLiftX=prefs.size*outfitPose.X;
            animLiftY=prefs.size*outfitPose.Y;
            animLean=outfitPose.Lean;
            animSquash=outfitPose.Stretch;
        }else if(drag && !sleep && !busy && !playing && !editor.IsVisible){
            spriteId=dizzyTriggered?9:10;
        }else if(gliding && !sleep && !busy && !playing && !editor.IsVisible){
            spriteId=10;
        }else if(sleep){
            Emit(t,"z",1.7);
            spriteId=3;
        }else if(onStage){
            var song=SingPose(visibleOutfit.Id,music.Position.TotalSeconds,songPulse,songDuration);
            spriteId=song.Pose;
            animLiftX=prefs.size*song.X;animLiftY=prefs.size*song.Y;
            animLean=song.Lean;animSquash=song.Stretch;
            pet.Perform(visibleOutfit.Id,song,prefs.effects);
        }else if(StepLife(dt,t,available,ref spriteId,ref animLiftX,ref animLiftY,ref animLean,ref animSquash)){
            // Driven by active desktop life event or autonomous locomotion.
        }else{
            if(t>=nextBlink){blinkEnd=t+.15;nextBlink=t+2.6+random.NextDouble()*3;}
            if(activity==""){
                if(t<until){
                    if(reaction==1 && age<.52)animLiftY=-11*Math.Sin(age*Math.PI/.52);
                    if(reaction==9)animSquash=-.055*Math.Sin(Math.Min(1,age/.42)*Math.PI);
                    spriteId=reaction;
                }else{
                    if(pet.IsMouseOver && free){
                        double side=Math.Max(-1,Math.Min(1,Mouse.GetPosition(pet).X/prefs.size*2-1));
                        targetTilt=side*4.2;
                        animLiftX=side*3.2;
                    }
                    spriteId=t<blinkEnd?5:4;
                }
            }else if(gesture!=null){
                double localTime=age*gestureRate;
                SampleGesture(localTime,ref spriteId,ref animLiftX,ref animLiftY,ref animLean,ref animSquash);
                flying=activity=="butterfly" && prefs.effects;
                if(flying)idleButterfly.Fly(localTime,Width,Height,prefs.size);
            }else{
                switch(activity){
                    case "read":
                        animLean=2*Math.Sin(age*2);
                        spriteId=age<.4?4:(age>6.4 || (age>3.1 && age<3.55))?13:12;
                        break;
                    case "stretch":
                        animLiftY=-6*Math.Sin(Math.PI*age/3.6);
                        spriteId=age<1.25?6:age<2.9?7:5;
                        break;
                    case "nap":
                        if(age<1.5)spriteId=6;
                        else if(age>10)spriteId=7;
                        else{Emit(t,"z",1.7);spriteId=3;}
                        break;
                    case "snack":
                        if(age>3.1){Emit(t,"♥",.85);spriteId=15;}
                        else{animLiftY=-3*Math.Abs(Math.Sin(age*4));spriteId=age%1.45<1.15?14:5;}
                        break;
                    case "wave":
                        animLean=4*Math.Sin(age*5);
                        spriteId=age%1.15<.82?1:4;
                        break;
                    default:
                        double phase=age/.4;
                        int step=(int)phase;
                        double u=phase-step;
                        int pose=(activity=="dance"?dance:swing)[step%16];
                        double sway=Math.Sin((phase+.5)*Math.PI/2);
                        animLiftX=prefs.size*.065*sway;
                        animLean=5*sway;
                        animLiftY=-(pose==10?22:5)*4*u*(1-u);
                        if(pose==9)animSquash=-.035*Math.Sin(Math.PI*u);
                        if(beat!=step){
                            beat=step;
                            if(step%2==0)Burst(Width*0.5+(step%4==0?-1:1)*prefs.size*.34,Height-prefs.size*.67,pose==10?"✦":"♪",3);
                        }
                        spriteId=pose;
                        break;
                }
            }
        }

        if(!flying)idleButterfly.Visibility=Visibility.Collapsed;
        StepPhysics(dt,t,targetTilt);

        breath.ScaleY=ClampVal((1+.012*pulse+animSquash)*(1+squash),0.76,1.28);
        breath.ScaleX=ClampVal((1-.004*pulse)*(1-squash*0.62),0.78,1.26);
        lean.Angle=ClampVal(animLean+tiltAngle,-26,26);
        dangle.Angle=ClampVal(dangleAngle,-34,34);
        lift.X=ClampVal(animLiftX+nudgeX,-42,42);
        lift.Y=ClampVal(animLiftY+hopY,-48,18);
        return spriteId;
    }

    void Emit(double t,string symbol,double spacing){
        if(t<nextEffect)return;
        nextEffect=t+spacing;Burst(Width*0.5+prefs.size*.26,Height-prefs.size*.7,symbol,2);
    }
    void Burst(double x,double y,string symbol,int count){
        if(!prefs.effects||fx.Children.Count>34)return;
        for(int i=0;i<count;i++){
            string hex=symbol=="♥"?"#FF5B99":(symbol=="○"?"#69C9FF":(i%2==0?"#53CFFF":"#F2B236"));
            var glyph=new TextBlock{
                Text=symbol,
                FontFamily=uiFont,
                FontSize=random.Next(13,24),
                FontWeight=FontWeights.Bold,
                Foreground=Brush(hex)
            };
            var move=new TranslateTransform();glyph.RenderTransform=move;
            Canvas.SetLeft(glyph,x-8);Canvas.SetTop(glyph,y-10);fx.Children.Add(glyph);
            var duration=new Duration(TimeSpan.FromMilliseconds(random.Next(620,1150)));
            var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
            var fade=new DoubleAnimation(1,0,duration);
            fade.Completed+=delegate{fx.Children.Remove(glyph);};
            move.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(0,random.Next(-46,47),duration){EasingFunction=ease});
            move.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(0,-random.Next(36,92),duration){EasingFunction=ease});
            glyph.BeginAnimation(OpacityProperty,fade);
        }
    }
    void StartGame(){
        if(busy)return;
        CancelLife();CancelMic();Restore();StopPlay();sleep=false;editor.Visibility=Visibility.Collapsed;
        playing=true;score=0;gameEnd=Now+15;spawnAt=0;
        Say("戳泡泡！  15 秒  ·  0 分",16);
    }
    void GameTick(double t){
        if(t>=gameEnd){
            StopPlay();prefs.best=Math.Max(score,prefs.best);Save();
            hopVy=-180;squashVel+=3.0;
            Pose(15,3);Say("戳破 "+score+" 个！   最高 "+prefs.best+" 分",4);
            Burst(Width*0.5,Height-prefs.size*.6,"✦",12);return;
        }
        words.Text="戳泡泡   "+Math.Ceiling(gameEnd-t)+" 秒   ·   "+score+" 分";
        if(t<spawnAt)return;
        spawnAt=t+.68;
        var bubble=new Border{CornerRadius=new CornerRadius(24),Width=42,Height=42,Cursor=Cursors.Hand,
            BorderBrush=Brush("#D4F7FF"),BorderThickness=new Thickness(2),
            Background=new LinearGradientBrush(Brush("#F398F0FF").Color,Brush("#EA5489FF").Color,65),
            Effect=new DropShadowEffect{Color=Color.FromRgb(64,132,240),BlurRadius=10,ShadowDepth=2,Opacity=0.28},
            Child=new TextBlock{Text="✦",FontSize=20,Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
        Canvas.SetLeft(bubble,random.Next(12,(int)Width-54));Canvas.SetTop(bubble,Height-48);targets.Children.Add(bubble);
        var rise=new DoubleAnimation(Height-48,Height-prefs.size-76,TimeSpan.FromSeconds(2.45));
        rise.Completed+=delegate{targets.Children.Remove(bubble);};
        bubble.BeginAnimation(Canvas.TopProperty,rise);
        bubble.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
            e.Handled=true;Point p=e.GetPosition(this);targets.Children.Remove(bubble);
            ClickTone(pop);
            squashVel+=2.0;
            score++;Burst(p.X,p.Y,"✦",6);Pose(score%2==0?15:1,.5);
        };
    }
    void StopSong(){
        ClearPerformance();
        if(music==null)return;
        var old=music;music=null;old.Close();songTitle=null;
        if(automatic && activity!=""){activity="";until=0;}
        nextIdle=Now+6;
    }
    void Sing(FileInfo file,string title){
        if(busy)return;
        CancelLife();CancelMic();Restore();StopPlay();StopSong();sleep=false;editor.Visibility=Visibility.Collapsed;
        var player=new MediaPlayer();music=player;songTitle=title;
        player.Volume=.62;
        player.MediaFailed+=delegate{if(music==player){StopSong();Say("这首歌暂时打不开。",4);}};
        player.MediaEnded+=delegate{if(music==player){StopSong();Pose(2,2);}};
        player.MediaOpened+=delegate{
            if(music!=player)return;
            songDuration=player.NaturalDuration.HasTimeSpan?player.NaturalDuration.TimeSpan.TotalSeconds:0;
            player.Play();singing=true;Say("♫  "+title,4);
        };
        AnalyzeSong(player,file.FullName);
        try{player.Open(new Uri(file.FullName));}
        catch(Exception){StopSong();Say("这首歌暂时打不开。",4);}
    }
    void PlayMenu(){
        var songs=new Forms.ToolStripMenuItem("点歌  ·  她的翻唱");
        menu.Items.Add(songs);
        var playlist=ScanSongs();
        foreach(var song in playlist){
            string title=song.Key;
            var pick=song.Value;
            songs.DropDownItems.Add(title.Replace("&","&&"),null,delegate{Sing(pick,title);});
        }
        if(playlist.Count==0)songs.DropDownItems.Add("暂无翻唱成品").Enabled=false;
        if(music!=null)Item("停止播放 · "+songTitle,StopSong);
        Item("鲸尾摆摆舞",()=>BeginMove("swing",false));
        Item("星光跳跳舞",()=>BeginMove("dance",false));
        Item("喂甜甜圈",()=>BeginMove("snack",false));
        Item(playing?"结束戳泡泡":"戳泡泡  ·  15 秒",()=>{if(playing)StopPlay();else StartGame();});
        Item("随机小动作",PerformRandomIdle);
        Item("挂机小动作",()=>SetIdleEnabled(!prefs.idle),prefs.idle);
        Item("互动特效",()=>SetInteractionEffects(!prefs.effects),prefs.effects);
        Item("点击音效",()=>{prefs.clickSounds=!prefs.clickSounds;Save();ClickTone(drop);},prefs.clickSounds);
    }
}
